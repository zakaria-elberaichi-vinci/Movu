using System.Net;
using AppInt.LogisticsWarehousing.Mapper.FunctionApp.Infrastructure;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Attributes;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Enums;
using Microsoft.OpenApi.Models;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Mapper.FunctionApp.Functions;

public sealed class ExecuteMappingFunction
{
    private readonly IExecutionContextAccessor _executionContextAccessor;
    private readonly ILogger<ExecuteMappingFunction> _logger;
    private readonly IMappingExecutionService _mappingExecutionService;
    private readonly IRequestContractParser _requestContractParser;
    private readonly IResponseFactory _responseFactory;

    public ExecuteMappingFunction(
        IRequestContractParser requestContractParser,
        IMappingExecutionService mappingExecutionService,
        IResponseFactory responseFactory,
        IExecutionContextAccessor executionContextAccessor,
        ILogger<ExecuteMappingFunction> logger)
    {
        _requestContractParser = requestContractParser;
        _mappingExecutionService = mappingExecutionService;
        _responseFactory = responseFactory;
        _executionContextAccessor = executionContextAccessor;
        _logger = logger;
    }

    [Function(nameof(ExecuteMappingFunction))]
    [OpenApiOperation(
        operationId: "ExecuteMapping",
        tags: ["Mappings"],
        Summary = "Execute a registered mapping",
        Description = "Executes a mapping by key and transforms the payload from the requested source format to the requested target format.")]
    [OpenApiSecurity(
        "function_key",
        SecuritySchemeType.ApiKey,
        Name = "code",
        In = OpenApiSecurityLocationType.Query,
        Description = "Azure Functions key for authenticated environments.")]
    [OpenApiRequestBody(
        contentType: "application/json",
        bodyType: typeof(MappingExecutionRequest),
        Required = true,
        Description = "Mapping request contract containing mappingKey, sourceFormat, targetFormat, and input/output blob references. Each blob reference may use either fullFilePath or the structured container/folderPath/fileName fields. accountName is optional when a default storage account is configured for the environment.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.OK,
        contentType: "application/json",
        bodyType: typeof(MappingSuccessResponse),
        Summary = "Mapping executed successfully",
        Description = "Standardized success envelope including metadata and the output blob reference for the transformed result.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.BadRequest,
        contentType: "application/json",
        bodyType: typeof(MappingErrorResponse),
        Summary = "Invalid request or parse failure",
        Description = "Standardized error envelope for malformed requests, unsupported formats, or payload parsing failures.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.NotFound,
        contentType: "application/json",
        bodyType: typeof(MappingErrorResponse),
        Summary = "Mapping not found",
        Description = "Standardized error envelope when the mapping key does not exist.")]
    [OpenApiResponseWithBody(
        statusCode: HttpStatusCode.InternalServerError,
        contentType: "application/json",
        bodyType: typeof(MappingErrorResponse),
        Summary = "Unhandled execution error",
        Description = "Standardized error envelope for unexpected execution failures.")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "mappings/execute")] HttpRequestData request,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body);
        var requestBody = await reader.ReadToEndAsync();
        var requestContract = await _requestContractParser.ParseAsync(requestBody, cancellationToken);

        var executionMetadata = new RequestExecutionMetadata(
            _executionContextAccessor.CorrelationId,
            _executionContextAccessor.TraceId);

        var outcome = await _mappingExecutionService.ExecuteAsync(requestContract, executionMetadata, cancellationToken);
        var envelope = _responseFactory.CreateSuccess(outcome, executionMetadata);

        _logger.LogInformation(
            "Mapping {MappingKey} completed in {DurationMs} ms",
            outcome.Definition.MappingKey,
            outcome.DurationMs);

        var response = request.CreateJsonResponse(HttpStatusCode.OK);
        await response.WriteJsonAsync(envelope);
        return response;
    }
}
