using System.Text.Json;
using System.Text.Json.Serialization;
using Refunds.Core;

namespace Refunds.Infrastructure.Storage;

/// <summary>
/// Serializes <see cref="Money"/> as <c>{ "minorUnits": &lt;long&gt;, "currency": "USD",
/// "fractionDigits": 2 }</c>. Lives in Infrastructure so the pure Core domain carries no
/// serialization attributes. Always integer minor units — never a floating representation.
/// </summary>
public sealed class MoneyJsonConverter : JsonConverter<Money>
{
    public override Money Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected a Money object.");
        }

        long minorUnits = 0;
        string? code = null;
        var fractionDigits = 2;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                continue;
            }

            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "minorUnits":
                    minorUnits = reader.GetInt64();
                    break;
                case "currency":
                    code = reader.GetString();
                    break;
                case "fractionDigits":
                    fractionDigits = reader.GetInt32();
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        if (code is null)
        {
            throw new JsonException("Money is missing its currency.");
        }

        return new Money(minorUnits, new Currency(code, fractionDigits));
    }

    public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteStartObject();
        writer.WriteNumber("minorUnits", value.ToInt64());
        writer.WriteString("currency", value.Currency.Code);
        writer.WriteNumber("fractionDigits", value.Currency.FractionDigits);
        writer.WriteEndObject();
    }
}
