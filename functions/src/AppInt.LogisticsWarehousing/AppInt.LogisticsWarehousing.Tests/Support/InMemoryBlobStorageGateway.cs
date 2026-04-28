using AppInt.Common.FlowPlatform.Contracts;
using AppInt.Common.FlowPlatform.Exceptions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Services;

namespace AppInt.LogisticsWarehousing.Tests.Support;

public sealed class InMemoryBlobStorageGateway : IBlobStorageGateway
{
    private readonly Dictionary<string, string> _blobs = new(StringComparer.OrdinalIgnoreCase);

    public void SeedText(string accountName, string container, string? folderPath, string fileName, string content)
    {
        var blobName = BuildBlobName(folderPath, fileName);
        _blobs[BuildKey(accountName, container, blobName)] = content;
    }

    public string GetText(BlobStorageReference reference)
    {
        var normalizedReference = reference;
        if (BlobStorageReferenceParser.UsesFullFilePath(reference) &&
            BlobStorageReferenceParser.TryParseFullFilePath(reference.FullFilePath, out var parsedPath))
        {
            normalizedReference = new BlobStorageReference
            {
                AccountName = reference.AccountName,
                Container = parsedPath.Container,
                FolderPath = parsedPath.FolderPath,
                FileName = parsedPath.FileName
            };
        }

        var blobName = BlobStoragePathBuilder.BuildInputBlobName(normalizedReference);
        if (_blobs.TryGetValue(BuildKey(normalizedReference.AccountName!, normalizedReference.Container!, blobName), out var content))
        {
            return content;
        }

        throw new InputBlobNotFoundException(normalizedReference.AccountName!, normalizedReference.Container!, blobName);
    }

    public Task<string> ReadTextAsync(BlobStorageReference reference, CancellationToken cancellationToken)
    {
        return Task.FromResult(GetText(reference));
    }

    public Task<BlobStorageReference> WriteTextAsync(
        BlobStorageReference target,
        string fileExtension,
        string content,
        string contentType,
        CancellationToken cancellationToken)
    {
        var blobName = BlobStoragePathBuilder.BuildOutputBlobName(target, fileExtension);
        _blobs[BuildKey(target.AccountName!, target.Container!, blobName)] = content;

        return Task.FromResult(new BlobStorageReference
        {
            AccountName = target.AccountName,
            FullFilePath = BlobStorageReferenceParser.GetNormalizedFullFilePath(new BlobStorageReference
            {
                Container = target.Container,
                FolderPath = target.FolderPath,
                FileName = Path.GetFileName(blobName)
            }),
            Container = target.Container,
            FolderPath = BlobStoragePathBuilder.NormalizeFolderPath(target.FolderPath),
            FileName = Path.GetFileName(blobName)
        });
    }

    public Uri GetBlobUri(BlobStorageReference reference)
    {
        var folderPath = BlobStoragePathBuilder.NormalizeFolderPath(reference.FolderPath);
        var fileName = reference.FileName?.Trim() ?? "blob";
        var blobName = string.IsNullOrWhiteSpace(folderPath)
            ? fileName
            : $"{folderPath}/{fileName}";
        return new Uri($"https://{reference.AccountName}.blob.core.windows.net/{reference.Container}/{blobName}");
    }

    private static string BuildBlobName(string? folderPath, string fileName)
    {
        return string.IsNullOrWhiteSpace(folderPath)
            ? fileName
            : $"{BlobStoragePathBuilder.NormalizeFolderPath(folderPath)}/{fileName}";
    }

    private static string BuildKey(string accountName, string container, string blobName)
    {
        return $"{accountName}/{container}/{blobName}";
    }
}
