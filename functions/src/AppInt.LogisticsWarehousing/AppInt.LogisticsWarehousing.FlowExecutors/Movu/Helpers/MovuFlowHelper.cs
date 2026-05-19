using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using AppInt.Common.FlowPlatform.Contracts;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.Common.FlowPlatform.Services;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Configuration;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;

public static class MovuFlowHelper
{
    private static readonly Regex NonAlphaNumericRegex = new("[^A-Za-z0-9]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public const string IntegrationTopicPrefix = "sbst-pubsub-app-integration-";
    public const string ClaimCheckContainerName = "movu-flow";
    public const string ClaimCheckFolderPathPattern = "{utcNow:yyyyMMdd}";
    public const string ClaimCheckFileNamePattern = "{flowKey}_{guid:N}_{sourceFileNameWithoutExtension}";
    public const string ClaimCheckFileExtension = ".xml";
    public const string SourceFileNameMetadataKey = "sourceFileName";

    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string NormalizeOrEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();

    public static XElement? GetIdocElement(XDocument inputDocument)
    {
        var root = inputDocument.Root;
        if (root is null) return null;
        if (root.Name.LocalName == "IDOC") return root;
        return root.Element("IDOC") ?? root;
    }

    public static string BuildIntegrationTopicName(IConfiguration configuration)
    {
        var environment = configuration["environment"]?.Trim();

        if (string.IsNullOrWhiteSpace(environment))
        {
            throw new InvalidOperationException("environment configuration is missing.");
        }

        return $"{IntegrationTopicPrefix}{environment}01";
    }

    public static string ResolveSourceFileName(FlowExecutionContext context)
    {
        foreach (var key in new[] { SourceFileNameMetadataKey, "originalFileName", "fileName" })
            if (context.Metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();

        return "mapped.xml";
    }

    public static string ResolveBusinessFlow(IConfiguration configuration, string defaultValue)
    {
        var businessFlow = configuration["businessFlow"]?.Trim();
        return string.IsNullOrWhiteSpace(businessFlow) ? defaultValue : businessFlow;
    }

    public static string GetFileFriendlyFlowKey(string flowKey)
    {
        if (string.IsNullOrWhiteSpace(flowKey))
        {
            return "flow";
        }

        var collapsed = NonAlphaNumericRegex.Replace(flowKey.Trim(), "_").Trim('_');
        return string.IsNullOrWhiteSpace(collapsed)
            ? "flow"
            : collapsed.ToLowerInvariant();
    }

    public static string EnsureLeadingSlash(string? fullFilePath) => string.IsNullOrWhiteSpace(fullFilePath) ? "/" : fullFilePath.StartsWith('/') ? fullFilePath : $"/{fullFilePath}";

    public static DateTimeOffset? ParseSapDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value == "00000000") return null;
        if (DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return new DateTimeOffset(parsed, TimeSpan.Zero);
        return null;
    }

    public static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        return null;
    }

    public static string FormatSapDateTime(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

    public static string SerializeXml<T>(T value)
    {
        var serializer = new XmlSerializer(typeof(T));
        using var stringWriter = new StringWriter(CultureInfo.InvariantCulture);
        using var xmlWriter = XmlWriter.Create(stringWriter, new XmlWriterSettings
        {
            Indent = true
        });

        serializer.Serialize(xmlWriter, value);
        return stringWriter.ToString();
    }

    public static JsonElement? TryParseJsonElement(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void StoreMovuApiExchangeArtifacts(
        FlowExecutionContext context,
        IReadOnlyList<MovuApiExchange>? exchanges,
        string requestArtifactPrefix = "movuApiRequest",
        string responseArtifactPrefix = "movuApiResponse",
        string? artifactKeyPrefix = null)
    {
        if (exchanges is null || exchanges.Count == 0)
        {
            return;
        }

        for (var index = 0; index < exchanges.Count; index++)
        {
            var exchange = exchanges[index];
            var sequence = (index + 1).ToString("D2");
            var artifactSuffix = string.IsNullOrWhiteSpace(artifactKeyPrefix)
                ? sequence
                : $"{artifactKeyPrefix}_{sequence}";

            var requestArtifact = new MovuApiRequestArtifact(
                sequence,
                exchange.Method,
                exchange.Url,
                ToArtifactBody(exchange.RequestBody));

            var responseArtifact = new MovuApiResponseArtifact(
                sequence,
                exchange.StatusCode,
                exchange.ReasonPhrase,
                ToArtifactBody(exchange.ResponseBody));

            context.StoreArtifact(
                $"{requestArtifactPrefix}_{artifactSuffix}",
                JsonSerializer.Serialize(requestArtifact),
                "application/json");

            context.StoreArtifact(
                $"{responseArtifactPrefix}_{artifactSuffix}",
                JsonSerializer.Serialize(responseArtifact),
                "application/json");
        }
    }

    private static object? ToArtifactBody(string? body)
    {
        var jsonBody = TryParseJsonElement(body);
        if (jsonBody is not null)
        {
            return jsonBody.Value;
        }

        return string.IsNullOrWhiteSpace(body) ? null : body;
    }

    public static async Task<(BlobStorageReference Reference, string FullFilePath)> UploadMappedPayloadClaimCheckAsync(
        IBlobStorageGateway blobStorageGateway,
        MapperStorageOptions storageOptions,
        FlowExecutionContext context,
        string flowKey,
        DateTimeOffset executedAtUtc,
        string payload,
        string fileExtension,
        string contentType,
        string startedTraceMessage,
        string completedTraceMessage,
        CancellationToken cancellationToken)
    {
        var sourceFileName = ResolveSourceFileName(context);
        var fileFriendlyFlowKey = GetFileFriendlyFlowKey(flowKey);
        var storageAccount = storageOptions.DefaultAccountName ?? throw new InvalidOperationException("Claim check storage account must be configured.");

        var claimCheckTarget = BlobStoragePathBuilder.BuildClaimCheckReference(
            storageAccount,
            ClaimCheckContainerName,
            fileFriendlyFlowKey,
            executedAtUtc,
            sourceFileName,
            ClaimCheckFolderPathPattern,
            ClaimCheckFileNamePattern,
            fileExtension);

        context.AddTrace(startedTraceMessage, data: new Dictionary<string, string>
        {
            ["accountName"] = claimCheckTarget.AccountName ?? string.Empty,
            ["container"] = claimCheckTarget.Container ?? string.Empty,
            ["folderPath"] = claimCheckTarget.FolderPath ?? string.Empty,
            ["fileName"] = claimCheckTarget.FileName ?? string.Empty
        });

        var claimCheckReference = await blobStorageGateway.WriteTextAsync(claimCheckTarget, fileExtension, payload, contentType, cancellationToken);
        var claimCheckFullFilePath = EnsureLeadingSlash(claimCheckReference.FullFilePath);

        context.AddTrace(completedTraceMessage, data: new Dictionary<string, string>
        {
            ["blobFilePath"] = claimCheckFullFilePath,
            ["blobFileName"] = claimCheckReference.FileName ?? string.Empty
        });

        return (claimCheckReference, claimCheckFullFilePath);
    }
}
