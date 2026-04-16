using AppInt.LogisticsWarehousing.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.FunctionApp.Middleware;
using AppInt.LogisticsWarehousing.FunctionApp.OpenApi;
using AppInt.LogisticsWarehousing.FlowExecutors.Google;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu;
using AppInt.LogisticsWarehousing.MappingExecutors.Incoming.Movu;
using AppInt.LogisticsWarehousing.Resources.DependencyInjection;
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
            .AddGenericMapperPlatform(context.Configuration)
            .AddFlowExecutionHandlers(typeof(PingGoogleFlowExecutionHandler).Assembly)
            .AddMappingExecutionHandlers(typeof(JsonWebhookNotificationToWmTocoMappingHandler).Assembly);
    })
    .ConfigureOpenApi()
    .Build();

host.Run();
