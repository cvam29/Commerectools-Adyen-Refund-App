using Azure.Data.Tables;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Refunds.Api.Processing;
using Refunds.Core.Abstractions;
using Refunds.Core.Refunds;
using Refunds.Infrastructure.Adyen;
using Refunds.Infrastructure.Commercetools;
using Refunds.Infrastructure.Common;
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
        services.AddSingleton<RefundAmountCalculator>();
        services.AddSingleton<RefundValidator>();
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
        // The live SDK-backed client is the documented integration boundary; until configured,
        // calls fail loudly rather than silently dropping refunds.
        services.AddSingleton<ICommercetoolsClient, UnconfiguredCommercetoolsClient>();
        services.AddSingleton<ICommerceRepository>(sp => new CommercetoolsRepository(
            sp.GetRequiredService<ICommercetoolsClient>(),
            sp.GetRequiredService<OptimisticConcurrencyRetrier>(),
            sp.GetRequiredService<CommercetoolsOptions>()));

        // --- Webhook processing ---
        services.AddSingleton(sp => new WebhookProcessor(
            sp.GetRequiredService<AdyenHmacValidator>(),
            sp.GetRequiredService<IWebhookDeduplicationStore>(),
            sp.GetRequiredService<AdyenOptions>().HmacKey));

        return services;
    }
}
