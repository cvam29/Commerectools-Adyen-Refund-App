using Azure.Data.Tables;
using commercetools.Sdk.Api;
using commercetools.Sdk.Api.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Refunds.Api.Processing;
using Refunds.Core.Abstractions;
using Refunds.Core.Refunds;
using Refunds.Infrastructure.Adyen;
using Refunds.Infrastructure.Commercetools;
using Refunds.Infrastructure.Common;
using Refunds.Infrastructure.Security;
using Refunds.Infrastructure.Storage;

namespace Refunds.Api;

/// <summary>
/// Composition root: wires the pure Core saga to the Infrastructure adapters. This is the only
/// place the layers are assembled; Core itself references none of these types.
/// </summary>
public static class RefundsServiceRegistration
{
    public static IServiceCollection AddRefundsServices(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // --- Core domain services (stateless) ---
        // RefundAmountCalculator and RefundValidator are static pure-function helpers, so they
        // aren't registered. Only the stateful domain services (clock, state machine) are.
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IIdGenerator, GuidIdGenerator>();
        services.AddSingleton<RefundStateMachine>();
        services.AddSingleton<RefundSaga>();

        // --- Durable storage (Azure Table) ---
        var storageConnection = configuration["AzureWebJobsStorage"] ?? "UseDevelopmentStorage=true";
        var tableService = new TableServiceClient(storageConnection);
        services.AddSingleton<IRefundStore>(_ => new TableRefundStore(tableService.GetTableClient("Refunds")));
        services.AddSingleton<IIdempotencyStore>(_ => new TableIdempotencyStore(tableService.GetTableClient("Idempotency")));
        services.AddSingleton<IAuditLog>(_ => new TableAuditLog(tableService.GetTableClient("AuditLog")));
        services.AddSingleton<IWebhookDeduplicationStore>(_ => new TableWebhookDeduplicationStore(tableService.GetTableClient("WebhookDedup")));

        // --- Adyen gateway ---
        var adyen = new AdyenOptions
        {
            ApiKey = configuration["Adyen:ApiKey"] ?? string.Empty,
            MerchantAccount = configuration["Adyen:MerchantAccount"] ?? string.Empty,
            HmacKey = configuration["Adyen:HmacKey"] ?? string.Empty,
            BaseUrl = configuration["Adyen:BaseUrl"] ?? "https://checkout-test.adyen.com",
        };
        services.AddSingleton(adyen);
        services.AddSingleton<AdyenHmacValidator>();
        var adyenHttpClient = new HttpClient();
        services.AddSingleton<IPaymentGateway>(sp =>
            new AdyenPaymentGateway(adyenHttpClient, adyen, sp.GetRequiredService<IClock>()));

        // --- commercetools ---
        services.AddSingleton(new CommercetoolsOptions());
        services.AddSingleton(new OptimisticConcurrencyRetrier());

        // Use the real commercetools SDK client when configured; otherwise fall back to a
        // placeholder that fails loudly (so the host still starts locally without creds).
        if (!string.IsNullOrWhiteSpace(configuration["Commercetools:ClientId"]))
        {
            services.UseCommercetoolsApi(configuration, "Commercetools");
            services.AddSingleton<ICommercetoolsClient>(sp =>
                new SdkCommercetoolsClient(sp.GetRequiredService<ProjectApiRoot>()));
        }
        else
        {
            services.AddSingleton<ICommercetoolsClient, UnconfiguredCommercetoolsClient>();
        }

        services.AddSingleton<ICommerceRepository>(sp => new CommercetoolsRepository(
            sp.GetRequiredService<ICommercetoolsClient>(),
            sp.GetRequiredService<OptimisticConcurrencyRetrier>(),
            sp.GetRequiredService<CommercetoolsOptions>()));

        // --- Security (authorization + rate limiting) ---
        services.AddSingleton(new AuthorizationOptions
        {
            RequiredRole = configuration["Authorization:RequiredRole"] ?? "refund-operator",
            ApproverRole = configuration["Authorization:ApproverRole"] ?? "refund-approver",
            ApprovalThresholdMinorUnits = ParseLong(configuration["Authorization:ApprovalThresholdMinorUnits"], 50_000),
            AmountCapMinorUnits = ParseLong(configuration["Authorization:AmountCapMinorUnits"], 100_000),
        });
        services.AddSingleton<IAuthorizationPolicy, RoleBasedAuthorizationPolicy>();
        services.AddSingleton<IRateLimiter>(sp =>
            new FixedWindowRateLimiter(maxRequests: 60, window: TimeSpan.FromMinutes(1), sp.GetRequiredService<IClock>()));

        // --- Webhook processing ---
        services.AddSingleton(sp => new WebhookProcessor(
            sp.GetRequiredService<AdyenHmacValidator>(),
            sp.GetRequiredService<IWebhookDeduplicationStore>(),
            sp.GetRequiredService<AdyenOptions>().HmacKey));

        return services;
    }

    private static long ParseLong(string? value, long fallback) =>
        long.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
}
