using System.Net;
using System.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;

public abstract class FlowExecutionPlatformException : Exception
{
    protected FlowExecutionPlatformException(
        string errorCode,
        HttpStatusCode statusCode,
        string message,
        IReadOnlyList<ErrorDetail> details,
        IReadOnlyList<FlowTrace>? traces = null,
        IReadOnlyDictionary<string, string>? trackedProperties = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
        Details = details;
        Traces = traces ?? [];
        TrackedProperties = CloneTrackedProperties(trackedProperties);
    }

    public string ErrorCode { get; }

    public HttpStatusCode StatusCode { get; }

    public IReadOnlyList<ErrorDetail> Details { get; }

    public IReadOnlyList<FlowTrace> Traces { get; }

    public IReadOnlyDictionary<string, string> TrackedProperties { get; private set; }

    public void SetTrackedProperties(IReadOnlyDictionary<string, string>? trackedProperties)
    {
        TrackedProperties = CloneTrackedProperties(trackedProperties);
    }

    private static IReadOnlyDictionary<string, string> CloneTrackedProperties(IReadOnlyDictionary<string, string>? trackedProperties)
    {
        if (trackedProperties is null || trackedProperties.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        return trackedProperties.ToDictionary(
            pair => pair.Key,
            pair => pair.Value ?? string.Empty,
            StringComparer.OrdinalIgnoreCase);
    }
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
    public FlowExecutionException(
        string flowKey,
        string message,
        IReadOnlyList<FlowTrace> traces,
        Exception? innerException = null)
        : this(flowKey, message, traces, trackedProperties: null, innerException)
    {
    }

    public FlowExecutionException(
        string flowKey,
        string message,
        IReadOnlyList<FlowTrace> traces,
        IReadOnlyDictionary<string, string>? trackedProperties,
        Exception? innerException = null)
        : base(
            "flow_execution_failed",
            HttpStatusCode.InternalServerError,
            message,
            [new ErrorDetail("flowKey", "The flow execution failed.", flowKey)],
            traces,
            trackedProperties,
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
        IReadOnlyDictionary<string, string>? trackedProperties = null,
        Exception? innerException = null)
        : base(
            errorCode,
            statusCode,
            message,
            details,
            traces,
            trackedProperties,
            innerException)
    {
    }
}
