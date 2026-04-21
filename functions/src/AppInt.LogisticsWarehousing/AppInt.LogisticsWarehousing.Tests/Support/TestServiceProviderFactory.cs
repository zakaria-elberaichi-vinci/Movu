using AppInt.LogisticsWarehousing.Resources.DependencyInjection;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Mappings.Incoming.Movu;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Tests.Support;

internal static class TestServiceProviderFactory
{
    public static ServiceProvider Create(
        IBlobStorageGateway? blobStorageGateway = null,
        string? defaultAccountName = null,
        IHttpClientFactory? httpClientFactory = null)
    {
        var services = new ServiceCollection();
        var configValues = new Dictionary<string, string?>
        {
            ["MovuApimGatewayUrl"] = "https://test-movu-apim.azure-api.net",
            ["MovuApimSubscriptionKey"] = "test-subscription-key",
            ["environment"] = "dev",
            ["businessFlow"] = "bemovu1120"
        };

        configValues["MapperPlatform:Storage:DefaultAccountName"] = defaultAccountName ?? "staappintegrationdev01";

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IMovuOutboundOrderUpsertService, MovuOutboundOrderUpsertService>();
        services.AddSingleton<IMovuOutboundOrderCancellationService, MovuOutboundOrderCancellationService>();
        services.AddSingleton<IMovuOutboundHandlingUnitStorageProfileService, MovuOutboundHandlingUnitStorageProfileService>();
        services.AddSingleton<IMovuOutboundHandlingUnitsQueryService, MovuOutboundHandlingUnitsQueryService>();
        services.AddGenericMapperPlatform(configuration);
        services.AddFlowExecutionHandlers(typeof(MovuIdOrderLinesFlowExecutionHandler).Assembly);
        services.AddMappingExecutionHandlers(typeof(JsonWebhookNotificationToWmTocoMappingHandler).Assembly);

        if (blobStorageGateway is not null)
        {
            services.AddSingleton(blobStorageGateway);
        }

        if (httpClientFactory is not null)
        {
            services.AddSingleton(httpClientFactory);
        }

        return services.BuildServiceProvider();
    }
}
