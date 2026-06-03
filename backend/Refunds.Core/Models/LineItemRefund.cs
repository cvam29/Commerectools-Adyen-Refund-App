namespace Refunds.Core.Models;

/// <summary>
/// A request to refund a quantity of a specific order line. The monetary amount is never
/// supplied by the caller — it is computed server-side by the RefundAmountCalculator from
/// the authoritative <see cref="OrderSnapshot"/>.
/// </summary>
public sealed record LineItemRefund(string LineItemId, int Quantity);
