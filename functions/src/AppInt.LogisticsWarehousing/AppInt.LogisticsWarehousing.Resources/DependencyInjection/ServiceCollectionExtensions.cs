using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Formats;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Services;
using AppInt.LogisticsWarehousing.Resources.Validation;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.FlowExecutors.Validation;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Reflection;
using System.Xml.Linq;

namespace AppInt.LogisticsWarehousing.Resources.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGenericMapperPlatform(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddOptions<MapperStorageOptions>();
        if (configuration is not null)
        {
            services.Configure<MapperStorageOptions>(configuration.GetSection("MapperPlatform:Storage"));
        }

        services.AddSingleton<IRequestContractParser, RequestContractParser>();
        services.AddSingleton<IResponseFactory, ResponseFactory>();
        services.AddSingleton<IMappingExecutionService, MappingExecutionService>();
        services.AddSingleton<IMappingRegistry, MappingRegistry>();
        services.AddSingleton<IBlobStorageGateway, BlobStorageGateway>();
        services.AddSingleton<IValidator<MappingExecutionRequest>, MappingExecutionRequestValidator>();

        services.AddSingleton<IFlowRequestContractParser, FlowRequestContractParser>();
        services.AddSingleton<IFlowResponseFactory, FlowResponseFactory>();
        services.AddSingleton<IFlowExecutionService, FlowExecutionService>();
        services.AddSingleton<IFlowRegistry, FlowRegistry>();
        services.AddSingleton<IValidator<FlowExecutionRequest>, FlowExecutionRequestValidator>();

        services.AddSingleton<IFormatReader, JsonFormatReader>();
        services.AddSingleton<IFormatReader, XmlFormatReader>();
        services.AddSingleton<IFormatWriter, JsonFormatWriter>();
        services.AddSingleton<IFormatWriter, XmlFormatWriter>();

        return services;
    }

    public static IServiceCollection AddMappingExecutionHandlers(this IServiceCollection services, params Assembly[] assemblies)
    {
        foreach (var handlerType in DiscoverClosedHandlers<IMappingHandler>(assemblies))
        {
            services.AddSingleton(typeof(IMappingHandler), handlerType);
        }

        return services;
    }

    public static IServiceCollection AddFlowExecutionHandlers(this IServiceCollection services, params Assembly[] assemblies)
    {
        services.AddHttpClient();

        foreach (var handlerType in DiscoverClosedHandlers<IFlowExecutionHandler>(assemblies))
        {
            services.AddSingleton(typeof(IFlowExecutionHandler), handlerType);
        }

        return services;
    }

    private static IEnumerable<Type> DiscoverClosedHandlers<THandler>(IEnumerable<Assembly> assemblies)
    {
        var handlerInterface = typeof(THandler);

        return assemblies
            .SelectMany(assembly => assembly.DefinedTypes)
            .Where(type => type is { IsAbstract: false, IsInterface: false } && handlerInterface.IsAssignableFrom(type))
            .Select(type => type.AsType())
            .Distinct();
    }
}
