using Refunds.Core.Models;

namespace Refunds.Core.Refunds;

/// <summary>
/// Computes the authoritative refund amount from the <see cref="OrderSnapshot"/> for each
/// refund mode. Pure integer minor-unit arithmetic — never derives amounts from a displayed
/// line total and never applies implicit currency scaling. The caller (RefundValidator)
/// validates lines/quantities/currency BEFORE invoking this; an unknown line here is a
/// programming error and throws.
/// </summary>
public static class RefundAmountCalculator
{
    public static RefundCalculation Calculate(RefundRequest request, OrderSnapshot order)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(order);

        var zero = Money.Zero(order.Currency);

        return request.Mode switch
        {
            RefundMode.ItemOnly => CalculateItemOnly(request, order, zero),
            RefundMode.ShippingOnly => CalculateShippingOnly(order, zero),
            RefundMode.FullOrder => CalculateFullOrder(order, zero),
            RefundMode.ItemsAndShipping => CalculateItemsAndShipping(request, order, zero),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Mode, "Unknown refund mode."),
        };
    }

    private static RefundCalculation CalculateItemOnly(RefundRequest request, OrderSnapshot order, Money zero)
    {
        var (items, breakdown) = SumSelectedLines(request, order, zero);

        // ItemOnly never includes shipping (6A.11).
        return new RefundCalculation(items, items, zero, breakdown);
    }

    private static RefundCalculation CalculateItemsAndShipping(RefundRequest request, OrderSnapshot order, Money zero)
    {
        var (items, breakdown) = SumSelectedLines(request, order, zero);

        // Selected lines + whatever shipping remains (may be zero if already refunded).
        var shipping = order.ShippingRefundable;
        return new RefundCalculation(items.Add(shipping), items, shipping, breakdown);
    }

    /// <summary>Sums the caller-selected lines (unit price × qty) into an items total + breakdown.</summary>
    private static (Money Items, List<LineRefundBreakdown> Breakdown) SumSelectedLines(
        RefundRequest request, OrderSnapshot order, Money zero)
    {
        var items = zero;
        var breakdown = new List<LineRefundBreakdown>(request.Lines.Count);

        foreach (var line in request.Lines)
        {
            var orderLine = order.Lines.FirstOrDefault(l => l.LineItemId == line.LineItemId)
                ?? throw new InvalidOperationException(
                    $"Line '{line.LineItemId}' is not on order '{order.OrderId}'.");

            var amount = orderLine.UnitPrice.MultiplyBy(line.Quantity);
            items = items.Add(amount);
            breakdown.Add(new LineRefundBreakdown(line.LineItemId, line.Quantity, amount));
        }

        return (items, breakdown);
    }

    private static RefundCalculation CalculateShippingOnly(OrderSnapshot order, Money zero)
    {
        var shipping = order.ShippingRefundable;
        return new RefundCalculation(shipping, zero, shipping, []);
    }

    private static RefundCalculation CalculateFullOrder(OrderSnapshot order, Money zero)
    {
        var items = zero;
        var breakdown = new List<LineRefundBreakdown>();

        foreach (var line in order.Lines)
        {
            if (line.RemainingQuantity <= 0)
            {
                continue;
            }

            var amount = line.RemainingRefundable;
            items = items.Add(amount);
            breakdown.Add(new LineRefundBreakdown(line.LineItemId, line.RemainingQuantity, amount));
        }

        var shipping = order.ShippingRefundable;
        return new RefundCalculation(items.Add(shipping), items, shipping, breakdown);
    }
}
