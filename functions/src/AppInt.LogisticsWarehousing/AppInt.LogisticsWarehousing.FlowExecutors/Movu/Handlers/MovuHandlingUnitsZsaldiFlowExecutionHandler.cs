using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Xml;
using System.Xml.Serialization;
using AppInt.Common.FlowPlatform.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Outbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Services;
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
    private const string SenderPartnerType = "LS", SenderPartnerName = "BEMOVU1120";

    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;
    private static readonly JsonSerializerOptions MovuResponseJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public override string FlowKey => FlowExecutionKeys.MovuHandlingUnitsZsaldi;
    public override string DisplayName => "Map Movu handling units to SAP ZSALDI01 inventory record";
    public override string Version => "1.0.0";

    public override async Task<MovuHandlingUnitsZsaldiFlowResult> HandleAsync(ZsaldiRequestIdoc idoc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        var sourceDocumentNumber = MovuFlowHelper.Normalize(idoc.ControlRecord?.DocNum) ?? string.Empty;
        var (requestedHandlingUnitId, queryMode) = DetermineQueryModeAndHandlingUnit(idoc);

        context.SetTrackedProperties(BuildTrackedProperties(idoc, requestedHandlingUnitId, queryMode));
        TraceInputReceived(context, requestedHandlingUnitId, queryMode);

        var records = await FetchAndMapHandlingUnitsAsync(requestedHandlingUnitId, queryMode, context, cancellationToken);
        context.AddTrace("Mapping Movu handling units to SAP ZSALDI01 XML");
        TraceMappingComplete(context, records, queryMode, requestedHandlingUnitId);

        var (claimCheckReference, claimCheckFullFilePath) = await UploadResultAsync(records, sourceDocumentNumber, executedAtUtc, context, cancellationToken);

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
            StoreMovuApiArtifacts(context, queryResponse);
            context.StoreArtifact("movuApiResponse", queryResponse.ResponseBody, "application/json");
            return ParseHandlingUnitRecords(queryResponse.ResponseBody);
        }
        catch (MovuApiRequestException exception)
        {
            StoreMovuApiArtifacts(context, exception.Response);
            context.AddTrace("Failed to fetch handling units from Movu outbound API", level: "Error", data: new Dictionary<string, string>
            {
                ["queryMode"] = queryMode,
                ["handlingUnitId"] = handlingUnitId ?? string.Empty,
                ["error"] = exception.Message
            });
            throw;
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

    private static void StoreMovuApiArtifacts(FlowExecutionContext context, MovuApiResponse response)
    {
        var exchanges = response.Exchanges;
        if (exchanges is null || exchanges.Count == 0)
        {
            return;
        }

        for (var index = 0; index < exchanges.Count; index++)
        {
            var exchange = exchanges[index];
            var sequence = (index + 1).ToString("D2");
            context.StoreArtifact(
                $"movuApiRequest_{sequence}",
                JsonSerializer.Serialize(new { sequence, method = exchange.Method, url = exchange.Url, body = exchange.RequestBody }),
                "application/json");
            context.StoreArtifact(
                $"movuApiResponse_{sequence}",
                JsonSerializer.Serialize(new { sequence, statusCode = exchange.StatusCode, reasonPhrase = exchange.ReasonPhrase, body = exchange.ResponseBody }),
                "application/json");
        }
    }

    private async Task<(BlobStorageReference Reference, string FullFilePath)> UploadResultAsync(List<HandlingUnitRecord> records, string sourceDocumentNumber, DateTimeOffset executedAtUtc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var zsaldiIdoc = BuildZsaldiIdoc(records, sourceDocumentNumber, executedAtUtc);
        var serializedXml = SerializeZsaldiIdoc(zsaldiIdoc);
        context.StoreArtifact("mappedZsaldiXml", serializedXml, "application/xml");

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
        context.SetServiceBusReturnProperties(new ServiceBusProperties(Domain: "SAP", Action: "Send", Service: "IDocAsync", Version: "1.0", TopicName: BuildIntegrationTopicName(), MessageType: MessageType));

        return new MovuHandlingUnitsZsaldiFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            RecordCount = records.Count,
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
            ["responseLength"] = response.ResponseBody.Length.ToString(CultureInfo.InvariantCulture)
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
            var handlingUnit = DeserializeHandlingUnit(entry);
            var id = MovuFlowHelper.Normalize(handlingUnit?.Id);
            if (string.IsNullOrWhiteSpace(id)) continue;
            var storageProfile = handlingUnit!.StorageProfile;
            var stockId = MovuFlowHelper.Normalize(storageProfile?.StockId);
            var quality = NormalizeQuality(storageProfile?.Quality);
            var quantity = storageProfile?.Quantity;
            var bestBefore = ParseBestBefore(storageProfile?.BestBefore);
            records.Add(new HandlingUnitRecord(id.Trim(), stockId, quality, quantity, bestBefore));
        }
        return records;
    }

    private static MovuHandlingUnitResponse? DeserializeHandlingUnit(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<MovuHandlingUnitResponse>(entry.GetRawText(), MovuResponseJsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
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

    private static ZsaldiSendIdoc BuildZsaldiIdoc(IReadOnlyCollection<HandlingUnitRecord> records, string sourceDocumentNumber, DateTimeOffset generatedAtUtc)
    {
        return new ZsaldiSendIdoc
        {
            IdocData = new ZsaldiSendIdocData
            {
                ControlRecord = CreateControlRecord(sourceDocumentNumber, generatedAtUtc),
                Segments = records.Select(record => BuildZsaldiSegment(record, sourceDocumentNumber, generatedAtUtc)).ToList()
            }
        };
    }

    private static ZsaldiSendInventorySegment BuildZsaldiSegment(HandlingUnitRecord record, string sourceDocumentNumber, DateTimeOffset generatedAtUtc)
    {
        var (matnr, altme, charg) = ParseStockId(record.StockId);
        var quantityText = record.Quantity.HasValue ? record.Quantity.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
        var quality = NormalizeQuality(record.Quality);
        var clabs = quality == "A" ? quantityText : string.Empty;
        var cinsm = quality == "Q" ? quantityText : string.Empty;
        var cspem = quality == "S" ? quantityText : string.Empty;
        var bestBefore = record.BestBefore.HasValue ? record.BestBefore.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture) : string.Empty;
        return new ZsaldiSendInventorySegment
        {
            DataHeaderColumnDocNum = sourceDocumentNumber,
            Werks = string.Empty,
            Lgort = string.Empty,
            Matnr = PadLeftMaterialNumber(matnr),
            Charg = charg,
            Licha = string.Empty,
            Vfdat = bestBefore,
            ExIdv = record.Id,
            Altme = altme,
            Clabs = clabs,
            Cinsm = cinsm,
            Cspem = cspem,
            Erdat = generatedAtUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            Erzet = generatedAtUtc.ToString("HHmmss", CultureInfo.InvariantCulture)
        };
    }

    private static ZsaldiSendControlRecord CreateControlRecord(string sourceDocumentNumber, DateTimeOffset generatedAtUtc)
    {
        return new ZsaldiSendControlRecord
        {
            TabNam = "EDI_DC40",
            Mandt = "100",
            DocNum = sourceDocumentNumber,
            Direct = "2",
            IdocType = MessageType,
            MessageType = MessageType,
            StandardMessageType = BasicType,
            SenderPartnerType = SenderPartnerType,
            SenderPartner = SenderPartnerName,
            SenderPort = string.Empty,
            ReceiverPort = string.Empty,
            ReceiverPartnerType = string.Empty,
            ReceiverPartner = string.Empty,
            CreatedOn = generatedAtUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            CreatedAt = generatedAtUtc.ToString("HHmmss", CultureInfo.InvariantCulture),
            ReferenceMessage = string.Empty,
            ArchiveKey = string.Empty
        };
    }

    private static string SerializeZsaldiIdoc(ZsaldiSendIdoc idoc)
    {
        var serializer = new XmlSerializer(typeof(ZsaldiSendIdoc));
        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add(string.Empty, ZsaldiSendIdoc.SendNamespace);

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        using var xmlWriter = XmlWriter.Create(writer, new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            Indent = false
        });
        serializer.Serialize(xmlWriter, idoc, namespaces);
        return writer.ToString();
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

    private static string NormalizeQuality(string? quality)
    {
        if (string.IsNullOrWhiteSpace(quality)) return string.Empty;
        return quality.Trim().ToUpperInvariant() switch { "A" => "A", "Q" => "Q", "S" => "S", var value => value };
    }

    private string BuildIntegrationTopicName() => MovuFlowHelper.BuildIntegrationTopicName(configuration);
    private string ResolveBusinessFlow() => MovuFlowHelper.ResolveBusinessFlow(configuration, DefaultBusinessFlow);

    private sealed record HandlingUnitRecord(string Id, string? StockId, string? Quality, decimal? Quantity, DateTimeOffset? BestBefore);
}
