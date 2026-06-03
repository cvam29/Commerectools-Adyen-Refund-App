using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Refunds.Api.Contracts;
using Refunds.Core.Models;
using Refunds.Core.Refunds;

namespace Refunds.Api.Functions;

/// <summary>Input to the refund orchestration: the request plus the host-chosen identity.</summary>
public sealed record RefundOrchestrationInput(RefundRequest Request, string RefundId);

/// <summary>Input to the apply-webhook activity.</summary>
public sealed record ApplyWebhookInput(string RefundId, RefundState Outcome);

/// <summary>
/// The Durable orchestration that drives the refund saga and its activities (SETUP PROMPT
/// Phase 6). The orchestrator stays deterministic — all I/O happens in activities; on success
/// it awaits the webhook external event with a timeout, falling back to reconciliation (6F.6).
/// Activity boundaries use <see cref="RefundStatusDto"/> (primitives) for clean serialization.
/// </summary>
public sealed class RefundFunctions
{
    private static readonly TimeSpan WebhookTimeout = TimeSpan.FromMinutes(30);

    private readonly RefundSaga _saga;

    public RefundFunctions(RefundSaga saga)
    {
        ArgumentNullException.ThrowIfNull(saga);
        _saga = saga;
    }

    [Function(nameof(RefundOrchestrator))]
    public static async Task<RefundStatusDto> RefundOrchestrator(
        [OrchestrationTrigger] TaskOrchestrationContext context,
        RefundOrchestrationInput input)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(input);

        var status = await context.CallActivityAsync<RefundStatusDto>(nameof(ExecuteSagaActivity), input);

        // Only a successfully-submitted refund awaits a webhook; anything else (Rejected, Failed,
        // Indeterminate-parked) is already resolved or handled by the reconciliation sweep.
        if (status.State != RefundState.AwaitingWebhook)
        {
            return status;
        }

        using var cts = new CancellationTokenSource();
        var webhook = context.WaitForExternalEvent<RefundState>("RefundWebhook", cts.Token);
        var timer = context.CreateTimer(context.CurrentUtcDateTime.Add(WebhookTimeout), cts.Token);

        var winner = await Task.WhenAny(webhook, timer);
        if (winner == webhook)
        {
            cts.Cancel();
            return await context.CallActivityAsync<RefundStatusDto>(
                nameof(ApplyWebhookActivity), new ApplyWebhookInput(input.RefundId, webhook.Result));
        }

        // Webhook never arrived within the threshold → reconcile against the gateway (6F.6).
        return await context.CallActivityAsync<RefundStatusDto>(nameof(ReconcileActivity), input.RefundId);
    }

    [Function(nameof(ExecuteSagaActivity))]
    public async Task<RefundStatusDto> ExecuteSagaActivity(
        [ActivityTrigger] RefundOrchestrationInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var record = await _saga.ExecuteAsync(input.Request, input.RefundId, cancellationToken);
        return RefundStatusDto.From(record);
    }

    [Function(nameof(ApplyWebhookActivity))]
    public async Task<RefundStatusDto> ApplyWebhookActivity(
        [ActivityTrigger] ApplyWebhookInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var record = await _saga.ApplyWebhookOutcomeAsync(input.RefundId, input.Outcome, cancellationToken);
        return RefundStatusDto.From(record);
    }

    [Function(nameof(ReconcileActivity))]
    public async Task<RefundStatusDto> ReconcileActivity(
        [ActivityTrigger] string refundId, CancellationToken cancellationToken)
    {
        var record = await _saga.ReconcileAsync(refundId, cancellationToken);
        return RefundStatusDto.From(record);
    }
}
