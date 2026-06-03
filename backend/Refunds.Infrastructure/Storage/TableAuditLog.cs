using System.Globalization;
using Azure.Data.Tables;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Azure Table-backed, append-only <see cref="IAuditLog"/>. Entries are partitioned by refund
/// id; the row key is reverse-ticks so a query returns newest-first. Append only inserts —
/// entries are never updated or deleted (SETUP PROMPT 6G.5).
/// </summary>
public sealed class TableAuditLog : IAuditLog
{
    private readonly TableClient _table;

    public TableAuditLog(TableClient table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _table = table;
    }

    public async Task AppendAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var rowKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{long.MaxValue - entry.Timestamp.UtcTicks:D19}_{Guid.NewGuid():N}");

        var entity = new TableEntity(entry.RefundId, rowKey)
        {
            ["Json"] = StorageJson.Serialize(entry),
        };

        await _table.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AuditEntry>> GetForRefundAsync(string refundId, CancellationToken cancellationToken = default)
    {
        var filter = TableClient.CreateQueryFilter($"PartitionKey eq {refundId}");
        var entries = new List<AuditEntry>();

        await foreach (var entity in _table.QueryAsync<TableEntity>(filter, cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            entries.Add(StorageJson.Deserialize<AuditEntry>(entity.GetString("Json")));
        }

        return entries;
    }
}
