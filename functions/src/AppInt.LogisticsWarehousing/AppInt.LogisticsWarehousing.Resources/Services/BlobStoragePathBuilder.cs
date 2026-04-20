using System.Text.RegularExpressions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Resources.Models;

namespace AppInt.LogisticsWarehousing.Resources.Services;

public static class BlobStoragePathBuilder
{
    private static readonly Regex ClaimCheckPatternTokenRegex = new(@"\{(?<name>[A-Za-z][A-Za-z0-9]*)(?::(?<format>[^}]+))?\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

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

    public static BlobStorageReference BuildClaimCheckReference(
        string accountName,
        string containerName,
        string mappingKey,
        DateTimeOffset executedAtUtc,
        string sourceFileName,
        string folderPathPattern,
        string fileNamePattern,
        string fileExtension)
    {
        var normalizedAccountName = accountName.Trim();
        var normalizedContainerName = containerName.Trim();
        if (string.IsNullOrWhiteSpace(normalizedAccountName) || string.IsNullOrWhiteSpace(normalizedContainerName))
        {
            throw new InvalidOperationException("Claim check storage account and container must be configured.");
        }

        var normalizedSourceFileName = Path.GetFileName(sourceFileName.Trim());
        var sourceFileNameWithoutExtension = Path.GetFileNameWithoutExtension(normalizedSourceFileName);
        if (string.IsNullOrWhiteSpace(sourceFileNameWithoutExtension))
        {
            sourceFileNameWithoutExtension = "mapped";
        }

        var guid = Guid.NewGuid();
        var folderPath = ExpandClaimCheckPattern(
            folderPathPattern,
            mappingKey,
            executedAtUtc,
            normalizedSourceFileName,
            sourceFileNameWithoutExtension,
            guid);
        var fileName = ExpandClaimCheckPattern(
            fileNamePattern,
            mappingKey,
            executedAtUtc,
            normalizedSourceFileName,
            sourceFileNameWithoutExtension,
            guid);

        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new InvalidOperationException("Claim check file name pattern must produce a file name.");
        }

        var normalizedFileExtension = fileExtension.Trim();
        var finalFileName = string.IsNullOrWhiteSpace(normalizedFileExtension)
            ? fileName.Trim()
            : $"{Path.GetFileNameWithoutExtension(fileName.Trim())}{normalizedFileExtension}";

        return new BlobStorageReference
        {
            AccountName = normalizedAccountName,
            Container = normalizedContainerName,
            FolderPath = NormalizeFolderPath(folderPath),
            FileName = finalFileName
        };
    }

    private static string ExpandClaimCheckPattern(
        string? pattern,
        string mappingKey,
        DateTimeOffset executedAtUtc,
        string sourceFileName,
        string sourceFileNameWithoutExtension,
        Guid guid)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return string.Empty;
        }

        return ClaimCheckPatternTokenRegex.Replace(pattern.Trim(), match =>
        {
            var name = match.Groups["name"].Value;
            var format = match.Groups["format"].Success ? match.Groups["format"].Value : null;

            return name.ToLowerInvariant() switch
            {
                "mappingkey" or "flowkey" => mappingKey,
                "utcnow" => string.IsNullOrWhiteSpace(format)
                    ? executedAtUtc.UtcDateTime.ToString("o")
                    : executedAtUtc.UtcDateTime.ToString(format),
                "guid" => string.IsNullOrWhiteSpace(format)
                    ? guid.ToString("N")
                    : guid.ToString(format),
                "sourcefilename" => sourceFileName,
                "sourcefilenamewithoutextension" => sourceFileNameWithoutExtension,
                _ => match.Value
            };
        });
    }
}
