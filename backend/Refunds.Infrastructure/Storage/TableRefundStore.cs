using Azure;
using Azure.Data.Tables;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Azure Table-backed <see cref="IRefundStore"/>. The saga record is stored as JSON in a
/// single column; <see cref="SaveAsync"/> uses the Table ETag for optimistic concurrency
/// (a stale write fails with 409), so two writers cannot clobber each other.
/// </summary>
public sealed class TableRefundStore : IRefundStore
{
    private const string RowKey = "saga";
    private readonly TableClient _table;

    public TableRefundStore(TableClient table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _table = table;
    }

    public async Task<RefundRecord?> GetAsync(string refundId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _table.GetEntityAsync<TableEntity>(refundId, RowKey, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return FromEntity(response.Value);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task<RefundRecord?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var filter = TableClient.CreateQueryFilter($"IdempotencyKey eq {idempotencyKey}");
        await foreach (var entity in _table.QueryAsync<TableEntity>(filter, maxPerPage: 1, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return FromEntity(entity);
        }

        return null;
    }

    public async Task<RefundRecord> SaveAsync(RefundRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        var entity = new TableEntity(record.RefundId, RowKey)
        {
            ["Json"] = RefundRecordJson.Serialize(record),
            ["IdempotencyKey"] = record.IdempotencyKey,
            ["State"] = record.State.ToString(),
        };

        Response response;
        if (record.ETag is null)
        {
            response = await _table.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            entity.ETag = new ETag(record.ETag);
            response = await _table.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Replace, cancellationToken)
                .ConfigureAwait(false);
        }

        return record with { ETag = response.Headers.ETag?.ToString() };
    }

    public async Task<IReadOnlyList<RefundRecord>> GetStuckRefundsAsync(CancellationToken cancellationToken = default)
    {
        var filter = TableClient.CreateQueryFilter(
            $"State eq {nameof(RefundState.AwaitingWebhook)} or State eq {nameof(RefundState.Indeterminate)} or State eq {nameof(RefundState.Reconciling)}");

        var stuck = new List<RefundRecord>();
        await foreach (var entity in _table.QueryAsync<TableEntity>(filter, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            stuck.Add(FromEntity(entity));
        }

        return stuck;
    }

    private static RefundRecord FromEntity(TableEntity entity)
    {
        var record = RefundRecordJson.Deserialize(entity.GetString("Json"));
        return record with { ETag = entity.ETag.ToString() };
    }
}
