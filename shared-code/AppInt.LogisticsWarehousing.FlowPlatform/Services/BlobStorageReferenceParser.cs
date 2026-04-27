using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Services;

public static class BlobStorageReferenceParser
{
    public static bool UsesFullFilePath(BlobStorageReference reference)
    {
        return !string.IsNullOrWhiteSpace(reference.FullFilePath);
    }

    public static bool UsesStructuredFields(BlobStorageReference reference)
    {
        return !string.IsNullOrWhiteSpace(reference.Container) ||
            !string.IsNullOrWhiteSpace(reference.FolderPath) ||
            !string.IsNullOrWhiteSpace(reference.FileName);
    }

    public static bool TryParseFullFilePath(string? fullFilePath, out ParsedBlobStoragePath parsedPath)
    {
        parsedPath = new ParsedBlobStoragePath(string.Empty, null, string.Empty);

        if (string.IsNullOrWhiteSpace(fullFilePath))
        {
            return false;
        }

        var normalizedPath = fullFilePath.Trim().Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalizedPath) || normalizedPath.EndsWith('/'))
        {
            return false;
        }

        var segments = normalizedPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (segments.Length < 2)
        {
            return false;
        }

        var container = segments[0];
        var fileName = segments[^1];
        if (string.IsNullOrWhiteSpace(container) || string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        parsedPath = new ParsedBlobStoragePath(
            container,
            segments.Length > 2 ? string.Join('/', segments[1..^1]) : null,
            fileName);

        return true;
    }

    public static string? GetNormalizedFullFilePath(BlobStorageReference reference)
    {
        if (TryParseFullFilePath(reference.FullFilePath, out var parsedPath))
        {
            return BuildFullFilePath(parsedPath.Container, parsedPath.FolderPath, parsedPath.FileName);
        }

        if (string.IsNullOrWhiteSpace(reference.Container) || string.IsNullOrWhiteSpace(reference.FileName))
        {
            return null;
        }

        return BuildFullFilePath(
            reference.Container.Trim(),
            BlobStoragePathBuilder.NormalizeFolderPath(reference.FolderPath),
            reference.FileName.Trim());
    }

    private static string BuildFullFilePath(string container, string? folderPath, string fileName)
    {
        return string.IsNullOrWhiteSpace(folderPath)
            ? $"{container}/{fileName}"
            : $"{container}/{folderPath}/{fileName}";
    }
}

public sealed record ParsedBlobStoragePath(
    string Container,
    string? FolderPath,
    string FileName);
