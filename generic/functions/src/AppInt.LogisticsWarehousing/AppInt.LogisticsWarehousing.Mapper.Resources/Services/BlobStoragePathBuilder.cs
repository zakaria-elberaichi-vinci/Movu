using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public static class BlobStoragePathBuilder
{
    public static string BuildInputBlobName(BlobStorageReference reference)
    {
        return BuildBlobName(reference.FolderPath, reference.FileName!, fieldPathPrefix: "input", fileExtension: null);
    }

    public static string BuildOutputBlobName(BlobStorageReference reference, string fileExtension)
    {
        return BuildBlobName(reference.FolderPath, reference.FileName!, fieldPathPrefix: "output", fileExtension: fileExtension);
    }

    private static string BuildBlobName(string? folderPath, string fileName, string fieldPathPrefix, string? fileExtension)
    {
        if (fileName.Contains('/') || fileName.Contains('\\'))
        {
            throw new RequestValidationException(
                "The mapping request is invalid.",
                [new ErrorDetail($"{fieldPathPrefix}.fileName", $"The {fieldPathPrefix}.fileName field cannot contain path separators.", fileName)]);
        }

        var trimmedFileName = fileName.Trim();
        var normalizedFileName = string.IsNullOrWhiteSpace(fileExtension)
            ? trimmedFileName
            : Path.GetFileNameWithoutExtension(trimmedFileName);

        if (string.IsNullOrWhiteSpace(normalizedFileName))
        {
            throw new RequestValidationException(
                "The mapping request is invalid.",
                [new ErrorDetail($"{fieldPathPrefix}.fileName", $"The {fieldPathPrefix}.fileName field must contain a file name.", fileName)]);
        }

        var normalizedFolderPath = NormalizeFolderPath(folderPath);
        var finalFileName = string.IsNullOrWhiteSpace(fileExtension)
            ? normalizedFileName
            : $"{normalizedFileName}{fileExtension}";

        return string.IsNullOrWhiteSpace(normalizedFolderPath)
            ? finalFileName
            : $"{normalizedFolderPath}/{finalFileName}";
    }

    public static string? NormalizeFolderPath(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return null;
        }

        var segments = folderPath
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return segments.Length == 0
            ? null
            : string.Join('/', segments);
    }
}
