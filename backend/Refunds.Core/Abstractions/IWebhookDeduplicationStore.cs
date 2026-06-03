namespace Refunds.Core.Abstractions;

/// <summary>
/// De-duplicates webhook deliveries. The key is <c>pspReference + eventCode</c>.
/// <see cref="TryMarkProcessedAsync"/> is an ATOMIC insert-or-fail: it returns true only the
/// first time a key is seen, so a duplicate webhook is an idempotent no-op (SETUP PROMPT 6E.2).
/// </summary>
public interface IWebhookDeduplicationStore
{
    Task<bool> TryMarkProcessedAsync(string deduplicationKey, CancellationToken cancellationToken = default);
}
