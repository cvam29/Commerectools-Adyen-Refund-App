using Refunds.Core.Models;

namespace Refunds.Core.Abstractions;

/// <summary>
/// How a gateway response is classified for the saga (SETUP PROMPT 6D). The distinction
/// between <see cref="Retryable"/> and <see cref="Indeterminate"/> is critical:
/// retryable means "the request definitely did not take effect, safe to retry within
/// bounds"; indeterminate means "we do not know" → never re-submit, park for reconciliation.
/// </summary>
public enum GatewayOutcome
{
    /// <summary>Gateway accepted the refund (settlement still confirmed async via webhook).</summary>
    Success,

    /// <summary>Permanent rejection (e.g. 4xx, payment too old, exceeds captured balance).</summary>
    PermanentFailure,

    /// <summary>Transient failure that definitely did not apply (e.g. 5xx with no side effect).</summary>
    Retryable,

    /// <summary>Outcome unknown (timeout / connection reset / circuit open). Never re-submit.</summary>
    Indeterminate,
}

/// <summary>A request to the gateway to refund against a captured payment.</summary>
public sealed record GatewayRefundRequest
{
    /// <summary>The gateway's reference for the original payment to refund against.</summary>
    public required string PaymentReference { get; init; }

    /// <summary>The amount to refund (integer minor units + currency).</summary>
    public required Money Amount { get; init; }

    /// <summary>Sent to the gateway as its Idempotency-Key so replays return the original result.</summary>
    public required string IdempotencyKey { get; init; }

    public required string RefundId { get; init; }
    public required string CorrelationId { get; init; }
}

/// <summary>The classified result of a refund submission.</summary>
public sealed record GatewayRefundResult
{
    public required GatewayOutcome Outcome { get; init; }

    /// <summary>The gateway's reference for the refund (Adyen <c>pspReference</c>), if assigned.</summary>
    public string? GatewayReference { get; init; }

    /// <summary>Gateway response/refusal code (safe to log; no PAN/PII).</summary>
    public string? Code { get; init; }

    public string? Message { get; init; }
}

/// <summary>The classified result of pulling a refund's status during reconciliation.</summary>
public sealed record GatewayRefundStatus
{
    public required GatewayOutcome Outcome { get; init; }

    /// <summary>False when the gateway has no record of the refund at all (→ converge to failed/cancelled).</summary>
    public required bool Found { get; init; }

    public string? GatewayReference { get; init; }
    public string? Code { get; init; }
    public string? Message { get; init; }
}

/// <summary>
/// Port for the payment gateway (Adyen adapter implements this in Infrastructure, Phase 4).
/// Implementations must send the idempotency key, classify responses per
/// <see cref="GatewayOutcome"/>, and never throw an unclassified exception across this boundary.
/// </summary>
public interface IPaymentGateway
{
    Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pulls the current status of a refund during reconciliation. Takes the whole record so
    /// the adapter can look up by <see cref="RefundRecord.GatewayReference"/> when known, or by
    /// the idempotency key / refund id when the PSP reference was never persisted (6F.2).
    /// </summary>
    Task<GatewayRefundStatus> GetRefundStatusAsync(RefundRecord refund, CancellationToken cancellationToken = default);
}
