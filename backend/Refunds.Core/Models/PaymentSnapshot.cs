namespace Refunds.Core.Models;

/// <summary>
/// An authoritative, point-in-time view of the payment backing an order.
/// <see cref="Captured"/> and <see cref="Refunded"/> are totals (summed across all capture
/// and refund transactions — SETUP PROMPT 6B.1). Refundable money is <c>Captured − Refunded</c>;
/// an authorized-but-not-captured payment has <see cref="Captured"/> == 0 (→ NotCaptured, 6A.4).
/// </summary>
public sealed record PaymentSnapshot(
    string PaymentId,
    Currency Currency,
    Money Authorized,
    Money Captured,
    Money Refunded,
    string? GatewayReference = null)
{
    /// <summary>Money still eligible to refund at the payment level (Captured − Refunded).</summary>
    public Money Refundable => Captured.Subtract(Refunded);

    /// <summary>Whether any funds have actually been captured (not merely authorized).</summary>
    public bool IsCaptured => Captured.IsPositive;
}
