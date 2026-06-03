namespace Refunds.Core.Models;

/// <summary>
/// An authoritative, point-in-time view of a single order line. <see cref="UnitPrice"/> is
/// the per-unit gross in integer minor units; refund amounts are always
/// <c>UnitPrice × quantity</c> (never derived from a displayed line total), so three units
/// at 33 sum to 99 and are never silently rounded up to a 100 line total (SETUP PROMPT 6B.3).
/// </summary>
public sealed record OrderLineSnapshot(
    string LineItemId,
    Money UnitPrice,
    int Quantity,
    int QuantityRefunded)
{
    /// <summary>Units still eligible to refund (original minus already-refunded).</summary>
    public int RemainingQuantity => Quantity - QuantityRefunded;

    /// <summary>Refundable amount for the remaining units, in minor units.</summary>
    public Money RemainingRefundable => UnitPrice.MultiplyBy(RemainingQuantity);
}

/// <summary>
/// An authoritative, point-in-time view of an order: its lines plus shipping. The
/// <see cref="Currency"/> is the order currency; a line whose <see cref="OrderLineSnapshot.UnitPrice"/>
/// is in a different currency indicates a mixed-currency order (rejected — SETUP PROMPT 6B.4).
/// </summary>
public sealed record OrderSnapshot(
    string OrderId,
    Currency Currency,
    IReadOnlyList<OrderLineSnapshot> Lines,
    Money ShippingAmount,
    Money ShippingRefunded)
{
    /// <summary>Shipping still eligible to refund.</summary>
    public Money ShippingRefundable => ShippingAmount.Subtract(ShippingRefunded);

    /// <summary>True when there is no shipping left to refund (already fully refunded).</summary>
    public bool ShippingFullyRefunded => !ShippingRefundable.IsPositive;

    /// <summary>Return items recorded against the order (commercetools returnInfo). Optional.</summary>
    public IReadOnlyList<ReturnItemSnapshot> Returns { get; init; } = [];
}

/// <summary>
/// A return item from the order's return history (commercetools <c>returnInfo</c>). A refund
/// can be associated with a return; when it settles, the return's payment state is set to
/// <c>Refunded</c>.
/// </summary>
public sealed record ReturnItemSnapshot(
    string ReturnItemId,
    string LineItemId,
    int Quantity,
    string? ShipmentState,
    string? PaymentState);
