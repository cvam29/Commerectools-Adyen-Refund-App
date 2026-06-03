using Azure.Data.Tables;
using Refunds.Infrastructure.Storage;

namespace Refunds.Tests.Integration;

/// <summary>
/// Live Azure Table (or Azurite) integration for the atomic idempotency reserve. Gated on
/// TABLES_CONNECTION_STRING and SKIPPED when absent, so CI stays green without storage.
/// Set TABLES_CONNECTION_STRING (e.g. "UseDevelopmentStorage=true" for Azurite) to run.
/// </summary>
public class TableStorageIntegrationTests
{
    [SkippableFact]
    public async Task Reserve_is_atomic_against_the_real_table()
    {
        var connectionString = Environment.GetEnvironmentVariable("TABLES_CONNECTION_STRING");
        Skip.If(string.IsNullOrWhiteSpace(connectionString), "TABLES_CONNECTION_STRING not set; skipping Table integration test.");

        var tableName = "refundidemtest" + Guid.NewGuid().ToString("N")[..8];
        var serviceClient = new TableServiceClient(connectionString);
        var table = serviceClient.GetTableClient(tableName);
        await table.CreateIfNotExistsAsync();

        try
        {
            var store = new TableIdempotencyStore(table);
            const string key = "integration-key";

            var first = await store.TryReserveAsync(key, "refund-A");
            var second = await store.TryReserveAsync(key, "refund-B");
            var reserved = await store.GetReservedRefundIdAsync(key);

            Assert.True(first);
            Assert.False(second);          // atomic insert-or-fail
            Assert.Equal("refund-A", reserved);
        }
        finally
        {
            await table.DeleteAsync();
        }
    }
}
