using AppInt.LogisticsWarehousing.Resources.DependencyInjection;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Google;
using AppInt.LogisticsWarehousing.MappingExecutors.Incoming.Movu;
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
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(string.IsNullOrWhiteSpace(defaultAccountName)
                ? []
                : new Dictionary<string, string?>
                {
                    ["MapperPlatform:Storage:DefaultAccountName"] = defaultAccountName
                })
            .Build();

        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug));
        services.AddGenericMapperPlatform(configuration);
        services.AddFlowExecutionHandlers(typeof(PingGoogleFlowExecutionHandler).Assembly);
        services.AddMappingExecutionHandlers(typeof(JsonWebhookNotificationToWmtocoMappingHandler).Assembly);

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
