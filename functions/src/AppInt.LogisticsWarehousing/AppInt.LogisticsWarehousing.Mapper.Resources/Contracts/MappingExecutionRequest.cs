namespace AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;

public sealed class MappingExecutionRequest
{
    public string? MappingKey { get; init; }

    public string? SourceFormat { get; init; }

    public string? TargetFormat { get; init; }

    public BlobStorageReference? Input { get; init; }

    public BlobStorageReference? Output { get; init; }

    public Dictionary<string, string>? Options { get; init; }

    public Dictionary<string, string>? Metadata { get; init; }
}

public sealed class BlobStorageReference
{
    public string? AccountName { get; init; }

    public string? FullFilePath { get; init; }

    public string? Container { get; init; }

    public string? FolderPath { get; init; }

    public string? FileName { get; init; }
}
