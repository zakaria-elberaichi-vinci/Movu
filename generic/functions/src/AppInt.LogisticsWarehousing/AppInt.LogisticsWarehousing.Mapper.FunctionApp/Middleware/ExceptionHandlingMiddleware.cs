using System.Net;
using AppInt.LogisticsWarehousing.Mapper.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Mapper.FunctionApp.Middleware;

public sealed class ExceptionHandlingMiddleware : IFunctionsWorkerMiddleware
{
    private readonly IExecutionContextAccessor _executionContextAccessor;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IResponseFactory _responseFactory;

    public ExceptionHandlingMiddleware(
        IResponseFactory responseFactory,
        IExecutionContextAccessor executionContextAccessor,
        IHostEnvironment hostEnvironment,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _responseFactory = responseFactory;
        _executionContextAccessor = executionContextAccessor;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            var request = await context.GetHttpRequestDataAsync();
            if (request is null)
            {
                throw;
            }

            var correlationId = string.IsNullOrWhiteSpace(_executionContextAccessor.CorrelationId)
                ? context.InvocationId
                : _executionContextAccessor.CorrelationId;

            var traceId = string.IsNullOrWhiteSpace(_executionContextAccessor.TraceId)
                ? context.InvocationId
                : _executionContextAccessor.TraceId;

            _logger.LogError(exception, "Unhandled exception while executing {FunctionName}", context.FunctionDefinition.Name);

            var responsePayload = _responseFactory.CreateError(
                exception,
                correlationId,
                traceId,
                _hostEnvironment.IsDevelopment());

            var statusCode = exception is MappingPlatformException mappingPlatformException
                ? mappingPlatformException.StatusCode
                : HttpStatusCode.InternalServerError;

            var response = request.CreateJsonResponse(statusCode);
            await response.WriteJsonAsync(responsePayload);

            context.GetInvocationResult().Value = response;
        }
    }
}
