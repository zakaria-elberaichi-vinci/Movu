namespace AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;

public sealed class MappingExecutionRequest
{
    public string? MappingKey { get; init; }

    public string? SourceFormat { get; init; }

    public string? TargetFormat { get; init; }

    public string? Payload { get; init; }

    public Dictionary<string, string>? Options { get; init; }

    public Dictionary<string, string>? Metadata { get; init; }
}

