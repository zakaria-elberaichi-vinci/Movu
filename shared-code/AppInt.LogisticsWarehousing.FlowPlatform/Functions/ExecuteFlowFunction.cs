using System.Net;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.FlowPlatform.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Attributes;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Enums;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Functions;

public sealed class ExecuteFlowFunction
{
    private readonly IExecutionContextAccessor _executionContextAccessor;
    private readonly IFlowRequestContractParser _flowRequestContractParser;
    private readonly IFlowExecutionService _flowExecutionService;
    private readonly IFlowResponseFactory _flowResponseFactory;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<ExecuteFlowFunction> _logger;

    public ExecuteFlowFunction(
        IFlowRequestContractParser flowRequestContractParser,
        IFlowExecutionService flowExecutionService,
        IFlowResponseFactory flowResponseFactory,
        IExecutionContextAccessor executionContextAccessor,
        IHostEnvironment hostEnvironment,
        ILogger<ExecuteFlowFunction> logger)
    {
        _flowRequestContractParser = flowRequestContractParser;
        _flowExecutionService = flowExecutionService;
        _flowResponseFactory = flowResponseFactory;
        _executionContextAccessor = executionContextAccessor;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    [Function(nameof(ExecuteFlowFunction))]
    [OpenApiOperation(
        operationId: "ExecuteFlow",
        tags: ["Flows"],
        Summary = "Execute a registered flow",
        Description = "Executes a flow by key and returns the flow result together with all collected traces.")]
    [OpenApiSecurity(
        "function_key",
        SecuritySchemeType.ApiKey,
        Name = "code",
        In = OpenApiSecurityLocationType.Query,
        Description = "Azure Functions key for authenticated environments.")]
    [OpenApiRequestBody(
        contentType: "application/json",
        bodyType: typeof(FlowExecutionRequest),
        Required = true,
        Description = "Flow request contract containing flowKey, optional input payload, and optional options and metadata dictionaries. When input is provided as a blob reference (accountName/fullFilePath/container/folderPath/fileName), the blob payload is fetched before execution. Existing XML-based flows require a blob reference input. Set responseFormat to 'base64' to receive the generated XML content as a base64-encoded payload in the response instead of a claim check blob reference.")]

    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.OK,
        contentType: "application/json",
        bodyType: typeof(FlowSuccessResponse),
        Summary = "Flow executed successfully",
        Description = "Standardized success envelope including the flow result and all collected traces.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.BadRequest,
        contentType: "application/json",
        bodyType: typeof(FlowErrorResponse),
        Summary = "Invalid request or parse failure",
        Description = "Standardized error envelope for malformed requests or validation failures.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.NotFound,
        contentType: "application/json",
        bodyType: typeof(FlowErrorResponse),
        Summary = "Flow not found",
        Description = "Standardized error envelope when the flow key does not exist.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.InternalServerError,
        contentType: "application/json",
        bodyType: typeof(FlowErrorResponse),
        Summary = "Unhandled execution error",
        Description = "Standardized error envelope for unexpected execution failures.")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "flows/execute")] HttpRequestData request,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body);
        var requestBody = await reader.ReadToEndAsync();
        var executionMetadata = new RequestExecutionMetadata(
            _executionContextAccessor.CorrelationId,
            _executionContextAccessor.TraceId);

        try
        {
            var flowRequest = await _flowRequestContractParser.ParseAsync(requestBody, cancellationToken);
            var outcome = await _flowExecutionService.ExecuteAsync(flowRequest, executionMetadata, cancellationToken);
            var envelope = _flowResponseFactory.CreateSuccess(outcome, executionMetadata);

            _logger.LogInformation(
                "Flow {FlowKey} completed in {DurationMs} ms",
                outcome.Definition.FlowKey,
                outcome.DurationMs);

            var response = request.CreateJsonResponse(HttpStatusCode.OK);
            await response.WriteJsonAsync(envelope);
            return response;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Flow execution failed");

            var responsePayload = _flowResponseFactory.CreateError(
                exception,
                executionMetadata,
                _hostEnvironment.IsDevelopment());

            var statusCode = exception is FlowExecutionPlatformException flowException
                ? flowException.StatusCode
                : HttpStatusCode.InternalServerError;

            var response = request.CreateJsonResponse(statusCode);
            await response.WriteJsonAsync(responsePayload);
            return response;
        }
    }
}
