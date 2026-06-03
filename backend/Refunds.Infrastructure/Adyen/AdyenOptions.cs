namespace Refunds.Infrastructure.Adyen;

/// <summary>
/// Configuration for the Adyen gateway. Secrets (<see cref="ApiKey"/>, <see cref="HmacKey"/>)
/// are loaded from Key Vault references at runtime — never committed.
/// </summary>
public sealed record AdyenOptions
{
    /// <summary>Adyen Checkout API version. Verified against current docs (see AdyenPaymentGateway).</summary>
    public const string ApiVersion = "v72";

    public required string ApiKey { get; init; }
    public required string MerchantAccount { get; init; }

    /// <summary>Hex-encoded HMAC key used to verify webhook signatures.</summary>
    public required string HmacKey { get; init; }

    /// <summary>Base URL, e.g. https://checkout-test.adyen.com (test) or the live endpoint.</summary>
    public string BaseUrl { get; init; } = "https://checkout-test.adyen.com";

    /// <summary>Maximum number of retries (in addition to the initial attempt) for retryable failures.</summary>
    public int MaxRetries { get; init; } = 3;

    public TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromMilliseconds(200);

    public int CircuitBreakerThreshold { get; init; } = 5;

    public TimeSpan CircuitBreakerCooldown { get; init; } = TimeSpan.FromSeconds(30);
}
