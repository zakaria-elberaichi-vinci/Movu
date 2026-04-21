using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Inbound;
using AppInt.LogisticsWarehousing.Resources.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

public sealed class MovuHandlingUnitsZsaldiFlowExecutionHandler
    : FlowInputHandlerBase<XDocument, MovuHandlingUnitsZsaldiFlowResult>
{
    private const string MessageType = "ZSALDI";
    private const string BasicType = "ZSALDI";
    private const string IntegrationTopicPrefix = "sbst-pubsub-app-integration-";
    private const string ClaimCheckContainerName = "movu-flow";
    private const string ClaimCheckFolderPathPattern = "{utcNow:yyyyMMdd}";
    private const string ClaimCheckFileNamePattern = "{guid:N}_{sourceFileNameWithoutExtension}";
    private const string ClaimCheckFileExtension = ".xml";
    private const string SourceFileNameMetadataKey = "sourceFileName";
    private const string DefaultBusinessFlow = "bemovu1120";

    private readonly IConfiguration _configuration;
    private readonly IBlobStorageGateway _blobStorageGateway;
    private readonly IMovuOutboundHandlingUnitsQueryService _queryService;
    private readonly MapperStorageOptions _storageOptions;

    public MovuHandlingUnitsZsaldiFlowExecutionHandler(
        IConfiguration configuration,
        IBlobStorageGateway blobStorageGateway,
        IMovuOutboundHandlingUnitsQueryService queryService,
        IOptions<MapperStorageOptions> storageOptions)
    {
        _configuration = configuration;
        _blobStorageGateway = blobStorageGateway;
        _queryService = queryService;
        _storageOptions = storageOptions.Value;
    }

    public override string FlowKey => FlowExecutionKeys.MovuHandlingUnitsZsaldi;

    public override string DisplayName => "Map Movu handling units to SAP ZSALDI inventory record";

    public override string Version => "1.0.0";

    public override async Task<MovuHandlingUnitsZsaldiFlowResult> HandleAsync(
        XDocument inputDocument,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        var idocElement = GetIdocElement(inputDocument);
        var requestedHandlingUnitId = ExtractRequestedHandlingUnitId(inputDocument);
        var queryMode = string.IsNullOrWhiteSpace(requestedHandlingUnitId) ? "full" : "single";

        context.SetTrackedProperties(BuildTrackedProperties(idocElement, requestedHandlingUnitId, queryMode));
        context.AddTrace("Received SAP ZSALDI input", data: new Dictionary<string, string>
        {
            ["rootElement"] = inputDocument.Root?.Name.LocalName ?? "(unknown)",
            ["queryMode"] = queryMode,
            ["handlingUnitId"] = requestedHandlingUnitId ?? string.Empty
        });

        context.AddTrace("Fetching handling units from Movu outbound API via APIM", data: new Dictionary<string, string>
        {
            ["queryMode"] = queryMode
        });

        var queryResponse = string.IsNullOrWhiteSpace(requestedHandlingUnitId)
            ? await _queryService.GetHandlingUnitsAsync(cancellationToken)
            : await _queryService.GetHandlingUnitByIdAsync(requestedHandlingUnitId!, cancellationToken);

        context.AddTrace("Received handling units from Movu outbound API", data: new Dictionary<string, string>
        {
            ["statusCode"] = ((int)queryResponse.StatusCode).ToString(),
            ["queryMode"] = queryMode,
            ["responseLength"] = queryResponse.ResponseBody?.Length.ToString(CultureInfo.InvariantCulture) ?? "0"
        });

        context.AddTrace("Mapping Movu handling units to SAP ZSALDI XML");
        var records = ParseHandlingUnitRecords(queryResponse.ResponseBody ?? string.Empty);
        var xmlDocument = BuildZsaldiXml(records, executedAtUtc);
        var serializedXml = xmlDocument.ToString(SaveOptions.DisableFormatting);

        context.AddTrace("Mapped Movu handling units to SAP ZSALDI XML", data: new Dictionary<string, string>
        {
            ["recordCount"] = records.Count.ToString()
        });
        if (records.Count == 0)
        {
            context.AddTrace(
                "No handling units were returned by Movu for ZSALDI flow execution.",
                level: "Warning",
                data: new Dictionary<string, string>
                {
                    ["queryMode"] = queryMode,
                    ["handlingUnitId"] = requestedHandlingUnitId ?? string.Empty
                });
        }

        var sourceFileName = ResolveSourceFileName(context);
        var claimCheckTarget = BlobStoragePathBuilder.BuildClaimCheckReference(
            _storageOptions.DefaultAccountName ?? throw new InvalidOperationException("Claim check storage account must be configured."),
            ClaimCheckContainerName,
            FlowKey,
            executedAtUtc,
            sourceFileName,
            ClaimCheckFolderPathPattern,
            ClaimCheckFileNamePattern,
            ClaimCheckFileExtension);

        context.AddTrace("Sending mapped ZSALDI XML to blob storage", data: new Dictionary<string, string>
        {
            ["accountName"] = claimCheckTarget.AccountName ?? string.Empty,
            ["container"] = claimCheckTarget.Container ?? string.Empty,
            ["folderPath"] = claimCheckTarget.FolderPath ?? string.Empty,
            ["fileName"] = claimCheckTarget.FileName ?? string.Empty
        });

        var claimCheckReference = await _blobStorageGateway.WriteTextAsync(
            claimCheckTarget,
            ClaimCheckFileExtension,
            serializedXml,
            "application/xml",
            cancellationToken);
        var claimCheckFullFilePath = EnsureLeadingSlash(claimCheckReference.FullFilePath);

        context.AddTrace("Mapped ZSALDI XML written to blob storage", data: new Dictionary<string, string>
        {
            ["blobFilePath"] = claimCheckFullFilePath,
            ["blobFileName"] = claimCheckReference.FileName ?? string.Empty
        });

        return new MovuHandlingUnitsZsaldiFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            RecordCount = records.Count,
            IdocXml = serializedXml,
            Content = new ClaimCheckContent(
                claimCheckFullFilePath,
                claimCheckReference.FileName!,
                ResolveBusinessFlow()),
            ExecutedAtUtc = executedAtUtc,
            SBProps = new ServiceBusProperties(
                Domain: "SAP",
                Action: "Send",
                Service: "IDocAsync",
                Version: "1.0",
                TopicName: BuildIntegrationTopicName(),
                MessageType: MessageType)
        };
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(
        XElement? idocElement,
        string? handlingUnitId,
        string queryMode)
    {
        var controlRecord = idocElement?.Element("EDI_DC40") ?? idocElement?.Descendants("EDI_DC40").FirstOrDefault();
        var messageType = Normalize(controlRecord?.Element("MESTYP")?.Value) ?? MessageType;
        var idocType = Normalize(controlRecord?.Element("IDOCTYP")?.Value) ?? string.Empty;
        var receiverPartner = Normalize(controlRecord?.Element("RCVPRN")?.Value) ?? string.Empty;
        var idocNumber = Normalize(controlRecord?.Element("DOCNUM")?.Value) ?? string.Empty;

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = idocNumber,
            ["BusinessProcessIdType1"] = "messageType",
            ["BusinessProcessId1"] = messageType,
            ["BusinessProcessIdType2"] = "idocType",
            ["BusinessProcessId2"] = idocType,
            ["BusinessProcessIdType3"] = "RCVPRN",
            ["BusinessProcessId3"] = receiverPartner.ToLowerInvariant(),
            ["BusinessProcessIdType4"] = "flowKey",
            ["BusinessProcessId4"] = FlowExecutionKeys.MovuHandlingUnitsZsaldi,
            ["flowKey"] = FlowExecutionKeys.MovuHandlingUnitsZsaldi,
            ["queryMode"] = queryMode,
            ["handlingUnitId"] = handlingUnitId ?? string.Empty
        };
    }

    private static string? ExtractRequestedHandlingUnitId(XDocument inputDocument)
    {
        var segmentValue = inputDocument
            .Descendants("ZZSALDI01")
            .Select(segment => Normalize(segment.Element("EXIDV")?.Value))
            .FirstOrDefault(value => value is not null);

        if (!string.IsNullOrWhiteSpace(segmentValue))
        {
            return segmentValue;
        }

        return inputDocument
            .Descendants("EXIDV")
            .Select(element => Normalize(element.Value))
            .FirstOrDefault(value => value is not null);
    }

    private static List<HandlingUnitRecord> ParseHandlingUnitRecords(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return [];
        }

        using var document = JsonDocument.Parse(responseBody);
        var root = document.RootElement;
        var entries = EnumerateHandlingUnitEntries(root).ToList();

        var records = new List<HandlingUnitRecord>();
        foreach (var entry in entries)
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var id = GetString(entry, "id");
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            var storageProfile = entry.TryGetProperty("storageProfile", out var storageProfileElement)
                && storageProfileElement.ValueKind == JsonValueKind.Object
                ? storageProfileElement
                : default;

            var stockId = storageProfile.ValueKind == JsonValueKind.Object
                ? GetString(storageProfile, "stockId")
                : null;
            var quality = storageProfile.ValueKind == JsonValueKind.Object
                ? NormalizeQuality(GetString(storageProfile, "quality"))
                : null;
            var quantity = storageProfile.ValueKind == JsonValueKind.Object
                ? GetDecimal(storageProfile, "quantity")
                : null;
            var bestBefore = storageProfile.ValueKind == JsonValueKind.Object
                ? ParseBestBefore(GetString(storageProfile, "bestBefore"))
                : null;

            records.Add(new HandlingUnitRecord(id.Trim(), stockId, quality, quantity, bestBefore));
        }

        return records;
    }

    private static IEnumerable<JsonElement> EnumerateHandlingUnitEntries(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in root.EnumerateArray())
            {
                yield return entry;
            }

            yield break;
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        if (root.TryGetProperty("handlingUnitSummary", out var summary))
        {
            foreach (var entry in EnumerateHandlingUnitEntries(summary))
            {
                yield return entry;
            }

            yield break;
        }

        if (root.TryGetProperty("items", out var items))
        {
            foreach (var entry in EnumerateHandlingUnitEntries(items))
            {
                yield return entry;
            }

            yield break;
        }

        if (root.TryGetProperty("handlingUnits", out var handlingUnits))
        {
            foreach (var entry in EnumerateHandlingUnitEntries(handlingUnits))
            {
                yield return entry;
            }

            yield break;
        }

        if (root.TryGetProperty("data", out var data))
        {
            foreach (var entry in EnumerateHandlingUnitEntries(data))
            {
                yield return entry;
            }

            yield break;
        }

        if (root.TryGetProperty("id", out _))
        {
            yield return root;
        }
    }

    private static XDocument BuildZsaldiXml(IReadOnlyCollection<HandlingUnitRecord> records, DateTimeOffset generatedAtUtc)
    {
        return new XDocument(
            new XElement(
                "ZSALDI",
                records.Select(record => BuildZsaldiSegment(record, generatedAtUtc))));
    }

    private static XElement BuildZsaldiSegment(HandlingUnitRecord record, DateTimeOffset generatedAtUtc)
    {
        var (matnr, altme, charg) = ParseStockId(record.StockId);
        var quantityText = record.Quantity.HasValue
            ? record.Quantity.Value.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        var quality = NormalizeQuality(record.Quality);
        var clabs = quality == "A" ? quantityText : string.Empty;
        var cinsm = quality == "Q" ? quantityText : string.Empty;
        var speme = quality == "S" ? quantityText : string.Empty;
        var bestBefore = record.BestBefore.HasValue
            ? record.BestBefore.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
            : string.Empty;

        return new XElement(
            "ZZSALDI01",
            new XElement("WERKS", string.Empty),
            new XElement("LGORT", string.Empty),
            new XElement("MATNR", PadLeftMaterialNumber(matnr)),
            new XElement("CHARG", charg),
            new XElement("LICHA", string.Empty),
            new XElement("VFDAT", bestBefore),
            new XElement("EXIDV", record.Id),
            new XElement("CLABS", clabs),
            new XElement("CINSM", cinsm),
            new XElement("SPEME", speme),
            new XElement("ALTME", altme),
            new XElement("ERDAT", generatedAtUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture)),
            new XElement("ERZET", generatedAtUtc.ToString("HHmmss", CultureInfo.InvariantCulture)));
    }

    private static (string Matnr, string Altme, string Charg) ParseStockId(string? stockId)
    {
        if (string.IsNullOrWhiteSpace(stockId))
        {
            return (string.Empty, string.Empty, string.Empty);
        }

        var parts = stockId.Split('-', StringSplitOptions.TrimEntries);
        if (parts.Length == 1)
        {
            return (parts[0], string.Empty, string.Empty);
        }

        if (parts.Length == 2)
        {
            return (parts[0], parts[1], string.Empty);
        }

        return (
            parts[0],
            parts[1],
            string.Join('-', parts.Skip(2)));
    }

    private static string PadLeftMaterialNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.Length >= 18)
        {
            return trimmed;
        }

        return trimmed.PadLeft(18, '0');
    }

    private static DateTimeOffset? ParseBestBefore(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToUniversalTime()
            : null;
    }

    private static decimal? GetDecimal(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        if (property.ValueKind == JsonValueKind.Number && property.TryGetDecimal(out var number))
        {
            return number;
        }

        if (property.ValueKind == JsonValueKind.String &&
            decimal.TryParse(property.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => Normalize(property.GetString()),
            JsonValueKind.Number => Normalize(property.GetRawText()),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static string NormalizeQuality(string? quality)
    {
        if (string.IsNullOrWhiteSpace(quality))
        {
            return string.Empty;
        }

        return quality.Trim().ToUpperInvariant() switch
        {
            "A" => "A",
            "Q" => "Q",
            "S" => "S",
            var value => value
        };
    }

    private string BuildIntegrationTopicName()
    {
        var environment = _configuration["environment"]?.Trim();
        if (string.IsNullOrWhiteSpace(environment))
        {
            throw new InvalidOperationException("environment configuration is missing.");
        }

        return $"{IntegrationTopicPrefix}{environment}01";
    }

    private string ResolveSourceFileName(FlowExecutionContext context)
    {
        foreach (var key in new[] { SourceFileNameMetadataKey, "originalFileName", "fileName" })
        {
            if (context.Metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return "mapped.xml";
    }

    private string ResolveBusinessFlow()
    {
        var businessFlow = _configuration["businessFlow"]?.Trim();
        if (!string.IsNullOrWhiteSpace(businessFlow))
        {
            return businessFlow;
        }

        return DefaultBusinessFlow;
    }

    private static XElement? GetIdocElement(XDocument inputDocument)
    {
        var root = inputDocument.Root;
        if (root is null)
        {
            return null;
        }

        if (root.Name.LocalName == "IDOC")
        {
            return root;
        }

        return root.Element("IDOC") ?? root;
    }

    private static string EnsureLeadingSlash(string? fullFilePath)
    {
        if (string.IsNullOrWhiteSpace(fullFilePath))
        {
            return "/";
        }

        return fullFilePath.StartsWith('/')
            ? fullFilePath
            : $"/{fullFilePath}";
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private sealed record HandlingUnitRecord(
        string Id,
        string? StockId,
        string? Quality,
        decimal? Quantity,
        DateTimeOffset? BestBefore);
}
