using AppInt.LogisticsWarehousing.Mapper.Resources.DependencyInjection;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Mapper.Tests.Support;

internal static class TestServiceProviderFactory
{
    public static ServiceProvider Create(IBlobStorageGateway? blobStorageGateway = null, string? defaultAccountName = null)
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

        if (blobStorageGateway is not null)
        {
            services.AddSingleton(blobStorageGateway);
        }

        return services.BuildServiceProvider();
    }
}
