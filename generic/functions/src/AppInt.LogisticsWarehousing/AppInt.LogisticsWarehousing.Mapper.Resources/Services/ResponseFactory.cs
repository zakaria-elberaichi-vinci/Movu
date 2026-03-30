using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public sealed class ResponseFactory : IResponseFactory
{
    public MappingSuccessResponse CreateSuccess(
        MappingExecutionOutcome outcome,
        RequestExecutionMetadata executionMetadata)
    {
        return new MappingSuccessResponse
        {
            Mapping = new MappingDescriptor(
                outcome.Definition.MappingKey,
                outcome.Definition.DisplayName,
                outcome.Definition.Version),
            Formats = new FormatDescriptor(
                outcome.Definition.SourceFormat,
                outcome.TargetFormat),
            ExecutedAtUtc = outcome.ExecutedAtUtc,
            DurationMs = outcome.DurationMs,
            CorrelationId = executionMetadata.CorrelationId,
            TraceId = executionMetadata.TraceId,
            Version = MapperPlatformMetadata.ContractVersion,
            Warnings = outcome.Warnings,
            Output = CreateResponseOutput(outcome.Output)
        };
    }

    public MappingErrorResponse CreateError(
        Exception exception,
        string correlationId,
        string traceId,
        bool includeExceptionDetails)
    {
        var details = new List<ErrorDetail>();
        var code = "unhandled_error";
        var message = "An unexpected error occurred while processing the mapping request.";

        if (exception is MappingPlatformException mappingException)
        {
            code = mappingException.ErrorCode;
            message = mappingException.Message;
            details.AddRange(mappingException.Details);
        }

        if (includeExceptionDetails)
        {
            details.Add(new ErrorDetail("exception", exception.GetType().Name));

            if (!string.IsNullOrWhiteSpace(exception.StackTrace))
            {
                details.Add(new ErrorDetail("stackTrace", exception.StackTrace));
            }
        }

        return new MappingErrorResponse
        {
            Error = new ErrorDescriptor(code, message, details),
            CorrelationId = correlationId,
            TraceId = traceId,
            TimestampUtc = DateTimeOffset.UtcNow
        };
    }

    private static BlobStorageReference CreateResponseOutput(BlobStorageReference output)
    {
        return new BlobStorageReference
        {
            AccountName = output.AccountName,
            FullFilePath = BlobStorageReferenceParser.GetNormalizedFullFilePath(output),
            Container = output.Container,
            FolderPath = BlobStoragePathBuilder.NormalizeFolderPath(output.FolderPath),
            FileName = output.FileName
        };
    }
}
