namespace AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;

public interface IMappingApiResponse
{
    string Status { get; }
}

public sealed class MappingSuccessResponse : IMappingApiResponse
{
    public string Status { get; init; } = ResponseStatuses.Succeeded;

    public required MappingDescriptor Mapping { get; init; }

    public required FormatDescriptor Formats { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }

    public double DurationMs { get; init; }

    public required string CorrelationId { get; init; }

    public required string TraceId { get; init; }

    public required string Version { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    public required BlobStorageReference Output { get; init; }
}

public sealed class MappingErrorResponse : IMappingApiResponse
{
    public string Status { get; init; } = ResponseStatuses.Failed;

    public required ErrorDescriptor Error { get; init; }

    public required string CorrelationId { get; init; }

    public required string TraceId { get; init; }

    public DateTimeOffset TimestampUtc { get; init; }
}

public sealed record MappingDescriptor(
    string Key,
    string Name,
    string Version);

public sealed record FormatDescriptor(
    string Source,
    string Target);

public sealed record ErrorDescriptor(
    string Code,
    string Message,
    IReadOnlyList<ErrorDetail> Details);

public sealed record ErrorDetail(
    string Target,
    string Message,
    string? Value = null);

public static class ResponseStatuses
{
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
}
