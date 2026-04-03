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
using System.Xml.Linq;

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

        services.AddSingleton<IMappingHandler, JsonWebhookNotificationToWmtocoMappingHandler>();

        services.AddSingleton<IMappingDefinition>(new MappingDefinition(
            MappingKeys.JsonWebhookNotificationToWmtoco,
            "Webhook notification payload to WMTCID03 SAP XML",
            FormatNames.Json,
            [FormatNames.Xml],
            typeof(WebhookNotificationEnvelope),
            typeof(XDocument),
            "1.0.0"));

        return services;
    }
}
