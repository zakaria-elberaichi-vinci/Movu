namespace AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

public sealed class BlobStorageReference
{
    public string? AccountName { get; init; }

    public string? FullFilePath { get; init; }

    public string? Container { get; init; }

    public string? FolderPath { get; init; }

    public string? FileName { get; init; }
}
