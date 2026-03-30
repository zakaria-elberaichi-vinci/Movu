using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Configurations;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Enums;
using Microsoft.OpenApi.Models;

namespace AppInt.LogisticsWarehousing.Mapper.FunctionApp.OpenApi;

public sealed class MapperOpenApiConfigurationOptions : DefaultOpenApiConfigurationOptions
{
    public override OpenApiInfo Info { get; set; } = new()
    {
        Version = "v1",
        Title = "AppInt Logistics Warehousing Mapper API",
        Description = "Generic mapping platform for exercising registered mappings through a single Azure Functions endpoint."
    };

    public override OpenApiVersionType OpenApiVersion { get; set; } = OpenApiVersionType.V3;

    public override bool IncludeRequestingHostName { get; set; } = true;

    public override bool ForceHttp { get; set; } = false;

    public override bool ForceHttps { get; set; } = false;
}
