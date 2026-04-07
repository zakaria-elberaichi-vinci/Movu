using System.Net;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.Resources.Contracts;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;

public abstract class FlowExecutionPlatformException : Exception
{
    protected FlowExecutionPlatformException(
        string errorCode,
        HttpStatusCode statusCode,
        string message,
        IReadOnlyList<ErrorDetail> details,
        IReadOnlyList<FlowTrace>? traces = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
        Details = details;
        Traces = traces ?? [];
    }

    public string ErrorCode { get; }

    public HttpStatusCode StatusCode { get; }

    public IReadOnlyList<ErrorDetail> Details { get; }

    public IReadOnlyList<FlowTrace> Traces { get; }
}

public sealed class FlowRequestParsingException : FlowExecutionPlatformException
{
    public FlowRequestParsingException(string message, Exception? innerException = null)
        : base(
            "flow_request_parse_failed",
            HttpStatusCode.BadRequest,
            message,
            [new ErrorDetail("requestBody", "The flow request payload could not be parsed.")],
            innerException: innerException)
    {
    }
}

public sealed class FlowRequestValidationException : FlowExecutionPlatformException
{
    public FlowRequestValidationException(string message, IReadOnlyList<ErrorDetail> details)
        : base(
            "flow_request_invalid",
            HttpStatusCode.BadRequest,
            message,
            details)
    {
    }
}

public sealed class FlowNotFoundException : FlowExecutionPlatformException
{
    public FlowNotFoundException(string flowKey)
        : base(
            "flow_not_found",
            HttpStatusCode.NotFound,
            $"No flow is registered for key '{flowKey}'.",
            [new ErrorDetail("flowKey", "Unknown flow key.", flowKey)])
    {
    }
}

public sealed class FlowExecutionException : FlowExecutionPlatformException
{
    public FlowExecutionException(string flowKey, string message, IReadOnlyList<FlowTrace> traces, Exception? innerException = null)
        : base(
            "flow_execution_failed",
            HttpStatusCode.InternalServerError,
            message,
            [new ErrorDetail("flowKey", "The flow execution failed.", flowKey)],
            traces,
            innerException)
    {
    }
}

public sealed class FlowDependencyException : FlowExecutionPlatformException
{
    public FlowDependencyException(
        HttpStatusCode statusCode,
        string errorCode,
        string message,
        IReadOnlyList<ErrorDetail> details,
        IReadOnlyList<FlowTrace>? traces = null,
        Exception? innerException = null)
        : base(
            errorCode,
            statusCode,
            message,
            details,
            traces,
            innerException)
    {
    }
}
