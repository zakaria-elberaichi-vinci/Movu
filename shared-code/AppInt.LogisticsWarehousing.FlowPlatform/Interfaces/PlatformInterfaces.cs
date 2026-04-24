using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Interfaces;

public interface IFormatReader
{
    string Format { get; }

    Task<object> ReadAsync(string payload, Type declaredType, CancellationToken cancellationToken);
}

public interface IFormatWriter
{
    string Format { get; }

    string FileExtension { get; }

    string ContentType { get; }

    string Write(object? value, Type declaredType);
}

public interface IBlobStorageGateway
{
    Task<string> ReadTextAsync(BlobStorageReference reference, CancellationToken cancellationToken);

    Task<BlobStorageReference> WriteTextAsync(
        BlobStorageReference target,
        string fileExtension,
        string content,
        string contentType,
        CancellationToken cancellationToken);
}
