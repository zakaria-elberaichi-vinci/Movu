using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Contracts;

public enum FlowResponseFormat
{
    Default,
    Base64
}

public sealed class FlowExecutionRequest
{
    public string? FlowKey { get; init; }

    public System.Text.Json.JsonElement? Input { get; init; }

    public FlowResponseFormat? ResponseFormat { get; init; }

    public Dictionary<string, string>? Options { get; init; }

    public Dictionary<string, string>? Metadata { get; init; }
}

public sealed record FlowTrace(
    DateTimeOffset TimestampUtc,
    string Level,
    string Message,
    IReadOnlyDictionary<string, string>? Data = null);

public interface IFlowApiResponse
{
    string Status { get; }
}

public sealed class FlowSuccessResponse : IFlowApiResponse
{
    public string Status { get; init; } = ResponseStatuses.Succeeded;

    public required FlowDescriptor Flow { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }

    public double DurationMs { get; init; }

    public required string CorrelationId { get; init; }

    public required string TraceId { get; init; }

    public required string Version { get; init; }

    public IReadOnlyList<FlowTrace> Traces { get; init; } = [];

    public IReadOnlyDictionary<string, string> TrackedProperties { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public object? Result { get; init; }

    public Models.ServiceBusProperties? ServiceBusProperties { get; init; }
}

public sealed class FlowErrorResponse : IFlowApiResponse
{
    public string Status { get; init; } = ResponseStatuses.Failed;

    public required ErrorDescriptor Error { get; init; }

    public required string CorrelationId { get; init; }

    public required string TraceId { get; init; }

    public DateTimeOffset TimestampUtc { get; init; }

    public IReadOnlyList<FlowTrace> Traces { get; init; } = [];

    public IReadOnlyDictionary<string, string> TrackedProperties { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public object? Result { get; init; }
}

public sealed record FlowErrorResult(
    bool Success,
    string ErrorCode,
    string ErrorMessage,
    IReadOnlyList<ErrorDetail> Details);

public sealed record FlowDescriptor(
    string Key,
    string Name,
    string Version);
