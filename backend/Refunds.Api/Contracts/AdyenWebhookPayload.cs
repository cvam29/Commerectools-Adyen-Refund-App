using Refunds.Infrastructure.Adyen;

namespace Refunds.Api.Contracts;

/// <summary>Adyen standard webhook payload (deserialized case-insensitively).</summary>
public sealed class AdyenWebhookPayload
{
    public List<AdyenNotificationItemWrapper>? NotificationItems { get; set; }
}

public sealed class AdyenNotificationItemWrapper
{
    public AdyenNotificationRequestItemDto? NotificationRequestItem { get; set; }
}

public sealed class AdyenNotificationRequestItemDto
{
    public string? PspReference { get; set; }
    public string? OriginalReference { get; set; }
    public string? MerchantAccountCode { get; set; }
    public string? MerchantReference { get; set; }
    public AdyenAmountDto? Amount { get; set; }
    public string? EventCode { get; set; }

    /// <summary>Adyen sends success as the string "true"/"false".</summary>
    public string? Success { get; set; }

    public Dictionary<string, string>? AdditionalData { get; set; }

    /// <summary>Maps the wire DTO to the domain notification item used by the HMAC validator.</summary>
    public AdyenNotificationItem ToNotificationItem() => new()
    {
        PspReference = PspReference ?? string.Empty,
        OriginalReference = OriginalReference,
        MerchantAccountCode = MerchantAccountCode ?? string.Empty,
        MerchantReference = MerchantReference ?? string.Empty,
        Amount = new AdyenAmount(Amount?.Value ?? 0, Amount?.Currency ?? string.Empty),
        EventCode = EventCode ?? string.Empty,
        Success = string.Equals(Success, "true", StringComparison.OrdinalIgnoreCase),
        HmacSignature = AdditionalData is not null && AdditionalData.TryGetValue("hmacSignature", out var sig) ? sig : null,
    };
}

public sealed class AdyenAmountDto
{
    public long Value { get; set; }
    public string? Currency { get; set; }
}
