namespace AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;

public sealed class MappingExecutionRequest
{
    public string? MappingKey { get; init; }

    public string? SourceFormat { get; init; }

    public string? TargetFormat { get; init; }

    public BlobStorageReference? Input { get; init; }

    public BlobStorageOutputTarget? Output { get; init; }

    public Dictionary<string, string>? Options { get; init; }

    public Dictionary<string, string>? Metadata { get; init; }
}

public sealed class BlobStorageReference
{
    public string? AccountName { get; init; }

    public string? Container { get; init; }

    public string? BlobName { get; init; }
}

public sealed class BlobStorageOutputTarget
{
    public string? AccountName { get; init; }

    public string? Container { get; init; }

    public string? FolderPath { get; init; }

    public string? TargetFileName { get; init; }
}
