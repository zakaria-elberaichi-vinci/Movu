using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Configurations;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Enums;
using Microsoft.OpenApi.Models;

namespace AppInt.LogisticsWarehousing.FunctionApp.OpenApi;

public sealed class OpenApiConfigurationOptions : DefaultOpenApiConfigurationOptions
{
    public override OpenApiInfo Info { get; set; } = new()
    {
        Version = "v1",
        Title = "AppInt Logistics Warehousing Mapping and Flow API",
        Description = "Generic platform for exercising registered mappings and flows through Azure Functions endpoints."
    };

    public override OpenApiVersionType OpenApiVersion { get; set; } = OpenApiVersionType.V3;

    public override bool IncludeRequestingHostName { get; set; } = true;

    public override bool ForceHttp { get; set; } = false;

    public override bool ForceHttps { get; set; } = false;
}
