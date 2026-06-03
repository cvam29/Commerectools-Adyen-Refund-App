namespace Refunds.Core.Models;

/// <summary>
/// A structured, machine-readable refund failure: a stable <see cref="RefundErrorCode"/>
/// plus a human-readable message. Never carries PAN/PII (the message is safe to log).
/// </summary>
public sealed record RefundError(RefundErrorCode Code, string Message)
{
    public override string ToString() => $"{Code}: {Message}";
}
