using System.Reflection;
using AppInt.LogisticsWarehousing.FlowPlatform.Infrastructure;
using AppInt.LogisticsWarehousing.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.FunctionApp.Middleware;
using AppInt.LogisticsWarehousing.FunctionApp.OpenApi;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.OpenApi.Extensions;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AppInt.LogisticsWarehousing.FlowPlatform.DependencyInjection;

public static class HostBuilderExtensions
{
    public static IHostBuilder AddLogisticsWarehousingFlowPlatform(
        this IHostBuilder hostBuilder,
        params Assembly[] flowExecutorAssemblies)
    {
        return hostBuilder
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
                    .AddGenericFlowPlatform(context.Configuration)
                    .AddFlowExecutionHandlers(flowExecutorAssemblies);
            })
            .ConfigureOpenApi();
    }
}
