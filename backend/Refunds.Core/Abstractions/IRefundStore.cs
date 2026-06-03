using Refunds.Core.Models;

namespace Refunds.Core.Abstractions;

/// <summary>
/// Durable store for the saga record. <see cref="SaveAsync"/> uses the record's
/// <see cref="RefundRecord.ETag"/> for optimistic concurrency so two writers cannot clobber
/// each other. The Infrastructure adapter (Azure Table / Cosmos, Phase 5) decides storage.
/// </summary>
public interface IRefundStore
{
    Task<RefundRecord?> GetAsync(string refundId, CancellationToken cancellationToken = default);

    Task<RefundRecord?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts or updates the record. On update, the supplied <see cref="RefundRecord.ETag"/>
    /// must match the stored version or a concurrency conflict is raised by the adapter.
    /// Returns the saved record (with refreshed ETag).
    /// </summary>
    Task<RefundRecord> SaveAsync(RefundRecord record, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns refunds that are not terminal and not in flight to a client — i.e. stuck in
    /// <see cref="RefundState.AwaitingWebhook"/>, <see cref="RefundState.Indeterminate"/>, or
    /// <see cref="RefundState.Reconciling"/> — for the reconciliation sweep (SETUP PROMPT 6F).
    /// </summary>
    Task<IReadOnlyList<RefundRecord>> GetStuckRefundsAsync(CancellationToken cancellationToken = default);
}
