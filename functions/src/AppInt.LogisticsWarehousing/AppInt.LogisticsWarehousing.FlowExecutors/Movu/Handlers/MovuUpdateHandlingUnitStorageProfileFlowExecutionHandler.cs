using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Outbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP WMMBXY IDOC transfer postings to Movu handling unit storage profile updates.
/// </summary>
public sealed class MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler
    : FlowInputHandlerBase<XDocument, MovuUpdateHandlingUnitStorageProfileFlowResult>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    private readonly IMovuOutboundHandlingUnitStorageProfileService _handlingUnitStorageProfileService;
    private readonly ILogger<MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler> _logger;

    public MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler(
        IMovuOutboundHandlingUnitStorageProfileService handlingUnitStorageProfileService,
        ILogger<MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler> logger)
    {
        _handlingUnitStorageProfileService = handlingUnitStorageProfileService;
        _logger = logger;
    }

    public override string FlowKey => FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile;

    public override string DisplayName => "Update Movu Handling Unit Storage Profile";

    public override string Version => "1.0.0";

    public override async Task<MovuUpdateHandlingUnitStorageProfileFlowResult> HandleAsync(
        XDocument idocDocument,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        var idocElement = GetIdocElement(idocDocument)
            ?? throw new InvalidOperationException("Could not find IDOC element in XML");

        context.SetTrackedProperties(ExtractTrackedPropertiesFromIdoc(idocElement));
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string>
        {
            ["rootElement"] = idocDocument.Root?.Name.LocalName ?? "(unknown)"
        });

        context.AddTrace("Mapping SAP WMMBXY IDOC to Movu handling unit storage profile updates");
        var updates = MapSegmentsToUpdates(idocElement, context);

        context.AddTrace("Mapped SAP WMMBXY IDOC to Movu handling unit storage profile updates", data: new Dictionary<string, string>
        {
            ["updateCount"] = updates.Count.ToString()
        });
        if (updates.Count == 0)
        {
            context.AddTrace(
                "No eligible WMMBXY segments found for handling unit storage profile updates.",
                level: "Warning");
        }

        var requestPayload = JsonSerializer.Serialize(updates, JsonOptions);
        context.AddTrace(
            "Serialized Movu handling unit storage profile updates to JSON",
            data: new Dictionary<string, string>
            {
                ["jsonLength"] = requestPayload.Length.ToString(CultureInfo.InvariantCulture)
            });
        var responses = new List<HandlingUnitStorageProfilePatchResponse>();

        foreach (var update in updates)
        {
            var patchBody = JsonSerializer.Serialize(update.StorageProfile, JsonOptions);
            context.AddTrace("Sending handling unit storage profile patch to Movu outbound API via APIM", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId
            });

            MovuOutboundHandlingUnitStorageProfileResponse patchResponse;
            try
            {
                patchResponse = await _handlingUnitStorageProfileService.PatchStorageProfileAsync(
                    update.HandlingUnitId,
                    patchBody,
                    cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                _logger.LogError(
                    exception,
                    "Movu handling unit storage profile patch failed for handlingUnitId {HandlingUnitId}",
                    update.HandlingUnitId);

                context.AddTrace(
                    "Movu handling unit storage profile patch failed",
                    level: "Error",
                    data: new Dictionary<string, string>
                    {
                        ["handlingUnitId"] = update.HandlingUnitId,
                        ["error"] = exception.Message
                    });

                throw;
            }

            context.AddTrace("Movu handling unit storage profile patch successful", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId,
                ["statusCode"] = ((int)patchResponse.StatusCode).ToString()
            });

            responses.Add(new HandlingUnitStorageProfilePatchResponse(
                update.HandlingUnitId,
                (int)patchResponse.StatusCode,
                patchResponse.ResponseBody));
        }

        return new MovuUpdateHandlingUnitStorageProfileFlowResult(
            Success: true,
            UpdatedHandlingUnitCount: updates.Count,
            RequestPayload: requestPayload,
            ResponsePayload: JsonSerializer.Serialize(responses, JsonOptions),
            ExecutedAtUtc: requestedAt);
    }

    private static List<HandlingUnitStorageProfilePatchRequest> MapSegmentsToUpdates(
        XElement idocElement,
        FlowExecutionContext context)
    {
        var updates = new List<HandlingUnitStorageProfilePatchRequest>();

        foreach (var segment in idocElement.Descendants("E1MBXYI"))
        {
            var postingIndicator = Normalize(segment.Element("SHKZG")?.Value);
            if (!string.Equals(postingIndicator, "S", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var handlingUnitId = FirstNonEmpty(
                Normalize(segment.Element("Z1MBXYI")?.Element("EXIDV")?.Value),
                Normalize(segment.Element("EXIDV")?.Value));
            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddTrace(
                    "Skipped WMMBXY segment with SHKZG='S' because handling unit id was missing (Z1MBXYI-EXIDV).",
                    level: "Warning");
                continue;
            }

            var storageProfile = new Dictionary<string, object>
            {
                ["quality"] = MapQuality(Normalize(segment.Element("INSMK")?.Value))
            };

            var bestBefore = ParseBestBeforeUtc(Normalize(segment.Element("VFDAT")?.Value));
            if (!string.IsNullOrWhiteSpace(bestBefore))
            {
                storageProfile["bestBefore"] = bestBefore;
            }

            updates.Add(new HandlingUnitStorageProfilePatchRequest(handlingUnitId, storageProfile));
        }

        return updates;
    }

    private static string MapQuality(string? stockCategory)
    {
        if (string.IsNullOrWhiteSpace(stockCategory))
        {
            return "A";
        }

        return string.Equals(stockCategory, "X", StringComparison.OrdinalIgnoreCase)
            ? "Q"
            : stockCategory;
    }

    private static string? ParseBestBeforeUtc(string? sapDate)
    {
        if (string.IsNullOrWhiteSpace(sapDate) || sapDate == "00000000")
        {
            return null;
        }

        if (!DateTime.TryParseExact(
                sapDate,
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDate))
        {
            return null;
        }

        var utcDate = new DateTimeOffset(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, TimeSpan.Zero);
        return utcDate.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }

    private static IReadOnlyDictionary<string, string> ExtractTrackedPropertiesFromIdoc(XElement idocElement)
    {
        var controlRecord = idocElement.Element("EDI_DC40") ?? idocElement.Descendants("EDI_DC40").FirstOrDefault();
        var messageType = Normalize(controlRecord?.Element("MESTYP")?.Value) ?? string.Empty;
        var idocType = Normalize(controlRecord?.Element("IDOCTYP")?.Value) ?? string.Empty;
        var receiverPartner = Normalize(controlRecord?.Element("RCVPRN")?.Value) ?? string.Empty;

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = Normalize(controlRecord?.Element("DOCNUM")?.Value) ?? string.Empty,
            ["BusinessProcessIdType1"] = "messageType",
            ["BusinessProcessId1"] = messageType,
            ["BusinessProcessIdType2"] = "idocType",
            ["BusinessProcessId2"] = idocType,
            ["BusinessProcessIdType3"] = "RCVPRN",
            ["BusinessProcessId3"] = receiverPartner.ToLowerInvariant(),
            ["BusinessProcessIdType4"] = "flowKey",
            ["BusinessProcessId4"] = FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile,
            ["flowKey"] = FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile
        };
    }

    private static XElement? GetIdocElement(XDocument idocDocument)
    {
        var root = idocDocument.Root;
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

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private sealed record HandlingUnitStorageProfilePatchRequest(
        string HandlingUnitId,
        Dictionary<string, object> StorageProfile);

    private sealed record HandlingUnitStorageProfilePatchResponse(
        string HandlingUnitId,
        int StatusCode,
        string ResponsePayload);
}
