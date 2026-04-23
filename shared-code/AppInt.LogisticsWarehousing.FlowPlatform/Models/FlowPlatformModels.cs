using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Models;

public sealed record FlowExecutionDefinition(
    string FlowKey,
    string DisplayName,
    Type ResultType,
    string Version) : IFlowExecutionDefinition;

public sealed record FlowExecutionRegistration(
    IFlowExecutionDefinition Definition,
    IFlowExecutionHandler Handler);

public sealed class FlowExecutionContext
{
    private readonly List<FlowTrace> _traces = [];
    private readonly Dictionary<string, string> _trackedProperties = new(StringComparer.OrdinalIgnoreCase);
    private ServiceBusProperties? _serviceBusProperties;

    public FlowExecutionContext(
        string correlationId,
        string traceId,
        JsonElement? input,
        IReadOnlyDictionary<string, string> options,
        IReadOnlyDictionary<string, string> metadata)
    {
        CorrelationId = correlationId;
        TraceId = traceId;
        Input = input;
        Options = options;
        Metadata = metadata;
    }

    public string CorrelationId { get; }

    public string TraceId { get; }

    public JsonElement? Input { get; }

    public IReadOnlyDictionary<string, string> Options { get; }

    public IReadOnlyDictionary<string, string> Metadata { get; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public double? DurationMs { get; private set; }

    public IReadOnlyList<FlowTrace> Traces => _traces;

    public IReadOnlyDictionary<string, string> TrackedProperties => _trackedProperties;

    public ServiceBusProperties? ServiceBusProperties => _serviceBusProperties;

    public void SetServiceBusReturnProperties(ServiceBusProperties serviceBusProperties)
    {
        _serviceBusProperties = serviceBusProperties;
    }

    public void SetExecutionWindow(DateTimeOffset startedAtUtc, double durationMs)
    {
        StartedAtUtc = startedAtUtc;
        DurationMs = durationMs;
    }

    public void AddTrace(
        string message,
        string level = "Information",
        IReadOnlyDictionary<string, string>? data = null)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _traces.Add(new FlowTrace(DateTimeOffset.UtcNow, level.Trim(), message.Trim(), data));
    }

    public void SetTrackedProperties(IReadOnlyDictionary<string, string> trackedProperties)
    {
        _trackedProperties.Clear();

        foreach (var (key, value) in trackedProperties)
        {
            SetTrackedProperty(key, value);
        }
    }

    public void SetTrackedProperty(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        _trackedProperties[key.Trim()] = value ?? string.Empty;
    }
}

public sealed record FlowExecutionOutcome(
    IFlowExecutionDefinition Definition,
    DateTimeOffset ExecutedAtUtc,
    double DurationMs,
    IReadOnlyList<FlowTrace> Traces,
    IReadOnlyDictionary<string, string> TrackedProperties,
    object? Result,
    ServiceBusProperties? ServiceBusProperties = null);

public sealed record ServiceBusProperties(
    string Domain,
    string Action,
    string Service,
    string Version,
    string TopicName,
    string MessageType);
