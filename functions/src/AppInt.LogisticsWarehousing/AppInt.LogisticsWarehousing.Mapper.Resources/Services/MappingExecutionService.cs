using System.Diagnostics;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public sealed class MappingExecutionService : IMappingExecutionService
{
    private readonly string? _defaultAccountName;
    private readonly IBlobStorageGateway _blobStorageGateway;
    private readonly ILogger<MappingExecutionService> _logger;
    private readonly IMappingRegistry _mappingRegistry;
    private readonly IReadOnlyDictionary<string, IFormatReader> _formatReaders;
    private readonly IReadOnlyDictionary<string, IFormatWriter> _formatWriters;
    private readonly IValidator<MappingExecutionRequest> _requestValidator;

    public MappingExecutionService(
        IEnumerable<IFormatReader> formatReaders,
        IEnumerable<IFormatWriter> formatWriters,
        IBlobStorageGateway blobStorageGateway,
        IMappingRegistry mappingRegistry,
        IOptions<MapperStorageOptions> storageOptions,
        IValidator<MappingExecutionRequest> requestValidator,
        ILogger<MappingExecutionService> logger)
    {
        _defaultAccountName = storageOptions.Value.DefaultAccountName;
        _blobStorageGateway = blobStorageGateway;
        _logger = logger;
        _mappingRegistry = mappingRegistry;
        _requestValidator = requestValidator;
        _formatReaders = formatReaders.ToDictionary(reader => reader.Format, StringComparer.OrdinalIgnoreCase);
        _formatWriters = formatWriters.ToDictionary(writer => writer.Format, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<MappingExecutionOutcome> ExecuteAsync(
        MappingExecutionRequest request,
        RequestExecutionMetadata executionMetadata,
        CancellationToken cancellationToken)
    {
        var validationResult = await _requestValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new RequestValidationException(
                "The mapping request is invalid.",
                validationResult.Errors
                    .Select(error => new ErrorDetail(error.PropertyName, error.ErrorMessage, error.AttemptedValue?.ToString()))
                    .ToList());
        }

        var normalizedRequest = NormalizeRequest(request);
        var registration = _mappingRegistry.Get(normalizedRequest.MappingKey!);

        if (!string.Equals(normalizedRequest.SourceFormat, registration.Definition.SourceFormat, StringComparison.OrdinalIgnoreCase))
        {
            throw new RequestValidationException(
                "The requested formats do not match the selected mapping definition.",
                [
                    new ErrorDetail("sourceFormat", $"Expected source format '{registration.Definition.SourceFormat}'.", normalizedRequest.SourceFormat)
                ]);
        }

        if (!_formatReaders.TryGetValue(normalizedRequest.SourceFormat!, out var formatReader))
        {
            throw new UnsupportedFormatException(normalizedRequest.SourceFormat!, "source");
        }

        if (!_formatWriters.TryGetValue(normalizedRequest.TargetFormat!, out var formatWriter))
        {
            throw new UnsupportedFormatException(normalizedRequest.TargetFormat!, "target");
        }

        if (!registration.Definition.SupportedTargetFormats.Contains(normalizedRequest.TargetFormat!, StringComparer.OrdinalIgnoreCase))
        {
            throw new RequestValidationException(
                "The requested target format is not supported for the selected mapping definition.",
                [
                    new ErrorDetail(
                        "targetFormat",
                        $"Supported target formats are '{string.Join(", ", registration.Definition.SupportedTargetFormats)}'.",
                        normalizedRequest.TargetFormat)
                ]);
        }

        var stopwatch = Stopwatch.StartNew();
        var startedAt = DateTimeOffset.UtcNow;
        var executionContext = new MappingExecutionContext(
            executionMetadata.CorrelationId,
            executionMetadata.TraceId,
            normalizedRequest.Options ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            normalizedRequest.Metadata ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        _logger.LogInformation(
            "Executing mapping {MappingKey} from {SourceFormat} to {TargetFormat}",
            normalizedRequest.MappingKey,
            normalizedRequest.SourceFormat,
            normalizedRequest.TargetFormat);

        var inputPayload = await _blobStorageGateway.ReadTextAsync(normalizedRequest.Input!, cancellationToken);
        var parsedPayload = await formatReader.ReadAsync(inputPayload, registration.Definition.SourceType, cancellationToken);
        object? mappedPayload;

        try
        {
            mappedPayload = await registration.Handler.HandleAsync(parsedPayload, executionContext, cancellationToken);
        }
        catch (MappingPlatformException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new MappingExecutionException(
                registration.Definition.MappingKey,
                $"The mapping '{registration.Definition.MappingKey}' failed unexpectedly.",
                exception);
        }

        stopwatch.Stop();

        var serializedPayload = formatWriter.Write(mappedPayload, registration.Handler.TargetType);
        var outputReference = await _blobStorageGateway.WriteTextAsync(
            normalizedRequest.Output!,
            formatWriter.FileExtension,
            serializedPayload,
            formatWriter.ContentType,
            cancellationToken);

        return new MappingExecutionOutcome(
            registration.Definition,
            normalizedRequest.TargetFormat!,
            startedAt,
            stopwatch.Elapsed.TotalMilliseconds,
            executionContext.Warnings,
            outputReference);
    }

    private MappingExecutionRequest NormalizeRequest(MappingExecutionRequest request)
    {
        return new MappingExecutionRequest
        {
            MappingKey = request.MappingKey,
            SourceFormat = request.SourceFormat,
            TargetFormat = request.TargetFormat,
            Input = NormalizeReference(request.Input!, "input"),
            Output = NormalizeReference(request.Output!, "output"),
            Options = request.Options,
            Metadata = request.Metadata
        };
    }

    private BlobStorageReference NormalizeReference(BlobStorageReference reference, string fieldPathPrefix)
    {
        if (BlobStorageReferenceParser.UsesFullFilePath(reference))
        {
            if (!BlobStorageReferenceParser.TryParseFullFilePath(reference.FullFilePath, out var parsedPath))
            {
                throw new RequestValidationException(
                    "The mapping request is invalid.",
                    [
                        new ErrorDetail(
                            $"{fieldPathPrefix}.fullFilePath",
                            $"The {fieldPathPrefix}.fullFilePath field must include both a container and file name.",
                            reference.FullFilePath)
                    ]);
            }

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

    private string ResolveAccountName(string? accountName, string fieldPathPrefix)
    {
        var resolvedAccountName = string.IsNullOrWhiteSpace(accountName)
            ? _defaultAccountName
            : accountName.Trim();

        if (string.IsNullOrWhiteSpace(resolvedAccountName))
        {
            throw new RequestValidationException(
                "The mapping request is invalid.",
                [
                    new ErrorDetail(
                        $"{fieldPathPrefix}.accountName",
                        $"The {fieldPathPrefix}.accountName field is required when no default storage account is configured.")
                ]);
        }

        return resolvedAccountName;
    }
}
