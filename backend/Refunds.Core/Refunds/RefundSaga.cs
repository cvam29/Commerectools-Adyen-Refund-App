using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Core.Refunds;

/// <summary>
/// The durable, resumable refund workflow at the logic level (the Durable Functions host in
/// Phase 6 drives these steps as activities). Core guarantees:
/// <list type="bullet">
///   <item>The saga record is persisted (state <c>Requested</c>) BEFORE any external call.</item>
///   <item>Idempotency is atomic: the same key never produces a second gateway call (6C).</item>
///   <item>An indeterminate gateway outcome is parked, never re-submitted (6D.1, 6F.2);
///         the gateway is the source of truth and reconciliation resolves it.</item>
///   <item>Every transition is persisted and appended to the audit log (6G.5).</item>
/// </list>
/// </summary>
public sealed class RefundSaga
{
    private readonly IRefundStore _store;
    private readonly IIdempotencyStore _idempotency;
    private readonly IPaymentGateway _gateway;
    private readonly ICommerceRepository _commerce;
    private readonly IAuditLog _auditLog;
    private readonly IClock _clock;
    private readonly IIdGenerator _idGenerator;
    private readonly RefundValidator _validator;
    private readonly RefundStateMachine _stateMachine;
    private readonly IAuthorizationPolicy? _authorizationPolicy;

    public RefundSaga(
        IRefundStore store,
        IIdempotencyStore idempotency,
        IPaymentGateway gateway,
        ICommerceRepository commerce,
        IAuditLog auditLog,
        IClock clock,
        IIdGenerator idGenerator,
        RefundValidator validator,
        RefundStateMachine stateMachine,
        IAuthorizationPolicy? authorizationPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(idempotency);
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(commerce);
        ArgumentNullException.ThrowIfNull(auditLog);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(idGenerator);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(stateMachine);

        _store = store;
        _idempotency = idempotency;
        _gateway = gateway;
        _commerce = commerce;
        _auditLog = auditLog;
        _clock = clock;
        _idGenerator = idGenerator;
        _validator = validator;
        _stateMachine = stateMachine;
        _authorizationPolicy = authorizationPolicy;
    }

