namespace Refunds.Core.Models;

/// <summary>
/// The refund modes. See SETUP PROMPT §1:
/// <list type="bullet">
///   <item><see cref="ItemOnly"/> — selected line(s) × qty; shipping excluded.</item>
///   <item><see cref="ShippingOnly"/> — shipping only; items excluded.</item>
///   <item><see cref="FullOrder"/> — all remaining items + remaining shipping.</item>
///   <item><see cref="ItemsAndShipping"/> — selected line(s) × qty + remaining shipping
///   (a partial return where shipping is also refunded). Distinct from
///   <see cref="FullOrder"/>, which always covers every remaining line.</item>
/// </list>
/// Values are appended (never reordered) so persisted ordinals stay stable.
/// </summary>
public enum RefundMode
{
    ItemOnly,
    ShippingOnly,
    FullOrder,
    ItemsAndShipping,
}
