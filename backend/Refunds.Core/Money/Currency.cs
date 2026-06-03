using System.Collections.Frozen;

// Money primitives live in the root Refunds.Core namespace (not Refunds.Core.Money) so the
// type `Money` is never shadowed by a like-named namespace when referenced from sibling
// namespaces (Models, Abstractions, Refunds). They remain in the Money/ folder.
namespace Refunds.Core;

/// <summary>
/// An ISO-4217 currency: an alpha-3 code plus the number of fraction digits (the minor
/// unit exponent). The fraction digits drive how many minor units make one major unit
/// (e.g. USD = 2 → 100 minor units per dollar; JPY = 0 → no implicit ×100).
/// </summary>
public readonly record struct Currency
{
    /// <summary>ISO-4217 alpha-3 code, upper-cased (e.g. "USD", "EUR", "JPY").</summary>
    public string Code { get; }

    /// <summary>Number of fraction digits (minor unit exponent); 0 for zero-decimal currencies.</summary>
    public int FractionDigits { get; }

    public Currency(string code, int fractionDigits)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Currency code must be a non-empty ISO-4217 alpha-3 code.", nameof(code));
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (normalized.Length != 3 || !normalized.All(char.IsLetter))
        {
            throw new ArgumentException($"Currency code '{code}' is not a valid ISO-4217 alpha-3 code.", nameof(code));
        }

        if (fractionDigits is < 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(fractionDigits), fractionDigits, "Fraction digits must be between 0 and 4.");
        }

        Code = normalized;
        FractionDigits = fractionDigits;
    }

    /// <summary>
    /// Minor unit exponents for common ISO-4217 currencies. Not exhaustive — callers that
    /// receive an explicit exponent from commercetools/Adyen should use the
    /// <see cref="Currency(string,int)"/> constructor instead of relying on this table.
    /// </summary>
    private static readonly FrozenDictionary<string, int> KnownFractionDigits =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["USD"] = 2,
            ["EUR"] = 2,
            ["GBP"] = 2,
            ["AUD"] = 2,
            ["CAD"] = 2,
            ["CHF"] = 2,
            ["CNY"] = 2,
            ["INR"] = 2,
            ["SEK"] = 2,
            ["NOK"] = 2,
            ["DKK"] = 2,
            ["PLN"] = 2,
            ["JPY"] = 0,
            ["KRW"] = 0,
            ["HUF"] = 2,
            ["ISK"] = 0,
            ["CLP"] = 0,
            ["VND"] = 0,
            ["BHD"] = 3,
            ["KWD"] = 3,
            ["OMR"] = 3,
            ["TND"] = 3,
            ["JOD"] = 3,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Resolves a currency from its ISO-4217 code using the known-currency table.
    /// Throws if the code is unknown — callers with an authoritative fraction-digit value
    /// (from the gateway/commerce platform) should construct <see cref="Currency"/> directly.
    /// </summary>
    public static Currency FromCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Currency code must be a non-empty ISO-4217 alpha-3 code.", nameof(code));
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (!KnownFractionDigits.TryGetValue(normalized, out var digits))
        {
            throw new ArgumentException(
                $"Unknown currency code '{code}'. Construct Currency(code, fractionDigits) with an explicit exponent.",
                nameof(code));
        }

        return new Currency(normalized, digits);
    }

    public override string ToString() => Code;
}
