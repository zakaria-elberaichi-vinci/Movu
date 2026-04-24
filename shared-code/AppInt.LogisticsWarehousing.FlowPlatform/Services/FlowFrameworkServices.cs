using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using System.Xml.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using AppInt.LogisticsWarehousing.Resources.Services;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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
    private static readonly HashSet<string> BlobStorageReferencePropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "accountName",
        "fullFilePath",
        "container",
        "folderPath",
        "fileName"
    };

    private static readonly HashSet<string> Base64InputPropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "base64Content",
        "contentType"
    };

    private static readonly HashSet<string> SupportedBase64ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/json",
        "application/xml",
        "text/xml",
        "text/plain"
    };

    private readonly string? _defaultAccountName;
    private readonly IBlobStorageGateway _blobStorageGateway;
    private readonly IFlowRegistry _flowRegistry;
    private readonly ILogger<FlowExecutionService> _logger;
    private readonly IValidator<FlowExecutionRequest> _requestValidator;

    public FlowExecutionService(
        IFlowRegistry flowRegistry,
        IBlobStorageGateway blobStorageGateway,
        IOptions<MapperStorageOptions> storageOptions,
        IValidator<FlowExecutionRequest> requestValidator,
        ILogger<FlowExecutionService> logger)
    {
        _defaultAccountName = storageOptions.Value.DefaultAccountName;
        _blobStorageGateway = blobStorageGateway;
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

        var trimmedFlowKey = request.FlowKey?.Trim();
        var registration = _flowRegistry.Get(trimmedFlowKey!);
        var normalizedRequest = await NormalizeRequestAsync(request, registration.Handler, cancellationToken);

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
            var normalizedResult = NormalizeResult(result, request);

            stopwatch.Stop();
            context.SetExecutionWindow(startedAt, stopwatch.Elapsed.TotalMilliseconds);
            context.AddTrace($"Flow '{registration.Definition.FlowKey}' completed.");

            return new FlowExecutionOutcome(
                registration.Definition,
                startedAt,
                stopwatch.Elapsed.TotalMilliseconds,
                context.Traces,
                context.TrackedProperties,
                normalizedResult,
                context.ServiceBusProperties);
        }
        catch (FlowExecutionPlatformException flowException)
        {
            stopwatch.Stop();
            context.SetExecutionWindow(startedAt, stopwatch.Elapsed.TotalMilliseconds);
            flowException.SetTrackedProperties(context.TrackedProperties);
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
                string.IsNullOrWhiteSpace(exception.Message)
                    ? $"The flow '{registration.Definition.FlowKey}' failed unexpectedly."
                    : exception.Message,
                context.Traces,
                context.TrackedProperties,
                exception);
        }
    }

    private async Task<FlowExecutionRequest> NormalizeRequestAsync(
        FlowExecutionRequest request,
        IFlowExecutionHandler handler,
        CancellationToken cancellationToken)
    {
        return new FlowExecutionRequest
        {
            FlowKey = request.FlowKey?.Trim(),
            Input = await NormalizeInputAsync(request.Input, handler, cancellationToken),
            Options = request.Options,
            Metadata = request.Metadata
        };
    }

    private async Task<JsonElement?> NormalizeInputAsync(
        JsonElement? input,
        IFlowExecutionHandler handler,
        CancellationToken cancellationToken)
    {
        if (input is null)
        {
            return input;
        }

        if (TryGetBlobStorageReference(input.Value, out var reference))
        {
            var normalizedReference = NormalizeReference(reference, "input");

            try
            {
                var payload = await _blobStorageGateway.ReadTextAsync(normalizedReference, cancellationToken);
                return ConvertBlobPayloadToFlowInput(payload, handler);
            }
            catch (PlatformException exception)
            {
                throw TranslatePlatformException(exception);
            }
        }

        if (TryGetBase64Input(input.Value, out var base64Input))
        {
            return ConvertBase64InputToFlowInput(base64Input, handler);
        }

        if (IsXmlInputType(GetHandlerInputType(handler)))
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        "input",
                        "The input field must provide a blob storage reference using input.fullFilePath or input.container and input.fileName.")
                ]);
        }

        return input;
    }

    private static JsonElement ConvertBlobPayloadToFlowInput(string payload, IFlowExecutionHandler handler)
    {
        if (IsXmlInputType(GetHandlerInputType(handler)))
        {
            return JsonSerializer.SerializeToElement(payload, MapperJsonSerializer.Options);
        }

        try
        {
            return JsonSerializer.Deserialize<JsonElement>(payload, MapperJsonSerializer.Options);
        }
        catch (JsonException)
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        "input",
                        $"The blob content for flow '{handler.FlowKey}' must contain valid JSON.")
                ]);
        }
    }

    private BlobStorageReference NormalizeReference(BlobStorageReference reference, string fieldPathPrefix)
    {
        var validationErrors = ValidateReference(reference, fieldPathPrefix);
        if (validationErrors.Count > 0)
        {
            throw new FlowRequestValidationException("The flow request is invalid.", validationErrors);
        }

        if (BlobStorageReferenceParser.UsesFullFilePath(reference))
        {
            BlobStorageReferenceParser.TryParseFullFilePath(reference.FullFilePath, out var parsedPath);

            return new BlobStorageReference
            {
                AccountName = ResolveAccountName(reference.AccountName, fieldPathPrefix),
                Container = parsedPath.Container,
                FolderPath = BlobStoragePathBuilder.NormalizeFolderPath(parsedPath.FolderPath),
                FileName = parsedPath.FileName
            };
        }

        return new BlobStorageReference
        {
            AccountName = ResolveAccountName(reference.AccountName, fieldPathPrefix),
            Container = reference.Container!.Trim(),
            FolderPath = BlobStoragePathBuilder.NormalizeFolderPath(reference.FolderPath),
            FileName = reference.FileName!.Trim()
        };
    }

    private List<ErrorDetail> ValidateReference(BlobStorageReference reference, string fieldPathPrefix)
    {
        var errors = new List<ErrorDetail>();
        var usesFullFilePath = BlobStorageReferenceParser.UsesFullFilePath(reference);
        var usesStructuredFields = BlobStorageReferenceParser.UsesStructuredFields(reference);

        if (usesFullFilePath && usesStructuredFields)
        {
            errors.Add(new ErrorDetail(
                $"{fieldPathPrefix}.fullFilePath",
                $"The {fieldPathPrefix}.fullFilePath field cannot be combined with {fieldPathPrefix}.container, {fieldPathPrefix}.folderPath, or {fieldPathPrefix}.fileName."));
            return errors;
        }

        if (!usesFullFilePath && !usesStructuredFields)
        {
            errors.Add(new ErrorDetail(
                fieldPathPrefix,
                $"The {fieldPathPrefix} field must provide either {fieldPathPrefix}.fullFilePath or {fieldPathPrefix}.container and {fieldPathPrefix}.fileName."));
            return errors;
        }

        if (string.IsNullOrWhiteSpace(reference.AccountName) && string.IsNullOrWhiteSpace(_defaultAccountName))
        {
            errors.Add(new ErrorDetail(
                $"{fieldPathPrefix}.accountName",
                $"The {fieldPathPrefix}.accountName field is required when no default storage account is configured."));
        }

        if (usesFullFilePath)
        {
            if (!BlobStorageReferenceParser.TryParseFullFilePath(reference.FullFilePath, out _))
            {
                errors.Add(new ErrorDetail(
                    $"{fieldPathPrefix}.fullFilePath",
                    $"The {fieldPathPrefix}.fullFilePath field must include both a container and file name.",
                    reference.FullFilePath));
            }

            return errors;
        }

        if (string.IsNullOrWhiteSpace(reference.Container))
        {
            errors.Add(new ErrorDetail($"{fieldPathPrefix}.container", $"The {fieldPathPrefix}.container field is required."));
        }

        if (string.IsNullOrWhiteSpace(reference.FileName))
        {
            errors.Add(new ErrorDetail($"{fieldPathPrefix}.fileName", $"The {fieldPathPrefix}.fileName field is required."));
            return errors;
        }

        if (ContainsPathSeparator(reference.FileName))
        {
            errors.Add(new ErrorDetail(
                $"{fieldPathPrefix}.fileName",
                $"The {fieldPathPrefix}.fileName field cannot contain path separators."));
        }

        if (string.IsNullOrWhiteSpace(reference.FileName.Trim()))
        {
            errors.Add(new ErrorDetail(
                $"{fieldPathPrefix}.fileName",
                $"The {fieldPathPrefix}.fileName field must contain a file name."));
        }

        return errors;
    }

    private string ResolveAccountName(string? accountName, string fieldPathPrefix)
    {
        var resolvedAccountName = string.IsNullOrWhiteSpace(accountName)
            ? _defaultAccountName
            : accountName.Trim();

        if (string.IsNullOrWhiteSpace(resolvedAccountName))
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        $"{fieldPathPrefix}.accountName",
                        $"The {fieldPathPrefix}.accountName field is required when no default storage account is configured.")
                ]);
        }

        return resolvedAccountName;
    }

    private static Type? GetHandlerInputType(IFlowExecutionHandler handler)
    {
        return handler.GetType()
            .GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IFlowExecutionHandler<,>))
            ?.GetGenericArguments()[0];
    }

    private static bool IsXmlInputType(Type? type)
    {
        if (type is null)
        {
            return false;
        }

        if (type == typeof(XDocument))
        {
            return true;
        }

        return type.GetCustomAttributes(typeof(XmlRootAttribute), inherit: false).Length > 0
            || type.GetCustomAttributes(typeof(XmlTypeAttribute), inherit: false).Length > 0;
    }

    private static bool TryGetBlobStorageReference(JsonElement input, out BlobStorageReference reference)
    {
        reference = null!;

        if (input.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var propertyNames = input.EnumerateObject().Select(property => property.Name).ToList();
        if (propertyNames.Count == 0 || propertyNames.Any(propertyName => !BlobStorageReferencePropertyNames.Contains(propertyName)))
        {
            return false;
        }

        var candidate = input.Deserialize<BlobStorageReference>(MapperJsonSerializer.Options);
        if (candidate is null)
        {
            return false;
        }

        reference = candidate;
        return true;
    }

    private static bool TryGetBase64Input(JsonElement input, out Base64Input base64Input)
    {
        base64Input = null!;

        if (input.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var propertyNames = input.EnumerateObject().Select(property => property.Name).ToList();
        if (propertyNames.Count == 0 || propertyNames.Any(propertyName => !Base64InputPropertyNames.Contains(propertyName)))
        {
            return false;
        }

        var candidate = input.Deserialize<Base64Input>(MapperJsonSerializer.Options);
        if (candidate is null)
        {
            return false;
        }

        base64Input = candidate;
        return true;
    }

    private static JsonElement ConvertBase64InputToFlowInput(Base64Input input, IFlowExecutionHandler handler)
    {
        if (string.IsNullOrWhiteSpace(input.Base64Content))
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        "input.base64Content",
                        "The input.base64Content field is required.")
                ]);
        }

        if (string.IsNullOrWhiteSpace(input.ContentType))
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        "input.contentType",
                        "The input.contentType field is required.")
                ]);
        }

        if (!SupportedBase64ContentTypes.Contains(input.ContentType))
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        "input.contentType",
                        $"The input.contentType field must be one of the supported values: {string.Join(", ", SupportedBase64ContentTypes)}.")
                ]);
        }

        byte[] decodedBytes;
        try
        {
            decodedBytes = Convert.FromBase64String(input.Base64Content!);
        }
        catch (FormatException)
        {
            throw new FlowRequestValidationException(
                "The flow request is invalid.",
                [
                    new ErrorDetail(
                        "input.base64Content",
                        "The input.base64Content field must contain valid base64 data.")
                ]);
        }

        var payload = System.Text.Encoding.UTF8.GetString(decodedBytes);

        if (input.ContentType.Equals("application/json", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                return JsonSerializer.Deserialize<JsonElement>(payload, MapperJsonSerializer.Options);
            }
            catch (JsonException)
            {
                throw new FlowRequestValidationException(
                    "The flow request is invalid.",
                    [
                        new ErrorDetail(
                            "input.base64Content",
                            "The base64-decoded content for input.base64Content must contain valid JSON when contentType is application/json.")
                    ]);
            }
        }

        return JsonSerializer.SerializeToElement(payload, MapperJsonSerializer.Options);
    }

    private static object? NormalizeResult(object? result, FlowExecutionRequest request)
    {
        if (result is null || request.ResponseFormat != FlowResponseFormat.Base64)
        {
            return result;
        }

        var node = JsonSerializer.SerializeToNode(result, MapperJsonSerializer.Options);
        if (node is not JsonObject obj)
        {
            return result;
        }

        if (obj["content"] is not JsonObject contentObj || contentObj["blob-filePath"] is null)
        {
            return result;
        }

        var idocXml = obj["idocXml"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(idocXml))
        {
            return result;
        }

        var base64Content = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(idocXml));
        obj["content"] = new JsonObject
        {
            ["base64Content"] = base64Content,
            ["contentType"] = "application/xml"
        };

        return node;
    }

    private static bool ContainsPathSeparator(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            (value.Contains('/') || value.Contains('\\'));
    }

    private static FlowExecutionPlatformException TranslatePlatformException(PlatformException exception)
    {
        return new FlowDependencyException(
            exception.StatusCode,
            exception.ErrorCode,
            exception.Message,
            exception.Details,
            innerException: exception);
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
            TrackedProperties = outcome.TrackedProperties,
            Result = outcome.Result,
            ServiceBusProperties = outcome.ServiceBusProperties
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
        IReadOnlyDictionary<string, string> trackedProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (exception is FlowExecutionPlatformException flowException)
        {
            code = flowException.ErrorCode;
            message = flowException.Message;
            details.AddRange(flowException.Details);
            traces = flowException.Traces;
            trackedProperties = flowException.TrackedProperties;
        }

        if (includeExceptionDetails)
        {
            details.Add(new ErrorDetail("exception", exception.GetType().Name));

            if (!string.IsNullOrWhiteSpace(exception.StackTrace))
            {
                details.Add(new ErrorDetail("stackTrace", exception.StackTrace));
            }
        }

        var result = new FlowErrorResult(
            Success: false,
            ErrorCode: code,
            ErrorMessage: message,
            Details: details);

        return new FlowErrorResponse
        {
            Error = new ErrorDescriptor(code, message, details),
            CorrelationId = executionMetadata.CorrelationId,
            TraceId = executionMetadata.TraceId,
            TimestampUtc = DateTimeOffset.UtcNow,
            Traces = traces,
            TrackedProperties = trackedProperties,
            Result = result
        };
    }
}
