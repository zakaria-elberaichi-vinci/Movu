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

