using Azure;
using Azure.Data.Tables;
using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Azure Table-backed <see cref="IWebhookDeduplicationStore"/>. Marks a webhook key
/// (pspReference+eventCode) processed via an atomic insert-or-fail, so a duplicate delivery is
/// an idempotent no-op (SETUP PROMPT 6E.2).
/// </summary>
public sealed class TableWebhookDeduplicationStore : IWebhookDeduplicationStore
{
    private const string Partition = "webhook";
    private readonly TableClient _table;

    public TableWebhookDeduplicationStore(TableClient table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _table = table;
    }

    public async Task<bool> TryMarkProcessedAsync(string deduplicationKey, CancellationToken cancellationToken = default)
    {
        var entity = new TableEntity(Partition, deduplicationKey);

        try
        {
            await _table.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
            return true;   // first time seen
        }
        catch (RequestFailedException ex) when (ex.Status == 409)
        {
            return false;  // already processed
        }
    }
}
