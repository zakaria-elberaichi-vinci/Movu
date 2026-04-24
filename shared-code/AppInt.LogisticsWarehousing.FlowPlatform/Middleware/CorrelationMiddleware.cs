using System.Diagnostics;
using AppInt.LogisticsWarehousing.FlowPlatform.Infrastructure;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Middleware;

public sealed class CorrelationMiddleware : IFunctionsWorkerMiddleware
{
    private const string CorrelationHeaderName = "x-correlation-id";

    private readonly IExecutionContextAccessor _executionContextAccessor;
    private readonly ILogger<CorrelationMiddleware> _logger;

    public CorrelationMiddleware(
        IExecutionContextAccessor executionContextAccessor,
        ILogger<CorrelationMiddleware> logger)
    {
        _executionContextAccessor = executionContextAccessor;
        _logger = logger;
    }

    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        var request = await context.GetHttpRequestDataAsync();
        var correlationId = GetCorrelationId(request);
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = context.InvocationId;
        }

        var traceId = Activity.Current?.TraceId.ToString();
        if (string.IsNullOrWhiteSpace(traceId))
        {
            traceId = context.TraceContext.TraceParent;
        }

        if (string.IsNullOrWhiteSpace(traceId))
        {
            traceId = context.InvocationId;
        }

        _executionContextAccessor.CorrelationId = correlationId;
        _executionContextAccessor.TraceId = traceId;

        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["TraceId"] = traceId,
            ["InvocationId"] = context.InvocationId
        }))
        {
            await next(context);

            if (context.GetInvocationResult().Value is HttpResponseData response)
            {
                response.Headers.Add(CorrelationHeaderName, correlationId);
            }
        }
    }

    private static string? GetCorrelationId(HttpRequestData? request)
    {
        if (request is null)
        {
            return null;
        }

        return request.Headers.TryGetValues(CorrelationHeaderName, out var values)
            ? values.FirstOrDefault()
            : null;
    }
}
