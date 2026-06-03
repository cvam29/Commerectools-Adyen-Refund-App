namespace Refunds.Core.Refunds;

/// <summary>The computed refund for a single line.</summary>
public sealed record LineRefundBreakdown(string LineItemId, int Quantity, Money Amount);

/// <summary>
/// The server-computed, authoritative breakdown of a refund: total = items + shipping.
/// Always in the order currency, always integer minor units.
/// </summary>
public sealed record RefundCalculation(
    Money Total,
    Money ItemsAmount,
    Money ShippingAmount,
    IReadOnlyList<LineRefundBreakdown> Lines);
