using System.Diagnostics;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public sealed class MappingExecutionService : IMappingExecutionService
{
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
        IValidator<MappingExecutionRequest> requestValidator,
        ILogger<MappingExecutionService> logger)
    {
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

        var registration = _mappingRegistry.Get(request.MappingKey!);

        if (!string.Equals(request.SourceFormat, registration.Definition.SourceFormat, StringComparison.OrdinalIgnoreCase))
        {
            throw new RequestValidationException(
                "The requested formats do not match the selected mapping definition.",
                [
                    new ErrorDetail("sourceFormat", $"Expected source format '{registration.Definition.SourceFormat}'.", request.SourceFormat)
                ]);
        }

        if (!_formatReaders.TryGetValue(request.SourceFormat!, out var formatReader))
        {
            throw new UnsupportedFormatException(request.SourceFormat!, "source");
        }

        if (!_formatWriters.TryGetValue(request.TargetFormat!, out var formatWriter))
        {
            throw new UnsupportedFormatException(request.TargetFormat!, "target");
        }

        if (!registration.Definition.SupportedTargetFormats.Contains(request.TargetFormat!, StringComparer.OrdinalIgnoreCase))
        {
            throw new RequestValidationException(
                "The requested target format is not supported for the selected mapping definition.",
                [
                    new ErrorDetail(
                        "targetFormat",
                        $"Supported target formats are '{string.Join(", ", registration.Definition.SupportedTargetFormats)}'.",
                        request.TargetFormat)
                ]);
        }

        var stopwatch = Stopwatch.StartNew();
        var startedAt = DateTimeOffset.UtcNow;
        var executionContext = new MappingExecutionContext(
            executionMetadata.CorrelationId,
            executionMetadata.TraceId,
            request.Options ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            request.Metadata ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        _logger.LogInformation(
            "Executing mapping {MappingKey} from {SourceFormat} to {TargetFormat}",
            request.MappingKey,
            request.SourceFormat,
            request.TargetFormat);

        var inputPayload = await _blobStorageGateway.ReadTextAsync(request.Input!, cancellationToken);
        var parsedPayload = await formatReader.ReadAsync(inputPayload, cancellationToken);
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
            request.Output!,
            formatWriter.FileExtension,
            serializedPayload,
            formatWriter.ContentType,
            cancellationToken);

        return new MappingExecutionOutcome(
            registration.Definition,
            request.TargetFormat!,
            startedAt,
            stopwatch.Elapsed.TotalMilliseconds,
            executionContext.Warnings,
            outputReference);
    }
}
