using AppInt.LogisticsWarehousing.Mapper.Resources.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Mapper.Tests.Support;

internal static class TestServiceProviderFactory
{
    public static ServiceProvider Create()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug));
        services.AddGenericMapperPlatform();
        return services.BuildServiceProvider();
    }
}

