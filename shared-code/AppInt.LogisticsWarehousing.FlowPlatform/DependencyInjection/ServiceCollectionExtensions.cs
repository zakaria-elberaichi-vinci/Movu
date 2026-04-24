using System.Reflection;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Validation;
using AppInt.LogisticsWarehousing.FlowPlatform.Services;
using AppInt.LogisticsWarehousing.FlowPlatform.Formats;
using AppInt.LogisticsWarehousing.FlowPlatform.Services;
using AppInt.LogisticsWarehousing.FlowPlatform.Interfaces;
using AppInt.LogisticsWarehousing.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowPlatform.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyModel;

namespace AppInt.LogisticsWarehousing.FlowPlatform.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGenericMapperPlatform(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddOptions<MapperStorageOptions>();
        if (configuration is not null)
        {
            services.Configure<MapperStorageOptions>(configuration.GetSection("MapperPlatform:Storage"));
        }

        services.AddSingleton<IBlobStorageGateway, BlobStorageGateway>();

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

    public static IServiceCollection AddFlowExecutionHandlers(this IServiceCollection services, params Assembly[] assemblies)
    {
        services.AddHttpClient();

        var resolvedAssemblies = FlowExecutorAssemblyDiscovery.Resolve(assemblies);
        foreach (var handlerType in DiscoverClosedHandlers<IFlowExecutionHandler>(resolvedAssemblies))
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IFlowExecutionHandler), handlerType));
        }

        RegisterNamedInterfaceServices(services, resolvedAssemblies);
        return services;
    }

    private static IEnumerable<Type> DiscoverClosedHandlers<THandler>(IEnumerable<Assembly> assemblies)
    {
        var handlerInterface = typeof(THandler);

        return assemblies
            .SelectMany(FlowExecutorAssemblyDiscovery.GetLoadableTypes)
            .Where(type => type is { IsAbstract: false, IsInterface: false } && handlerInterface.IsAssignableFrom(type))
            .Distinct();
    }

    private static void RegisterNamedInterfaceServices(IServiceCollection services, IEnumerable<Assembly> assemblies)
    {
        foreach (var implementationType in assemblies.SelectMany(FlowExecutorAssemblyDiscovery.GetLoadableTypes))
        {
            if (implementationType is { IsAbstract: true } or { IsInterface: true })
            {
                continue;
            }

            if (typeof(IFlowExecutionHandler).IsAssignableFrom(implementationType))
            {
                continue;
            }

            var matchingInterface = implementationType
                .GetInterfaces()
                .FirstOrDefault(interfaceType => string.Equals(
                    interfaceType.Name,
                    $"I{implementationType.Name}",
                    StringComparison.Ordinal));

            if (matchingInterface is not null)
            {
                services.TryAddSingleton(matchingInterface, implementationType);
            }
        }
    }
}

internal static class FlowExecutorAssemblyDiscovery
{
    public static IReadOnlyCollection<Assembly> Resolve(params Assembly[] assemblies)
    {
        if (assemblies.Length > 0)
        {
            return assemblies
                .Where(assembly => assembly is not null)
                .Distinct()
                .ToArray();
        }

        var candidates = new HashSet<Assembly>();
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (IsApplicationAssembly(assembly.GetName().Name))
            {
                candidates.Add(assembly);
            }
        }

        var runtimeLibraries = DependencyContext.Default?.RuntimeLibraries ?? [];
        foreach (var runtimeLibrary in runtimeLibraries)
        {
            if (!IsApplicationAssembly(runtimeLibrary.Name))
            {
                continue;
            }

            try
            {
                candidates.Add(Assembly.Load(new AssemblyName(runtimeLibrary.Name)));
            }
            catch
            {
                // Ignore assemblies that are not loadable in this host.
            }
        }

        return candidates
            .Where(ContainsFlowHandler)
            .ToArray();
    }

    public static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.DefinedTypes.Select(type => type.AsType());
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type is not null).Cast<Type>();
        }
    }

    private static bool ContainsFlowHandler(Assembly assembly)
    {
        return GetLoadableTypes(assembly).Any(type =>
            type is { IsAbstract: false, IsInterface: false } &&
            typeof(IFlowExecutionHandler).IsAssignableFrom(type));
    }

    private static bool IsApplicationAssembly(string? assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName))
        {
            return false;
        }

        return assemblyName.StartsWith("AppInt.", StringComparison.OrdinalIgnoreCase);
    }
}
