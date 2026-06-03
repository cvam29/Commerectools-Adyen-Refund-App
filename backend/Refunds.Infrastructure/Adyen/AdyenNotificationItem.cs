namespace Refunds.Infrastructure.Adyen;

/// <summary>An Adyen amount: integer minor units + ISO currency (as it appears on the wire).</summary>
public sealed record AdyenAmount(long Value, string Currency);

/// <summary>
/// The subset of an Adyen standard-webhook <c>NotificationRequestItem</c> needed to verify
/// the HMAC signature and drive the saga. Deserialized from the webhook payload.
/// </summary>
public sealed record AdyenNotificationItem
{
    public required string PspReference { get; init; }

    /// <summary>The reference of the original payment for a modification (refund); may be empty.</summary>
    public string? OriginalReference { get; init; }

    public required string MerchantAccountCode { get; init; }

    public required string MerchantReference { get; init; }

    public required AdyenAmount Amount { get; init; }

    public required string EventCode { get; init; }

    public required bool Success { get; init; }

    /// <summary>The signature from <c>additionalData.hmacSignature</c>.</summary>
    public string? HmacSignature { get; init; }
}
