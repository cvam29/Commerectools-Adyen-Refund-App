using System.Text.Json;
using System.Text.Json.Serialization;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Shared JSON options for persisting domain records to a single Table/Cosmos column. Enums
/// as strings, nulls omitted, and <see cref="MoneyJsonConverter"/> keeps money as integer
/// minor units (never a float).
/// </summary>
public static class StorageJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(), new MoneyJsonConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options)
            ?? throw new InvalidOperationException($"Failed to deserialize {typeof(T).Name}.");
}
