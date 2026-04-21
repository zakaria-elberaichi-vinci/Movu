using AppInt.LogisticsWarehousing.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.FunctionApp.Middleware;
using AppInt.LogisticsWarehousing.FunctionApp.OpenApi;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using AppInt.LogisticsWarehousing.Resources.DependencyInjection;
using AppInt.LogisticsWarehousing.Resources.Mappings.Incoming.Movu;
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
            .AddSingleton<IOpenApiConfigurationOptions, OpenApiConfigurationOptions>()
            .AddSingleton<IExecutionContextAccessor, ExecutionContextAccessor>()
            .AddSingleton<IMovuOutboundOrderUpsertService, MovuOutboundOrderUpsertService>()
            .AddSingleton<IMovuOutboundOrderCancellationService, MovuOutboundOrderCancellationService>()
            .AddSingleton<IMovuOutboundHandlingUnitStorageProfileService, MovuOutboundHandlingUnitStorageProfileService>()
            .AddSingleton<IMovuOutboundHandlingUnitsQueryService, MovuOutboundHandlingUnitsQueryService>()
            .AddGenericMapperPlatform(context.Configuration)
            .AddFlowExecutionHandlers(typeof(MovuIdOrderLinesFlowExecutionHandler).Assembly)
            .AddMappingExecutionHandlers(typeof(JsonWebhookNotificationToWmTocoMappingHandler).Assembly);
    })
    .ConfigureOpenApi()
    .Build();

host.Run();
