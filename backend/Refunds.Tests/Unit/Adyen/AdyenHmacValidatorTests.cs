using Refunds.Infrastructure.Adyen;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers SETUP PROMPT 6E.1 — the webhook HMAC must be verified before ANY processing.
/// Uses Adyen's published known-answer vector as an independent oracle, so a passing test
/// validates both the implementation and our understanding of the scheme.
/// Scheme verified against https://docs.adyen.com/development-resources/webhooks/secure-webhooks/verify-hmac-signatures
/// </summary>
public class AdyenHmacValidatorTests
{
    // Adyen's documented test vector.
    private const string HmacKeyHex = "44782DEF547AAA06C910C43932B1EB0C71FC68D9D0C057550C48EC2ACF6BA056";
    private const string ExpectedSignature = "coqCmt/IZ4E3CzPvMY8zTjQVL5hYJUiBRg8UU+iCWo0=";

    private readonly AdyenHmacValidator _validator = new();

    private static AdyenNotificationItem SampleItem(string? hmac = null) => new()
    {
        PspReference = "7914073381342284",
        OriginalReference = "",
        MerchantAccountCode = "TestMerchant",
        MerchantReference = "TestPayment-1407325143704",
        Amount = new AdyenAmount(1130, "EUR"),
        EventCode = "AUTHORISATION",
        Success = true,
        HmacSignature = hmac,
    };

    [Fact]
    public void CalculateSignature_matches_the_published_vector()
    {
        var signature = _validator.CalculateSignature(SampleItem(), HmacKeyHex);

        Assert.Equal(ExpectedSignature, signature);
    }

    [Fact]
    public void IsValid_returns_true_for_a_correct_signature()
    {
        Assert.True(_validator.IsValid(SampleItem(ExpectedSignature), HmacKeyHex));
    }

    [Fact]
    public void IsValid_returns_false_for_a_forged_signature()   // 6E.1
    {
        Assert.False(_validator.IsValid(SampleItem("AAAAACmt/IZ4E3CzPvMY8zTjQVL5hYJUiBRg8UU+iCWo0="), HmacKeyHex));
    }

    [Fact]
    public void IsValid_returns_false_when_a_field_is_tampered()
    {
        var tampered = SampleItem(ExpectedSignature) with { Amount = new AdyenAmount(9999, "EUR") };

        Assert.False(_validator.IsValid(tampered, HmacKeyHex));
    }

    [Fact]
    public void Signature_round_trips_when_fields_contain_colons()
    {
        // Escaping prevents delimiter-collision attacks between adjacent fields.
        var item = SampleItem() with { MerchantReference = "order:123:abc" };

        var signature = _validator.CalculateSignature(item, HmacKeyHex);
        var verified = item with { HmacSignature = signature };

        Assert.True(_validator.IsValid(verified, HmacKeyHex));
    }
}
