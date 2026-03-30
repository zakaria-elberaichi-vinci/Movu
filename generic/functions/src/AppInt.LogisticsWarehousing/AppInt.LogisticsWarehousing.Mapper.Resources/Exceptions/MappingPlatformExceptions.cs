using System.Net;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;

public abstract class MappingPlatformException : Exception
{
    protected MappingPlatformException(
        HttpStatusCode statusCode,
        string errorCode,
        string message,
        IReadOnlyList<ErrorDetail>? details = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Details = details ?? [];
    }

    public HttpStatusCode StatusCode { get; }

    public string ErrorCode { get; }

    public IReadOnlyList<ErrorDetail> Details { get; }
}

public sealed class RequestValidationException : MappingPlatformException
{
    public RequestValidationException(string message, IReadOnlyList<ErrorDetail> details)
        : base(HttpStatusCode.BadRequest, "invalid_request", message, details)
    {
    }
}

public sealed class UnsupportedFormatException : MappingPlatformException
{
    public UnsupportedFormatException(string format, string role)
        : base(
            HttpStatusCode.BadRequest,
            "unsupported_format",
            $"The {role} format '{format}' is not supported.",
            [new ErrorDetail(role, $"Unsupported {role} format.", format)])
    {
    }
}

public sealed class PayloadParsingException : MappingPlatformException
{
    public PayloadParsingException(string format, string message)
        : base(
            HttpStatusCode.BadRequest,
            "payload_parse_failed",
            message,
            [new ErrorDetail("payload", $"Failed to parse payload as {format}.")])
    {
    }

    public PayloadParsingException(string format, string message, Exception innerException)
        : base(
            HttpStatusCode.BadRequest,
            "payload_parse_failed",
            message,
            [new ErrorDetail("payload", $"Failed to parse payload as {format}.")],
            innerException)
    {
    }
}

public sealed class InputBlobNotFoundException : MappingPlatformException
{
    public InputBlobNotFoundException(string accountName, string container, string blobPath)
        : base(
            HttpStatusCode.NotFound,
            "input_blob_not_found",
            $"The input blob '{blobPath}' was not found in container '{container}' on storage account '{accountName}'.",
            [
                new ErrorDetail("input.accountName", "Storage account containing the input blob.", accountName),
                new ErrorDetail("input.container", "Container containing the input blob.", container),
                new ErrorDetail("input.path", "Input blob path.", blobPath)
            ])
    {
    }
}

public sealed class StorageReadException : MappingPlatformException
{
    public StorageReadException(string accountName, string container, string blobPath, Exception innerException)
        : base(
            HttpStatusCode.InternalServerError,
            "storage_read_failed",
            $"Failed to read input blob '{blobPath}' from container '{container}' on storage account '{accountName}'.",
            [
                new ErrorDetail("input.accountName", "Storage account containing the input blob.", accountName),
                new ErrorDetail("input.container", "Container containing the input blob.", container),
                new ErrorDetail("input.path", "Input blob path.", blobPath)
            ],
            innerException)
    {
    }
}

public sealed class StorageWriteException : MappingPlatformException
{
    public StorageWriteException(string accountName, string container, string blobName, Exception innerException)
        : base(
            HttpStatusCode.InternalServerError,
            "storage_write_failed",
            $"Failed to write output blob '{blobName}' to container '{container}' on storage account '{accountName}'.",
            [
                new ErrorDetail("output.accountName", "Storage account receiving the output blob.", accountName),
                new ErrorDetail("output.container", "Container receiving the output blob.", container),
                new ErrorDetail("output.blobName", "Output blob name.", blobName)
            ],
            innerException)
    {
    }
}

public sealed class MappingNotFoundException : MappingPlatformException
{
    public MappingNotFoundException(string mappingKey)
        : base(
            HttpStatusCode.NotFound,
            "mapping_not_found",
            $"No mapping is registered for key '{mappingKey}'.",
            [new ErrorDetail("mappingKey", "Unknown mapping key.", mappingKey)])
    {
    }
}

public sealed class MappingExecutionException : MappingPlatformException
{
    public MappingExecutionException(string mappingKey, string message, Exception? innerException = null)
        : base(
            HttpStatusCode.InternalServerError,
            "mapping_execution_failed",
            message,
            [new ErrorDetail("mappingKey", "The mapping execution failed.", mappingKey)],
            innerException)
    {
    }
}
