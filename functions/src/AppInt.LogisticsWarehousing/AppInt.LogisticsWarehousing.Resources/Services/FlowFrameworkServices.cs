using System.Diagnostics;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Services;

public sealed class FlowRequestContractParser : IFlowRequestContractParser
{
    public Task<FlowExecutionRequest> ParseAsync(string requestBody, CancellationToken cancellationToken)
    {
        try
        {
            var request = JsonSerializer.Deserialize<FlowExecutionRequest>(requestBody, MapperJsonSerializer.Options);
            if (request is null)
            {
                throw new JsonException("Flow execution request payload was empty.");
            }

            return Task.FromResult(request);
        }
        catch (JsonException exception)
        {
            throw new FlowRequestParsingException("The flow request could not be parsed.", exception);
        }
    }
}

public sealed class FlowRegistry : IFlowRegistry
{
    private readonly IReadOnlyDictionary<string, FlowExecutionRegistration> _registrations;

    public FlowRegistry(IEnumerable<IFlowExecutionHandler> handlers)
    {
        _registrations = handlers.ToDictionary(
            handler => handler.FlowKey,
            handler =>
            {
                var definition = new FlowExecutionDefinition(
                    handler.FlowKey,
                    handler.DisplayName,
                    handler.ResultType,
                    handler.Version);

                return new FlowExecutionRegistration(definition, handler);
            },
            StringComparer.OrdinalIgnoreCase);
    }

    public FlowExecutionRegistration Get(string flowKey)
    {
        if (_registrations.TryGetValue(flowKey, out var registration))
        {
            return registration;
        }

        throw new FlowNotFoundException(flowKey);
    }

    public IReadOnlyCollection<IFlowExecutionDefinition> GetAll()
    {
        return _registrations.Values.Select(registration => registration.Definition).ToList();
    }
}

public sealed class FlowExecutionService : IFlowExecutionService
{
    private readonly IFlowRegistry _flowRegistry;
    private readonly ILogger<FlowExecutionService> _logger;
    private readonly IValidator<FlowExecutionRequest> _requestValidator;

    public FlowExecutionService(
        IFlowRegistry flowRegistry,
        IValidator<FlowExecutionRequest> requestValidator,
        ILogger<FlowExecutionService> logger)
    {
        _flowRegistry = flowRegistry;
        _requestValidator = requestValidator;
        _logger = logger;
    }

    public async Task<FlowExecutionOutcome> ExecuteAsync(
        FlowExecutionRequest request,
        RequestExecutionMetadata executionMetadata,
        CancellationToken cancellationToken)
    {
        var validationResult = await _requestValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                validationResult.Errors
                    .Select(error => new ErrorDetail(error.PropertyName, error.ErrorMessage, error.AttemptedValue?.ToString()))
                    .ToList());
        }

        var normalizedRequest = NormalizeRequest(request);
        var registration = _flowRegistry.Get(normalizedRequest.FlowKey!);

        var context = new FlowExecutionContext(
            executionMetadata.CorrelationId,
            executionMetadata.TraceId,
            normalizedRequest.Input,
            normalizedRequest.Options ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            normalizedRequest.Metadata ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        var stopwatch = Stopwatch.StartNew();
        var startedAt = DateTimeOffset.UtcNow;

        _logger.LogInformation("Executing flow {FlowKey}", normalizedRequest.FlowKey);
        context.AddTrace($"Executing flow '{registration.Definition.FlowKey}'.");

        try
        {
            var result = await registration.Handler.HandleAsync(context, cancellationToken);

            stopwatch.Stop();
            context.SetExecutionWindow(startedAt, stopwatch.Elapsed.TotalMilliseconds);
            context.AddTrace($"Flow '{registration.Definition.FlowKey}' completed.");

            return new FlowExecutionOutcome(
                registration.Definition,
                startedAt,
                stopwatch.Elapsed.TotalMilliseconds,
                context.Traces,
                result);
        }
        catch (FlowExecutionPlatformException)
        {
            stopwatch.Stop();
            context.SetExecutionWindow(startedAt, stopwatch.Elapsed.TotalMilliseconds);
            throw;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            context.SetExecutionWindow(startedAt, stopwatch.Elapsed.TotalMilliseconds);
            context.AddTrace(
                $"Flow '{registration.Definition.FlowKey}' failed unexpectedly.",
                "Error",
                new Dictionary<string, string>
                {
                    ["exception"] = exception.GetType().Name
                });

            throw new FlowExecutionException(
                registration.Definition.FlowKey,
                $"The flow '{registration.Definition.FlowKey}' failed unexpectedly.",
                context.Traces,
                exception);
        }
    }

    private static FlowExecutionRequest NormalizeRequest(FlowExecutionRequest request)
    {
        return new FlowExecutionRequest
        {
            FlowKey = request.FlowKey?.Trim(),
            Input = request.Input,
            Options = request.Options,
            Metadata = request.Metadata
        };
    }
}

public sealed class FlowResponseFactory : IFlowResponseFactory
{
    public FlowSuccessResponse CreateSuccess(
        FlowExecutionOutcome outcome,
        RequestExecutionMetadata executionMetadata)
    {
        return new FlowSuccessResponse
        {
            Flow = new FlowDescriptor(
                outcome.Definition.FlowKey,
                outcome.Definition.DisplayName,
                outcome.Definition.Version),
            ExecutedAtUtc = outcome.ExecutedAtUtc,
            DurationMs = outcome.DurationMs,
            CorrelationId = executionMetadata.CorrelationId,
            TraceId = executionMetadata.TraceId,
            Version = MapperPlatformMetadata.ContractVersion,
            Traces = outcome.Traces,
            Result = outcome.Result
        };
    }

    public FlowErrorResponse CreateError(
        Exception exception,
        RequestExecutionMetadata executionMetadata,
        bool includeExceptionDetails)
    {
        var details = new List<ErrorDetail>();
        var code = "unhandled_error";
        var message = "An unexpected error occurred while processing the flow request.";
        IReadOnlyList<FlowTrace> traces = [];

        if (exception is FlowExecutionPlatformException flowException)
        {
            code = flowException.ErrorCode;
            message = flowException.Message;
            details.AddRange(flowException.Details);
            traces = flowException.Traces;
        }

        if (includeExceptionDetails)
        {
            details.Add(new ErrorDetail("exception", exception.GetType().Name));

            if (!string.IsNullOrWhiteSpace(exception.StackTrace))
            {
                details.Add(new ErrorDetail("stackTrace", exception.StackTrace));
            }
        }

        return new FlowErrorResponse
        {
            Error = new ErrorDescriptor(code, message, details),
            CorrelationId = executionMetadata.CorrelationId,
            TraceId = executionMetadata.TraceId,
            TimestampUtc = DateTimeOffset.UtcNow,
            Traces = traces
        };
    }
}
