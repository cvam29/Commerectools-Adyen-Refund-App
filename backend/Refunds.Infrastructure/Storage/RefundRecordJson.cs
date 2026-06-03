using Refunds.Core.Models;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Serializes <see cref="RefundRecord"/> to/from JSON for storage in a single Table/Cosmos
/// column (delegates to <see cref="StorageJson"/>). Money stays integer minor units.
/// </summary>
public static class RefundRecordJson
{
    public static string Serialize(RefundRecord record) => StorageJson.Serialize(record);

    public static RefundRecord Deserialize(string json) => StorageJson.Deserialize<RefundRecord>(json);
}
