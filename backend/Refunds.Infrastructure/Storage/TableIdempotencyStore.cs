using Azure;
using Azure.Data.Tables;
using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Azure Table-backed <see cref="IIdempotencyStore"/>. The reservation is an ATOMIC
/// insert-or-fail (<see cref="TableClient.AddEntityAsync"/>): the storage layer returns 409 if
/// the row already exists, so exactly one concurrent caller wins the key — never a
/// check-then-write race (SETUP PROMPT 6C.2, Phase 5).
/// </summary>
public sealed class TableIdempotencyStore : IIdempotencyStore
{
    private const string Partition = "idempotency";
    private readonly TableClient _table;

    public TableIdempotencyStore(TableClient table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _table = table;
    }

    public async Task<bool> TryReserveAsync(string idempotencyKey, string refundId, CancellationToken cancellationToken = default)
    {
        var entity = new TableEntity(Partition, idempotencyKey) { ["RefundId"] = refundId };

        try
        {
            await _table.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status == 409)
        {
            return false;   // already reserved by another caller
        }
    }

    public async Task<string?> GetReservedRefundIdAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _table.GetEntityAsync<TableEntity>(Partition, idempotencyKey, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return response.Value.GetString("RefundId");
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }
}
