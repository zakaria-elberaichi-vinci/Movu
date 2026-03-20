using AppInt.LogisticsWarehousing.Mapper.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.Mapper.FunctionApp.Middleware;
using AppInt.LogisticsWarehousing.Mapper.FunctionApp.OpenApi;
using AppInt.LogisticsWarehousing.Mapper.Resources.DependencyInjection;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.OpenApi.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Abstractions;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults(worker =>
    {
        worker.UseMiddleware<CorrelationMiddleware>();
        worker.UseMiddleware<ExceptionHandlingMiddleware>();
    })
    .ConfigureServices((context, services) =>
    {
        services
            .AddApplicationInsightsTelemetryWorkerService()
            .ConfigureFunctionsApplicationInsights()
            .AddSingleton<IOpenApiConfigurationOptions, MapperOpenApiConfigurationOptions>()
            .AddSingleton<IExecutionContextAccessor, ExecutionContextAccessor>()
            .AddGenericMapperPlatform(context.Configuration);
    })
    .ConfigureOpenApi()
    .Build();

host.Run();