    /// <summary>
    /// Creates (or replays) a refund. Atomically reserves the idempotency key; the loser of a
    /// race (or a re-submit) returns the existing record without any second gateway call.
    /// </summary>
    public async Task<RefundRecord> ExecuteAsync(
        RefundRequest request,
        string? refundId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // The host supplies the orchestration instance id as the refund id so that the Adyen
        // merchantReference and the webhook routing all share one identity; otherwise generate.
        refundId ??= _idGenerator.NewId();
        var won = await _idempotency.TryReserveAsync(request.IdempotencyKey, refundId, cancellationToken)
            .ConfigureAwait(false);

        if (!won)
        {
            return await ReplayExistingAsync(request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
        }

        var now = _clock.UtcNow;
        var record = new RefundRecord
        {
            RefundId = refundId,
            OrderId = request.OrderId,
            PaymentId = request.PaymentId,
            IdempotencyKey = request.IdempotencyKey,
            Mode = request.Mode,
            Lines = request.Lines,
            Amount = Money.Zero(request.Currency),
            State = RefundState.Requested,
            CorrelationId = request.CorrelationId,
            RequestedBy = request.RequestedBy,
            ReturnItemId = request.ReturnItemId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        record = await _store.SaveAsync(record, cancellationToken).ConfigureAwait(false);
        await _auditLog.AppendAsync(InitialAuditEntry(record), cancellationToken).ConfigureAwait(false);

        return await ValidateAndSubmitAsync(record, request, authorize: true, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Resumes a persisted saga after a crash. A not-yet-submitted refund is safely
    /// re-validated and submitted (6F.1); a refund already submitted is NEVER re-submitted —
    /// its outcome is unknown, so it is parked and reconciled against the gateway (6F.2).
    /// </summary>
    public async Task<RefundRecord> ResumeAsync(string refundId, CancellationToken cancellationToken = default)
    {
        var record = await LoadAsync(refundId, cancellationToken).ConfigureAwait(false);
        if (record.IsTerminal)
        {
            return record;
        }

        switch (record.State)
        {
            case RefundState.Requested:
            case RefundState.Validated:
                // Already authorized at creation — resume does not re-authorize.
                return await ValidateAndSubmitAsync(record, ReconstructRequest(record), authorize: false, cancellationToken).ConfigureAwait(false);

            case RefundState.SubmittedToGateway:
                // We sent (or may have sent) the refund but never persisted the outcome.
                // Re-submitting could double-refund, so park as indeterminate and reconcile.
                record = await TransitionAsync(
                    record, RefundState.Indeterminate, "resume", "outcome unknown after crash", cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                return await ReconcileAsync(record.RefundId, cancellationToken).ConfigureAwait(false);

            default:
                return await ReconcileAsync(record.RefundId, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reconciles a refund against the gateway (the source of truth for money). Converges a
    /// pending/indeterminate refund to <c>Succeeded</c> or <c>Failed</c>; a refund the gateway
    /// has no record of converges to <c>Failed</c> (6F.4, 6F.5).
    /// </summary>
    public async Task<RefundRecord> ReconcileAsync(string refundId, CancellationToken cancellationToken = default)
    {
        var record = await LoadAsync(refundId, cancellationToken).ConfigureAwait(false);
        if (record.IsTerminal)
        {
            return record;
        }

        if (record.State != RefundState.Reconciling)
        {
            if (!_stateMachine.CanTransition(record, RefundState.Reconciling))
            {
                return record;
            }

            record = await TransitionAsync(
                record, RefundState.Reconciling, "reconciliation", "reconciling against gateway", cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var status = await _gateway.GetRefundStatusAsync(record, cancellationToken).ConfigureAwait(false);

        if (status.Outcome == GatewayOutcome.Success)
        {
            record = record with { GatewayReference = status.GatewayReference ?? record.GatewayReference };
            record = await TransitionAsync(
                record, RefundState.Succeeded, "reconciliation", "gateway reports success", cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            await _commerce.TransitionRefundTransactionAsync(
                record.PaymentId, record.GatewayReference ?? string.Empty, RefundState.Succeeded, cancellationToken)
                .ConfigureAwait(false);
            await SettleReturnIfPresentAsync(record, cancellationToken).ConfigureAwait(false);
            return record;
        }

        if (!status.Found || status.Outcome == GatewayOutcome.PermanentFailure)
        {
            var reason = status.Found ? "gateway reports failure" : "gateway has no record of the refund";
            record = await TransitionAsync(
                record,
                RefundState.Failed,
                "reconciliation",
                reason,
                new RefundError(RefundErrorCode.PermanentFailure, reason),
                cancellationToken)
                .ConfigureAwait(false);
            await _commerce.TransitionRefundTransactionAsync(
                record.PaymentId, record.GatewayReference ?? string.Empty, RefundState.Failed, cancellationToken)
                .ConfigureAwait(false);
            return record;
        }

        // Still unknown (timeout/retryable): leave in Reconciling for a later sweep.
        return record;
    }

    /// <summary>
    /// Applies a confirmed webhook outcome (<c>Succeeded</c>/<c>Failed</c>). A late or
    /// out-of-order webhook for an already-terminal refund — or any illegal transition — is a
    /// no-op (SETUP PROMPT 6E.3 / 6E.6). On success/failure the commerce transaction is updated.
    /// </summary>
    public async Task<RefundRecord> ApplyWebhookOutcomeAsync(
        string refundId, RefundState outcome, CancellationToken cancellationToken = default)
    {
        var record = await LoadAsync(refundId, cancellationToken).ConfigureAwait(false);

        if (record.IsTerminal || !_stateMachine.CanTransition(record, outcome))
        {
            return record;   // ignore late/duplicate/out-of-order webhook
        }

        record = await TransitionAsync(
            record, outcome, "webhook", $"gateway webhook: {outcome}", cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await _commerce.TransitionRefundTransactionAsync(
            record.PaymentId, record.GatewayReference ?? string.Empty, outcome, cancellationToken)
            .ConfigureAwait(false);

        if (outcome == RefundState.Succeeded)
        {
            await SettleReturnIfPresentAsync(record, cancellationToken).ConfigureAwait(false);
        }

        return record;
    }

    private async Task SettleReturnIfPresentAsync(RefundRecord record, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(record.ReturnItemId))
        {
            await _commerce.SetReturnPaymentStateAsync(record.OrderId, record.ReturnItemId, "Refunded", cancellationToken)
                .ConfigureAwait(false);
        }
    }

    // -------------------------------------------------------------------------------------

    private async Task<RefundRecord> ValidateAndSubmitAsync(
        RefundRecord record, RefundRequest request, bool authorize, CancellationToken cancellationToken)
    {
        var order = await _commerce.GetOrderAsync(request.OrderId, cancellationToken).ConfigureAwait(false);
        var payment = await _commerce.GetPaymentAsync(request.PaymentId, cancellationToken).ConfigureAwait(false);

        var validation = _validator.Validate(request, order, payment);
        if (!validation.IsValid)
        {
            var error = validation.Errors[0];
            return await TransitionAsync(
                record, RefundState.Rejected, "system", error.ToString(), error, cancellationToken)
                .ConfigureAwait(false);
        }

        record = record with { Amount = validation.Calculation!.Total };

        // Authorize against the server-computed amount (role + cap + approval threshold, 6G.1–6G.3).
        if (authorize && _authorizationPolicy is not null)
        {
            var decision = _authorizationPolicy.Authorize(new RefundAuthorizationContext
            {
                PrincipalId = request.RequestedBy,
                Roles = request.Roles,
                Amount = validation.Calculation.Total,
                Mode = request.Mode,
                OrderId = request.OrderId,
            });

            if (decision.Decision != AuthorizationDecision.Allow)
            {
                var code = decision.Decision == AuthorizationDecision.RequiresApproval
                    ? RefundErrorCode.RequiresApproval
                    : RefundErrorCode.Unauthorized;
                var authError = new RefundError(code, decision.Reason ?? "Authorization failed.");
                return await TransitionAsync(
                    record, RefundState.Rejected, "authorization", authError.ToString(), authError, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (record.State == RefundState.Requested)
        {
            record = await TransitionAsync(
                record, RefundState.Validated, "system", "validated", cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        await _commerce.AddPendingRefundTransactionAsync(record, cancellationToken).ConfigureAwait(false);

        record = await TransitionAsync(
            record, RefundState.SubmittedToGateway, "system", "submitting to gateway", cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return await SubmitToGatewayAsync(record, payment, cancellationToken).ConfigureAwait(false);
    }

    private async Task<RefundRecord> SubmitToGatewayAsync(
        RefundRecord record, PaymentSnapshot payment, CancellationToken cancellationToken)
    {
        var gatewayRequest = new GatewayRefundRequest
        {
            PaymentReference = payment.GatewayReference ?? payment.PaymentId,
            Amount = record.Amount,
            IdempotencyKey = record.IdempotencyKey,
            RefundId = record.RefundId,
            CorrelationId = record.CorrelationId,
        };

        var result = await _gateway.RefundAsync(gatewayRequest, cancellationToken).ConfigureAwait(false);
        record = record with { GatewayReference = result.GatewayReference ?? record.GatewayReference };

        return result.Outcome switch
        {
            GatewayOutcome.Success => await TransitionAsync(
                record, RefundState.AwaitingWebhook, "gateway", "accepted; awaiting webhook", cancellationToken: cancellationToken)
                .ConfigureAwait(false),

            GatewayOutcome.PermanentFailure => await TransitionAsync(
                record,
                RefundState.Failed,
                "gateway",
                result.Message ?? "permanent failure",
                new RefundError(RefundErrorCode.PermanentFailure, result.Message ?? "Gateway permanently rejected the refund."),
                cancellationToken)
                .ConfigureAwait(false),

            // Retryable or Indeterminate → park; NEVER re-submit (6D.1, 6F.2).
            _ => await TransitionAsync(
                record,
                RefundState.Indeterminate,
                "gateway",
                "outcome unknown; parked for reconciliation",
                new RefundError(RefundErrorCode.GatewayIndeterminate, "Gateway outcome unknown; parked for reconciliation."),
                cancellationToken)
                .ConfigureAwait(false),
        };
    }

    private async Task<RefundRecord> TransitionAsync(
        RefundRecord record,
        RefundState to,
        string actor,
        string detail,
        RefundError? error = null,
        CancellationToken cancellationToken = default)
    {
        var (next, audit) = _stateMachine.Transition(record, to, actor, detail);
        if (error is not null)
        {
            next = next with { Error = error };
        }

        next = await _store.SaveAsync(next, cancellationToken).ConfigureAwait(false);
        await _auditLog.AppendAsync(audit, cancellationToken).ConfigureAwait(false);
        return next;
    }

    private async Task<RefundRecord> ReplayExistingAsync(string idempotencyKey, CancellationToken cancellationToken)
    {
        var reservedId = await _idempotency.GetReservedRefundIdAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);
        var existing = reservedId is null
            ? null
            : await _store.GetAsync(reservedId, cancellationToken).ConfigureAwait(false);

        existing ??= await _store.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);

        return existing ?? throw new InvalidOperationException(
            $"Idempotency key '{idempotencyKey}' is reserved but no refund record was found.");
    }

    private async Task<RefundRecord> LoadAsync(string refundId, CancellationToken cancellationToken) =>
        await _store.GetAsync(refundId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Refund '{refundId}' was not found.");

    private AuditEntry InitialAuditEntry(RefundRecord record) => new()
    {
        RefundId = record.RefundId,
        FromState = null,
        ToState = RefundState.Requested,
        Timestamp = _clock.UtcNow,
        Actor = record.RequestedBy,
        Amount = record.Amount,
        Mode = record.Mode,
        CorrelationId = record.CorrelationId,
        Detail = "refund requested",
    };

    private static RefundRequest ReconstructRequest(RefundRecord record) => new()
    {
        OrderId = record.OrderId,
        PaymentId = record.PaymentId,
        IdempotencyKey = record.IdempotencyKey,
        Mode = record.Mode,
        Lines = record.Lines,
        Currency = record.Amount.Currency,
        CorrelationId = record.CorrelationId,
        RequestedBy = record.RequestedBy,
        ReturnItemId = record.ReturnItemId,
    };
}
