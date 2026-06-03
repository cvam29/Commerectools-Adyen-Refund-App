namespace Refunds.Core;

/// <summary>
/// A monetary amount: integer minor units bound to an explicit <see cref="Currency"/>.
/// Arithmetic and comparison throw <see cref="CurrencyMismatchException"/> across
/// currencies — there is no implicit conversion and no floating-point representation.
/// This is the only money type permitted in the domain; the Architecture tests fail the
/// build if a <c>decimal</c>/<c>double</c>/<c>float</c> is used for an amount.
/// </summary>
public readonly record struct Money : IComparable<Money>
{
    public MinorUnits Amount { get; }
    public Currency Currency { get; }

    public Money(MinorUnits amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public Money(long minorUnits, Currency currency)
        : this(new MinorUnits(minorUnits), currency)
    {
    }

    /// <summary>The raw signed minor-unit value (e.g. cents).</summary>
    public long ToInt64() => Amount.Value;

    public bool IsZero => Amount.IsZero;
    public bool IsNegative => Amount.IsNegative;
    public bool IsPositive => Amount.IsPositive;

    public static Money Zero(Currency currency) => new(MinorUnits.Zero, currency);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    /// <summary>Multiplies by a whole quantity (e.g. unit price × line quantity).</summary>
    public Money MultiplyBy(long quantity) => new(Amount * quantity, Currency);

    public static Money operator +(Money a, Money b) => a.Add(b);
    public static Money operator -(Money a, Money b) => a.Subtract(b);
    public static Money operator *(Money a, long quantity) => a.MultiplyBy(quantity);

    public static bool operator <(Money a, Money b) { a.EnsureSameCurrency(b); return a.Amount < b.Amount; }
    public static bool operator >(Money a, Money b) { a.EnsureSameCurrency(b); return a.Amount > b.Amount; }
    public static bool operator <=(Money a, Money b) { a.EnsureSameCurrency(b); return a.Amount <= b.Amount; }
    public static bool operator >=(Money a, Money b) { a.EnsureSameCurrency(b); return a.Amount >= b.Amount; }

    public int CompareTo(Money other)
    {
        EnsureSameCurrency(other);
        return Amount.CompareTo(other.Amount);
    }

    private void EnsureSameCurrency(Money other)
    {
        if (!Currency.Equals(other.Currency))
        {
            throw new CurrencyMismatchException(Currency, other.Currency);
        }
    }

    public override string ToString() => $"{Amount} {Currency.Code}";
}
