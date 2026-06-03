using Refunds.Core.Abstractions;
using Refunds.Core.Models;
using Refunds.Infrastructure.Adyen;

namespace Refunds.Api.Processing;

public enum WebhookAction
{
    /// <summary>HMAC failed — forged/unauthentic. Do not process; do not acknowledge.</summary>
    Rejected,

    /// <summary>Already processed (pspReference+eventCode) — idempotent no-op.</summary>
    Duplicate,

    /// <summary>Authentic and new — raise the outcome to the orchestration.</summary>
    Process,
}

/// <summary>The result of evaluating a webhook item: what to do and (if Process) the outcome.</summary>
public sealed record WebhookDecision(WebhookAction Action, RefundState? Outcome = null, string? RefundReference = null);

/// <summary>
/// Verifies and de-duplicates an Adyen webhook item BEFORE any side effect (SETUP PROMPT 6E):
/// HMAC is checked first (forged → rejected, nothing processed), then the item is de-duplicated
/// on pspReference+eventCode (duplicate → no-op), then the REFUND outcome is classified. The
/// caller raises the outcome to the orchestration and always returns 200 <c>[accepted]</c>
/// (except on HMAC rejection).
/// </summary>
public sealed class WebhookProcessor
{
    private readonly AdyenHmacValidator _hmac;
    private readonly IWebhookDeduplicationStore _deduplication;
    private readonly string _hmacKey;

    public WebhookProcessor(AdyenHmacValidator hmac, IWebhookDeduplicationStore deduplication, string hmacKey)
    {
        ArgumentNullException.ThrowIfNull(hmac);
        ArgumentNullException.ThrowIfNull(deduplication);
        ArgumentException.ThrowIfNullOrWhiteSpace(hmacKey);
        _hmac = hmac;
        _deduplication = deduplication;
        _hmacKey = hmacKey;
    }

    public async Task<WebhookDecision> EvaluateAsync(AdyenNotificationItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        // 1. HMAC before ANY processing (6E.1).
        if (!_hmac.IsValid(item, _hmacKey))
        {
            return new WebhookDecision(WebhookAction.Rejected);
        }

        // 2. De-duplicate on pspReference + eventCode (6E.2).
        string deduplicationKey = $"{item.PspReference}:{item.EventCode}";
        if (!await _deduplication.TryMarkProcessedAsync(deduplicationKey, cancellationToken).ConfigureAwait(false))
        {
            return new WebhookDecision(WebhookAction.Duplicate);
        }

        // 3. Classify the REFUND outcome.
        var outcome = (item.EventCode, item.Success) switch
        {
            ("REFUND", true) => (RefundState?)RefundState.Succeeded,
            ("REFUND", false) => RefundState.Failed,
            ("REFUND_FAILED", _) => RefundState.Failed,
            _ => null,   // unrelated event — accepted but no state change
        };

        return new WebhookDecision(WebhookAction.Process, outcome, item.MerchantReference);
    }
}
