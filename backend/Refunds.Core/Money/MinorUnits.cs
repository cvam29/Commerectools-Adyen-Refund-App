namespace Refunds.Core;

/// <summary>
/// An integer count of currency minor units (e.g. cents). Currency-agnostic: it carries
/// no currency, so it cannot by itself prevent cross-currency arithmetic — that guard
/// lives in <see cref="Money"/>. Exists to make the "money is integer minor units" rule
/// explicit in the type system; there is no floating-point representation anywhere.
/// </summary>
public readonly record struct MinorUnits : IComparable<MinorUnits>
{
    public long Value { get; }

    public MinorUnits(long value) => Value = value;

    public static MinorUnits Zero => new(0);

    public bool IsZero => Value == 0;
    public bool IsNegative => Value < 0;
    public bool IsPositive => Value > 0;

    public static MinorUnits operator +(MinorUnits a, MinorUnits b) => new(checked(a.Value + b.Value));
    public static MinorUnits operator -(MinorUnits a, MinorUnits b) => new(checked(a.Value - b.Value));
    public static MinorUnits operator *(MinorUnits a, long factor) => new(checked(a.Value * factor));

    public static bool operator <(MinorUnits a, MinorUnits b) => a.Value < b.Value;
    public static bool operator >(MinorUnits a, MinorUnits b) => a.Value > b.Value;
    public static bool operator <=(MinorUnits a, MinorUnits b) => a.Value <= b.Value;
    public static bool operator >=(MinorUnits a, MinorUnits b) => a.Value >= b.Value;

    public int CompareTo(MinorUnits other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
