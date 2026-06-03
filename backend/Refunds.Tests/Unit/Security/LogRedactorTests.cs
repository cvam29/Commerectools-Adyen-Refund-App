using Refunds.Infrastructure.Telemetry;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers SETUP PROMPT 6G.6: PAN/PII never serialise to logs. The redactor masks card numbers
/// (keeping only the last 4) and redacts known-sensitive fields.
/// </summary>
public class LogRedactorTests
{
    [Fact]
    public void Masks_a_spaced_card_number_keeping_only_the_last_four()
    {
        var result = LogRedactor.RedactText("card 4111 1111 1111 1111 used");

        Assert.DoesNotContain("4111 1111 1111", result, StringComparison.Ordinal);
        Assert.Contains("1111 used", result, StringComparison.Ordinal);
        Assert.Contains("*", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Masks_an_unspaced_card_number()
    {
        var result = LogRedactor.RedactText("pan=4111111111111111;");

        Assert.DoesNotContain("4111111111111111", result, StringComparison.Ordinal);
        Assert.EndsWith("1111;", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Leaves_non_card_text_unchanged()
    {
        const string text = "Refund refund-abc for order order-1 succeeded.";

        Assert.Equal(text, LogRedactor.RedactText(text));
    }

    [Fact]
    public void Sanitize_redacts_sensitive_fields_and_keeps_the_rest()
    {
        var input = new Dictionary<string, string>
        {
            ["cardNumber"] = "4111111111111111",
            ["cvc"] = "737",
            ["orderId"] = "order-1",
            ["amount"] = "1000",
        };

        var result = LogRedactor.Sanitize(input);

        Assert.Equal("[REDACTED]", result["cardNumber"]);
        Assert.Equal("[REDACTED]", result["cvc"]);
        Assert.Equal("order-1", result["orderId"]);
        Assert.Equal("1000", result["amount"]);
    }
}
