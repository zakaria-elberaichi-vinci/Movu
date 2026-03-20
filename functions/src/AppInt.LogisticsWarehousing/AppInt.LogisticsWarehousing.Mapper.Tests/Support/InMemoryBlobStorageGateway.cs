using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Services;

namespace AppInt.LogisticsWarehousing.Mapper.Tests.Support;

internal sealed class InMemoryBlobStorageGateway : IBlobStorageGateway
{
    private readonly Dictionary<string, string> _blobs = new(StringComparer.OrdinalIgnoreCase);

    public void SeedText(string accountName, string container, string blobName, string content)
    {
        _blobs[BuildKey(accountName, container, blobName)] = content;
    }

    public string GetText(BlobStorageReference reference)
    {
        if (_blobs.TryGetValue(BuildKey(reference.AccountName!, reference.Container!, reference.BlobName!), out var content))
        {
            return content;
        }

        throw new InputBlobNotFoundException(reference.AccountName!, reference.Container!, reference.BlobName!);
    }

    public Task<string> ReadTextAsync(BlobStorageReference reference, CancellationToken cancellationToken)
    {
        return Task.FromResult(GetText(reference));
    }

    public Task<BlobStorageReference> WriteTextAsync(
        BlobStorageOutputTarget target,
        string fileExtension,
        string content,
        string contentType,
        CancellationToken cancellationToken)
    {
        var blobName = BlobStoragePathBuilder.BuildOutputBlobName(target.FolderPath, target.TargetFileName!, fileExtension);
        _blobs[BuildKey(target.AccountName!, target.Container!, blobName)] = content;

        return Task.FromResult(new BlobStorageReference
        {
            AccountName = target.AccountName,
            Container = target.Container,
            BlobName = blobName
        });
    }

    private static string BuildKey(string accountName, string container, string blobName)
    {
        return $"{accountName}/{container}/{blobName}";
    }
}
