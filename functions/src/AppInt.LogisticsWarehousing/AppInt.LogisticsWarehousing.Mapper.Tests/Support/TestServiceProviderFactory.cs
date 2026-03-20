using AppInt.LogisticsWarehousing.Mapper.Resources.DependencyInjection;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Mapper.Tests.Support;

internal static class TestServiceProviderFactory
{
    public static ServiceProvider Create(IBlobStorageGateway? blobStorageGateway = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug));
        services.AddGenericMapperPlatform();

        if (blobStorageGateway is not null)
        {
            services.AddSingleton(blobStorageGateway);
        }

        return services.BuildServiceProvider();
    }
}
