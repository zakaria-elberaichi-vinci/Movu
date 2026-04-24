using System.Net;
using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Exceptions;

public abstract class PlatformException : Exception
{
    protected PlatformException(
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

public sealed class RequestValidationException : PlatformException
{
    public RequestValidationException(string message, IReadOnlyList<ErrorDetail> details)
        : base(HttpStatusCode.BadRequest, "invalid_request", message, details)
    {
    }
}

public sealed class PayloadParsingException : PlatformException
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

public sealed class InputBlobNotFoundException : PlatformException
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

public sealed class StorageReadException : PlatformException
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

public sealed class StorageWriteException : PlatformException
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
