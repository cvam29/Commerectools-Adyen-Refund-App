using System.Text;
using System.Text.RegularExpressions;

namespace Refunds.Infrastructure.Telemetry;

/// <summary>
/// Guarantees PAN/PII never serialise to logs (SETUP PROMPT 6G.6). <see cref="RedactText"/>
/// masks card-number-like runs (keeping only the last 4 digits); <see cref="Sanitize"/>
/// redacts values for known-sensitive keys and runs the rest through PAN masking.
/// </summary>
public static partial class LogRedactor
{
    [GeneratedRegex(@"\d(?:[ -]?\d){12,18}")]
    private static partial Regex CardLikeRegex();

    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "cardNumber", "pan", "cardnumber", "cvc", "cvv", "cvc2", "cvv2",
        "securityCode", "expiryDate", "expiryMonth", "expiryYear", "iban", "accountNumber", "ssn",
    };

    public static string RedactText(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input ?? string.Empty;
        }

        return CardLikeRegex().Replace(input, match => MaskKeepingLast4(match.Value));
    }

    public static IReadOnlyDictionary<string, string> Sanitize(IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var result = new Dictionary<string, string>(data.Count, StringComparer.Ordinal);
        foreach (var (key, value) in data)
        {
            result[key] = SensitiveKeys.Contains(key) ? "[REDACTED]" : RedactText(value);
        }

        return result;
    }

    private static string MaskKeepingLast4(string match)
    {
        var totalDigits = match.Count(char.IsDigit);
        if (totalDigits < 13)
        {
            return match;
        }

        var builder = new StringBuilder(match.Length);
        var seen = 0;
        foreach (var ch in match)
        {
            if (char.IsDigit(ch))
            {
                seen++;
                builder.Append(seen > totalDigits - 4 ? ch : '*');
            }
            else
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }
}
