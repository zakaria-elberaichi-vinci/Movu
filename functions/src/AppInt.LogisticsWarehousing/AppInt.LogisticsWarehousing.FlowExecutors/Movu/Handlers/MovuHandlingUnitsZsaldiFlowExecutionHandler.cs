using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.LogisticsWarehousing.FlowPlatform.Abstractions;
using AppInt.LogisticsWarehousing.FlowPlatform.Interfaces;
using AppInt.LogisticsWarehousing.FlowPlatform.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

public sealed class MovuHandlingUnitsZsaldiFlowExecutionHandler(
    IConfiguration configuration,
    IBlobStorageGateway blobStorageGateway,
    IMovuOutboundApiClient apiClient,
    IOptions<MapperStorageOptions> storageOptions)
    : FlowInputHandlerBase<ZsaldiRequestIdoc, MovuHandlingUnitsZsaldiFlowResult>
{
    private const string MessageType = "ZSALDI01", BasicType = "ZSALDI", DefaultBusinessFlow = "bemovu1120";

    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuHandlingUnitsZsaldi;
    public override string DisplayName => "Map Movu handling units to SAP ZSALDI01 inventory record";
    public override string Version => "1.0.0";

    public override async Task<MovuHandlingUnitsZsaldiFlowResult> HandleAsync(ZsaldiRequestIdoc idoc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        var (requestedHandlingUnitId, queryMode) = DetermineQueryModeAndHandlingUnit(idoc);

        context.SetTrackedProperties(BuildTrackedProperties(idoc, requestedHandlingUnitId, queryMode));
        TraceInputReceived(context, requestedHandlingUnitId, queryMode);

        var records = await FetchAndMapHandlingUnitsAsync(requestedHandlingUnitId, queryMode, context, cancellationToken);
        context.AddTrace("Mapping Movu handling units to SAP ZSALDI01 XML");
        TraceMappingComplete(context, records, queryMode, requestedHandlingUnitId);

        var (claimCheckReference, claimCheckFullFilePath) = await UploadResultAsync(records, executedAtUtc, context, cancellationToken);

        return BuildResult(context, records, claimCheckReference, claimCheckFullFilePath, executedAtUtc);
    }

    private static (string?, string) DetermineQueryModeAndHandlingUnit(ZsaldiRequestIdoc idoc)
    {
        var requestedHandlingUnitId = ExtractRequestedHandlingUnitId(idoc);
        return (requestedHandlingUnitId, string.IsNullOrWhiteSpace(requestedHandlingUnitId) ? "full" : "single");
    }

    private async Task<List<HandlingUnitRecord>> FetchAndMapHandlingUnitsAsync(string? handlingUnitId, string queryMode, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        TraceFetchStarted(context, queryMode);
        try
        {
            var queryResponse = string.IsNullOrWhiteSpace(handlingUnitId)
                ? await apiClient.GetHandlingUnitsAsync(cancellationToken)
                : await apiClient.GetHandlingUnitByIdAsync(handlingUnitId, cancellationToken);

            TraceFetchCompleted(context, queryResponse, queryMode);
            return ParseHandlingUnitRecords(queryResponse.ResponseBody);
        }
        catch (HttpRequestException exception)
        {
            context.AddTrace("Failed to fetch handling units from Movu outbound API", level: "Error", data: new Dictionary<string, string>
            {
                ["queryMode"] = queryMode,
                ["handlingUnitId"] = handlingUnitId ?? string.Empty,
                ["error"] = exception.Message
            });
            throw;
        }
    }

    private async Task<(BlobStorageReference Reference, string FullFilePath)> UploadResultAsync(List<HandlingUnitRecord> records, DateTimeOffset executedAtUtc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var xmlDocument = BuildZsaldiXml(records, executedAtUtc);
        var serializedXml = xmlDocument.ToString(SaveOptions.DisableFormatting);

        var sourceFileName = MovuFlowHelper.ResolveSourceFileName(context);
        var fileFriendlyFlowKey = MovuFlowHelper.GetFileFriendlyFlowKey(FlowKey);
        var storageAccount = _storageOptions.DefaultAccountName ?? throw new InvalidOperationException("Claim check storage account must be configured.");
        var claimCheckTarget = BlobStoragePathBuilder.BuildClaimCheckReference(storageAccount, MovuFlowHelper.ClaimCheckContainerName, fileFriendlyFlowKey, executedAtUtc, sourceFileName, MovuFlowHelper.ClaimCheckFolderPathPattern, MovuFlowHelper.ClaimCheckFileNamePattern, MovuFlowHelper.ClaimCheckFileExtension);

        TraceUploadStarted(context, claimCheckTarget);
        var claimCheckReference = await blobStorageGateway.WriteTextAsync(claimCheckTarget, MovuFlowHelper.ClaimCheckFileExtension, serializedXml, "application/xml", cancellationToken);
        var claimCheckFullFilePath = MovuFlowHelper.EnsureLeadingSlash(claimCheckReference.FullFilePath);

        TraceUploadCompleted(context, claimCheckFullFilePath, claimCheckReference.FileName);
        return (claimCheckReference, claimCheckFullFilePath);
    }

    private MovuHandlingUnitsZsaldiFlowResult BuildResult(FlowExecutionContext context, List<HandlingUnitRecord> records, BlobStorageReference claimCheck, string claimCheckFullFilePath, DateTimeOffset executedAtUtc)
    {
        var xmlDocument = BuildZsaldiXml(records, executedAtUtc);
        var serializedXml = xmlDocument.ToString(SaveOptions.DisableFormatting);

        context.SetServiceBusReturnProperties(new ServiceBusProperties(Domain: "SAP", Action: "Send", Service: "IDocAsync", Version: "1.0", TopicName: BuildIntegrationTopicName(), MessageType: MessageType));

        return new MovuHandlingUnitsZsaldiFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            RecordCount = records.Count,
            IdocXml = serializedXml,
            Content = new ClaimCheckContent(claimCheckFullFilePath, claimCheck.FileName!, ResolveBusinessFlow()),
            ExecutedAtUtc = executedAtUtc
        };
    }

    private static void TraceInputReceived(FlowExecutionContext context, string? handlingUnitId, string queryMode)
    {
        context.AddTrace("Received SAP ZSALDI input", data: new Dictionary<string, string>
        {
            ["rootElement"] = "ZSALDI01",
            ["queryMode"] = queryMode,
            ["handlingUnitId"] = handlingUnitId ?? string.Empty
        });
    }

    private static void TraceFetchStarted(FlowExecutionContext context, string queryMode) =>
        context.AddTrace("Fetching handling units from Movu outbound API via APIM", data: new Dictionary<string, string> { ["queryMode"] = queryMode });

    private static void TraceFetchCompleted(FlowExecutionContext context, MovuApiResponse response, string queryMode) =>
        context.AddTrace("Received handling units from Movu outbound API", data: new Dictionary<string, string>
        {
            ["statusCode"] = ((int)response.StatusCode).ToString(),
            ["queryMode"] = queryMode,
            ["responseLength"] = response.ResponseBody.Length.ToString(CultureInfo.InvariantCulture),
            ["responseBody"] = response.ResponseBody
        });

    private static void TraceMappingComplete(FlowExecutionContext context, List<HandlingUnitRecord> records, string queryMode, string? handlingUnitId)
    {
        context.AddTrace("Mapped Movu handling units to SAP ZSALDI XML", data: new Dictionary<string, string> { ["recordCount"] = records.Count.ToString() });
        if (records.Count == 0)
            context.AddTrace("No handling units were returned by Movu for ZSALDI flow execution.", level: "Warning", data: new Dictionary<string, string> { ["queryMode"] = queryMode, ["handlingUnitId"] = handlingUnitId ?? string.Empty });
    }

    private static void TraceUploadStarted(FlowExecutionContext context, BlobStorageReference target) =>
        context.AddTrace("Sending mapped ZSALDI XML to blob storage", data: new Dictionary<string, string>
        {
            ["accountName"] = target.AccountName ?? string.Empty,
            ["container"] = target.Container ?? string.Empty,
            ["folderPath"] = target.FolderPath ?? string.Empty,
            ["fileName"] = target.FileName ?? string.Empty
        });

    private static void TraceUploadCompleted(FlowExecutionContext context, string filePath, string? fileName) =>
        context.AddTrace("Mapped ZSALDI XML written to blob storage", data: new Dictionary<string, string> { ["blobFilePath"] = filePath, ["blobFileName"] = fileName ?? string.Empty });

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(ZsaldiRequestIdoc idoc, string? handlingUnitId, string queryMode)
    {
        var controlRecord = idoc.ControlRecord;
        var messageType = MovuFlowHelper.Normalize(controlRecord?.MessageType) ?? MessageType;
        var idocType = MovuFlowHelper.Normalize(controlRecord?.IdocType) ?? string.Empty;
        var receiverPartner = MovuFlowHelper.Normalize(controlRecord?.ReceiverPartner) ?? string.Empty;
        var idocNumber = MovuFlowHelper.Normalize(controlRecord?.DocNum) ?? string.Empty;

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
            ["BusinessProcessIdType5"] = "queryMode",
            ["BusinessProcessId5"] = queryMode,
            ["BusinessProcessIdType6"] = "handlingUnitId",
            ["BusinessProcessId6"] = handlingUnitId ?? string.Empty,
            ["BusinessProcessIdType7"] = "sourceSystem",
            ["BusinessProcessId7"] = "sap"
        };
    }

    private static string? ExtractRequestedHandlingUnitId(ZsaldiRequestIdoc idoc)
    {
        return MovuFlowHelper.Normalize(idoc.Zzsaldi01?.ExIdv);
    }

    private static List<HandlingUnitRecord> ParseHandlingUnitRecords(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody)) return [];
        using var document = JsonDocument.Parse(responseBody);
        var root = document.RootElement;
        var entries = EnumerateHandlingUnitEntries(root).ToList();
        var records = new List<HandlingUnitRecord>();
        foreach (var entry in entries)
        {
            if (entry.ValueKind != JsonValueKind.Object) continue;
            var id = GetString(entry, "id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            var storageProfile = entry.TryGetProperty("storageProfile", out var storageProfileElement) && storageProfileElement.ValueKind == JsonValueKind.Object ? storageProfileElement : default;
            var stockId = storageProfile.ValueKind == JsonValueKind.Object ? GetString(storageProfile, "stockId") : null;
            var quality = storageProfile.ValueKind == JsonValueKind.Object ? NormalizeQuality(GetString(storageProfile, "quality")) : null;
            var quantity = storageProfile.ValueKind == JsonValueKind.Object ? GetDecimal(storageProfile, "quantity") : null;
            var bestBefore = storageProfile.ValueKind == JsonValueKind.Object ? ParseBestBefore(GetString(storageProfile, "bestBefore")) : null;
            records.Add(new HandlingUnitRecord(id.Trim(), stockId, quality, quantity, bestBefore));
        }
        return records;
    }

    private static IEnumerable<JsonElement> EnumerateHandlingUnitEntries(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array) { foreach (var entry in root.EnumerateArray()) yield return entry; yield break; }
        if (root.ValueKind != JsonValueKind.Object) yield break;
        if (root.TryGetProperty("handlingUnitSummary", out var summary)) { foreach (var entry in EnumerateHandlingUnitEntries(summary)) yield return entry; yield break; }
        if (root.TryGetProperty("items", out var items)) { foreach (var entry in EnumerateHandlingUnitEntries(items)) yield return entry; yield break; }
        if (root.TryGetProperty("handlingUnits", out var handlingUnits)) { foreach (var entry in EnumerateHandlingUnitEntries(handlingUnits)) yield return entry; yield break; }
        if (root.TryGetProperty("data", out var data)) { foreach (var entry in EnumerateHandlingUnitEntries(data)) yield return entry; yield break; }
        if (root.TryGetProperty("id", out _)) yield return root;
    }

    private static XDocument BuildZsaldiXml(IReadOnlyCollection<HandlingUnitRecord> records, DateTimeOffset generatedAtUtc) =>
        new(new XElement("ZSALDI", records.Select(record => BuildZsaldiSegment(record, generatedAtUtc))));

    private static XElement BuildZsaldiSegment(HandlingUnitRecord record, DateTimeOffset generatedAtUtc)
    {
        var (matnr, altme, charg) = ParseStockId(record.StockId);
        var quantityText = record.Quantity.HasValue ? record.Quantity.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
        var quality = NormalizeQuality(record.Quality);
        var clabs = quality == "A" ? quantityText : string.Empty;
        var cinsm = quality == "Q" ? quantityText : string.Empty;
        var speme = quality == "S" ? quantityText : string.Empty;
        var bestBefore = record.BestBefore.HasValue ? record.BestBefore.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture) : string.Empty;
        return new XElement("ZZSALDI01",
            new XElement("WERKS", string.Empty), new XElement("LGORT", string.Empty), new XElement("MATNR", PadLeftMaterialNumber(matnr)),
            new XElement("CHARG", charg), new XElement("LICHA", string.Empty), new XElement("VFDAT", bestBefore),
            new XElement("EXIDV", record.Id), new XElement("ALTME", altme), new XElement("CLABS", clabs), new XElement("CINSM", cinsm), new XElement("SPEME", speme),
            new XElement("ERDAT", generatedAtUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture)),
            new XElement("ERZET", generatedAtUtc.ToString("HHmmss", CultureInfo.InvariantCulture)));
    }

    private static (string Matnr, string Altme, string Charg) ParseStockId(string? stockId)
    {
        if (string.IsNullOrWhiteSpace(stockId)) return (string.Empty, string.Empty, string.Empty);
        var parts = stockId.Split('-', StringSplitOptions.TrimEntries);
        if (parts.Length == 1) return (parts[0], string.Empty, string.Empty);
        if (parts.Length == 2) return (parts[0], parts[1], string.Empty);
        return (parts[0], parts[1], string.Join('-', parts.Skip(2)));
    }

    private static string PadLeftMaterialNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        if (trimmed.Length >= 18) return trimmed;
        return trimmed.PadLeft(18, '0');
    }

    private static DateTimeOffset? ParseBestBefore(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed) ? parsed.ToUniversalTime() : null;

    private static decimal? GetDecimal(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property)) return null;
        if (property.ValueKind == JsonValueKind.Number && property.TryGetDecimal(out var number)) return number;
        if (property.ValueKind == JsonValueKind.String && decimal.TryParse(property.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)) return parsed;
        return null;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property)) return null;
        return property.ValueKind switch { JsonValueKind.String => MovuFlowHelper.Normalize(property.GetString()), JsonValueKind.Number => MovuFlowHelper.Normalize(property.GetRawText()), JsonValueKind.True => "true", JsonValueKind.False => "false", _ => null };
    }

    private static string NormalizeQuality(string? quality)
    {
        if (string.IsNullOrWhiteSpace(quality)) return string.Empty;
        return quality.Trim().ToUpperInvariant() switch { "A" => "A", "Q" => "Q", "S" => "S", var value => value };
    }

    private string BuildIntegrationTopicName() => MovuFlowHelper.BuildIntegrationTopicName(configuration);
    private string ResolveBusinessFlow() => MovuFlowHelper.ResolveBusinessFlow(configuration, DefaultBusinessFlow);

    private sealed record HandlingUnitRecord(string Id, string? StockId, string? Quality, decimal? Quantity, DateTimeOffset? BestBefore);
}
