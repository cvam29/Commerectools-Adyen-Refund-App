using System.Security.Cryptography;
using System.Text;

// Alias the official Adyen SDK types with global:: to avoid the Refunds.Infrastructure.Adyen
// namespace shadowing the SDK's root `Adyen` namespace.
using SdkAmount = global::Adyen.Webhooks.Models.Amount;
using SdkHmacValidator = global::Adyen.Util.HmacValidator;
using SdkNotificationItem = global::Adyen.Webhooks.Models.NotificationRequestItem;

namespace Refunds.Infrastructure.Adyen;

/// <summary>
/// Verifies the HMAC-SHA256 signature of an Adyen standard webhook (SETUP PROMPT 6E.1).
/// Delegates the signing-payload construction + HMAC to the official Adyen .NET SDK
/// (<c>Adyen.Util.HmacValidator</c>) rather than hand-rolling the crypto, then compares in
/// constant time against the received signature.
///
/// Scheme reference (verified against current Adyen docs):
/// https://docs.adyen.com/development-resources/webhooks/secure-webhooks/verify-hmac-signatures
/// </summary>
public sealed class AdyenHmacValidator
{
    private readonly SdkHmacValidator _validator = new();

    public string CalculateSignature(AdyenNotificationItem item, string hmacKeyHex)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(hmacKeyHex);

        return _validator.CalculateHmac(ToSdkItem(item), hmacKeyHex);
    }

    /// <summary>
    /// True only if the item carries a signature matching the one we compute. Constant-time
    /// comparison avoids timing oracles. MUST be called before any webhook processing (6E.1).
    /// </summary>
    public bool IsValid(AdyenNotificationItem item, string hmacKeyHex)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (string.IsNullOrEmpty(item.HmacSignature))
        {
            return false;
        }

        var expected = CalculateSignature(item, hmacKeyHex);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(item.HmacSignature));
    }

    private static SdkNotificationItem ToSdkItem(AdyenNotificationItem item) => new()
    {
        PspReference = item.PspReference,
        OriginalReference = item.OriginalReference ?? string.Empty,
        MerchantAccountCode = item.MerchantAccountCode,
        MerchantReference = item.MerchantReference,
        EventCode = item.EventCode,
        Success = item.Success,
        Amount = new SdkAmount { Currency = item.Amount.Currency, Value = item.Amount.Value },
    };
}
