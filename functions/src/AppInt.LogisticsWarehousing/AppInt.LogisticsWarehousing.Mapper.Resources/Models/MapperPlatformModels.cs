using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed record MappingDefinition(
    string MappingKey,
    string DisplayName,
    string SourceFormat,
    string TargetFormat,
    Type SourceType,
    Type TargetType,
    string Version) : IMappingDefinition;

public sealed record MappingRegistration(
    IMappingDefinition Definition,
    IMappingHandler Handler);

public sealed record RequestExecutionMetadata(
    string CorrelationId,
    string TraceId);

public sealed class MappingExecutionContext
{
    private readonly List<string> _warnings = [];

    public MappingExecutionContext(
        string correlationId,
        string traceId,
        IReadOnlyDictionary<string, string> options,
        IReadOnlyDictionary<string, string> metadata)
    {
        CorrelationId = correlationId;
        TraceId = traceId;
        Options = options;
        Metadata = metadata;
    }

    public string CorrelationId { get; }

    public string TraceId { get; }

    public IReadOnlyDictionary<string, string> Options { get; }

    public IReadOnlyDictionary<string, string> Metadata { get; }

    public IReadOnlyList<string> Warnings => _warnings;

    public void AddWarning(string warning)
    {
        if (string.IsNullOrWhiteSpace(warning))
        {
            return;
        }

        _warnings.Add(warning.Trim());
    }
}

public sealed record MappingExecutionOutcome(
    IMappingDefinition Definition,
    DateTimeOffset ExecutedAtUtc,
    double DurationMs,
    IReadOnlyList<string> Warnings,
    object? Result);

public static class FormatNames
{
    public const string Json = "json";
    public const string Xml = "xml";
}

public static class MapperPlatformMetadata
{
    public const string ContractVersion = "1.0.0";
}

