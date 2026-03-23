using System.Collections.Concurrent;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public sealed class BlobStorageGateway : IBlobStorageGateway
{
    private readonly ConcurrentDictionary<string, BlobServiceClient> _clients = new(StringComparer.OrdinalIgnoreCase);
    private readonly DefaultAzureCredential _credential;

    public BlobStorageGateway(IOptions<MapperStorageOptions> options)
    {
        var managedIdentityClientId = options.Value.ManagedIdentityClientId;
        _credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
        {
            ManagedIdentityClientId = string.IsNullOrWhiteSpace(managedIdentityClientId)
                ? null
                : managedIdentityClientId
        });
    }

    public async Task<string> ReadTextAsync(BlobStorageReference reference, CancellationToken cancellationToken)
    {
        var blobName = BlobStoragePathBuilder.BuildInputBlobName(reference);
        var blobClient = GetBlobClient(reference.AccountName!, reference.Container!, blobName);

        try
        {
            var response = await blobClient.DownloadContentAsync(cancellationToken);
            return response.Value.Content.ToString();
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            throw new InputBlobNotFoundException(reference.AccountName!, reference.Container!, blobName);
        }
        catch (RequestFailedException exception)
        {
            throw new StorageReadException(reference.AccountName!, reference.Container!, blobName, exception);
        }
    }

    public async Task<BlobStorageReference> WriteTextAsync(
        BlobStorageReference target,
        string fileExtension,
        string content,
        string contentType,
        CancellationToken cancellationToken)
    {
        var blobName = BlobStoragePathBuilder.BuildOutputBlobName(target, fileExtension);
        var blobClient = GetBlobClient(target.AccountName!, target.Container!, blobName);

        try
        {
            await blobClient.UploadAsync(
                BinaryData.FromString(content),
                new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders
                    {
                        ContentType = contentType
                    }
                },
                cancellationToken);

            return new BlobStorageReference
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
            };
        }
        catch (RequestFailedException exception)
        {
            throw new StorageWriteException(target.AccountName!, target.Container!, blobName, exception);
        }
    }

    private BlobClient GetBlobClient(string accountName, string containerName, string blobName)
    {
        var serviceClient = _clients.GetOrAdd(accountName, static (name, credential) =>
            new BlobServiceClient(new Uri($"https://{name}.blob.core.windows.net"), credential), _credential);

        return serviceClient.GetBlobContainerClient(containerName).GetBlobClient(blobName);
    }

}
