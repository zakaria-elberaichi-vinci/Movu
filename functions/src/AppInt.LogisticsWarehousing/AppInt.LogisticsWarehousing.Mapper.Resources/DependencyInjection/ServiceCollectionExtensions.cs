using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Formats;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Services;
using AppInt.LogisticsWarehousing.Mapper.Resources.Validation;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.DependencyInjection;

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

        services.AddSingleton<IFormatReader, JsonFormatReader>();
        services.AddSingleton<IFormatReader, XmlFormatReader>();
        services.AddSingleton<IFormatWriter, JsonFormatWriter>();
        services.AddSingleton<IFormatWriter, XmlFormatWriter>();

        services.AddSingleton<IMappingHandler, XmlToJsonBasicMappingHandler>();
        services.AddSingleton<IMappingHandler, JsonToJsonBasicMappingHandler>();
        services.AddSingleton<IMappingHandler, JsonOrderToOrderLinesMappingHandler>();

        services.AddSingleton<IMappingDefinition>(new MappingDefinition(
            "xml-to-json-basic",
            "XML document to normalized JSON payload",
            FormatNames.Xml,
            [FormatNames.Json, FormatNames.Xml],
            typeof(XDocument),
            typeof(Dictionary<string, object?>),
            "1.0.0"));

        services.AddSingleton<IMappingDefinition>(new MappingDefinition(
            "json-to-json-basic",
            "JSON document to normalized JSON payload",
            FormatNames.Json,
            [FormatNames.Json, FormatNames.Xml],
            typeof(JsonElement),
            typeof(Dictionary<string, object?>),
            "1.0.0"));

        services.AddSingleton<IMappingDefinition>(new MappingDefinition(
            "json-order-to-order-lines",
            "Verbose order document to condensed order lines JSON payload",
            FormatNames.Json,
            [FormatNames.Json, FormatNames.Xml],
            typeof(JsonElement),
            typeof(Dictionary<string, object?>),
            "1.0.0"));

        return services;
    }
}
