namespace Refunds.Core.Abstractions;

/// <summary>
/// Atomic idempotency reservation. <see cref="TryReserveAsync"/> must be a single atomic
/// operation (ETag/insert-or-fail, NOT check-then-write) so that under two concurrent
/// callers with the same key, exactly one wins (SETUP PROMPT 6C.2). The winner proceeds to
/// create the saga; losers read the existing record via the reserved refund id.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Atomically reserves <paramref name="idempotencyKey"/> for <paramref name="refundId"/>.
    /// Returns true only if this caller created the reservation; false if it already existed.
    /// </summary>
    Task<bool> TryReserveAsync(string idempotencyKey, string refundId, CancellationToken cancellationToken = default);

    /// <summary>Returns the refund id reserved for the key, or null if unreserved.</summary>
    Task<string?> GetReservedRefundIdAsync(string idempotencyKey, CancellationToken cancellationToken = default);
}
