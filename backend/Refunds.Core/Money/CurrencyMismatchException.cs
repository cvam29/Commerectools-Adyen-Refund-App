namespace Refunds.Core;

/// <summary>
/// Thrown when an arithmetic or comparison operation is attempted between two
/// <see cref="Money"/> values of different currencies. Money never silently converts.
/// </summary>
public sealed class CurrencyMismatchException : InvalidOperationException
{
    public Currency Left { get; }
    public Currency Right { get; }

    public CurrencyMismatchException(Currency left, Currency right)
        : base($"Cannot operate on Money of different currencies: '{left.Code}' vs '{right.Code}'.")
    {
        Left = left;
        Right = right;
    }
}
