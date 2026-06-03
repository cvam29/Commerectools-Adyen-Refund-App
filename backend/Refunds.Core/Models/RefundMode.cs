namespace Refunds.Core.Models;

/// <summary>
/// The three symmetric refund modes. See SETUP PROMPT §1:
/// <list type="bullet">
///   <item><see cref="ItemOnly"/> — selected line(s) × qty; shipping excluded.</item>
///   <item><see cref="ShippingOnly"/> — shipping only; items excluded.</item>
///   <item><see cref="FullOrder"/> — all remaining items + remaining shipping.</item>
/// </list>
/// </summary>
public enum RefundMode
{
    ItemOnly,
    ShippingOnly,
    FullOrder,
}
