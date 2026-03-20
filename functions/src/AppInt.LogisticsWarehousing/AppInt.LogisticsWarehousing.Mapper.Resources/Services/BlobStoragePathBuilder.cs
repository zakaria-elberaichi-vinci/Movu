using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public static class BlobStoragePathBuilder
{
    public static string BuildOutputBlobName(string? folderPath, string targetFileName, string fileExtension)
    {
        if (targetFileName.Contains('/') || targetFileName.Contains('\\'))
        {
            throw new RequestValidationException(
                "The mapping request is invalid.",
                [new ErrorDetail("output.targetFileName", "The output.targetFileName field cannot contain path separators.", targetFileName)]);
        }

        var normalizedFileName = Path.GetFileNameWithoutExtension(targetFileName.Trim());
        if (string.IsNullOrWhiteSpace(normalizedFileName))
        {
            throw new RequestValidationException(
                "The mapping request is invalid.",
                [new ErrorDetail("output.targetFileName", "The output.targetFileName field must contain a file name.", targetFileName)]);
        }

        var normalizedFolderPath = NormalizeFolderPath(folderPath);
        return string.IsNullOrWhiteSpace(normalizedFolderPath)
            ? $"{normalizedFileName}{fileExtension}"
            : $"{normalizedFolderPath}/{normalizedFileName}{fileExtension}";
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
