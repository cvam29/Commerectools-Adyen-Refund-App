using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Refunds.Infrastructure.Adyen;

/// <summary>
/// Verifies the HMAC-SHA256 signature of an Adyen standard webhook. The signing payload is
/// the colon-delimited concatenation of
/// <c>pspReference:originalReference:merchantAccountCode:merchantReference:value:currency:eventCode:success</c>,
/// with <c>\</c> and <c>:</c> escaped inside each value to prevent delimiter-collision attacks.
/// The hex HMAC key is decoded to bytes; the result is Base64-encoded and compared in constant
/// time to <c>additionalData.hmacSignature</c>.
///
/// Scheme verified against current Adyen docs (not recalled from memory):
/// https://docs.adyen.com/development-resources/webhooks/secure-webhooks/verify-hmac-signatures
/// </summary>
public sealed class AdyenHmacValidator
{
    public string CalculateSignature(AdyenNotificationItem item, string hmacKeyHex)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(hmacKeyHex);

        var payload = BuildSigningPayload(item);
        var key = Convert.FromHexString(hmacKeyHex);

        using var hmac = new HMACSHA256(key);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(hash);
    }

    /// <summary>
    /// True only if the item carries a signature that matches the one we compute. Constant-time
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

    private static string BuildSigningPayload(AdyenNotificationItem item)
    {
        string[] fields =
        [
            item.PspReference,
            item.OriginalReference ?? string.Empty,
            item.MerchantAccountCode,
            item.MerchantReference,
            item.Amount.Value.ToString(CultureInfo.InvariantCulture),
            item.Amount.Currency,
            item.EventCode,
            item.Success ? "true" : "false",
        ];

        return string.Join(':', fields.Select(Escape));
    }

    private static string Escape(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(":", "\\:", StringComparison.Ordinal);
}
