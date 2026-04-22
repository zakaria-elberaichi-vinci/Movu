using System.Globalization;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Outbound;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP WMMBXY IDOC transfer postings to Movu handling unit storage profile updates.
/// </summary>
public sealed class MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler(
    IMovuOutboundApiClient apiClient,
    ILogger<MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler> logger)
    : FlowInputHandlerBase<XDocument, MovuUpdateHandlingUnitStorageProfileFlowResult>
{
    public override string FlowKey => FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile;
    public override string DisplayName => "Update Movu Handling Unit Storage Profile";
    public override string Version => "1.0.0";

    public override async Task<MovuUpdateHandlingUnitStorageProfileFlowResult> HandleAsync(XDocument idocDocument, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        var idocElement = MovuFlowHelper.GetIdocElement(idocDocument) ?? throw new InvalidOperationException("Could not find IDOC element in XML");

        context.SetTrackedProperties(ExtractTrackedPropertiesFromIdoc(idocElement));
        TraceInputReceived(context, idocDocument);

        context.AddTrace("Mapping SAP WMMBXY IDOC to Movu handling unit storage profile updates");
        var updates = MapSegmentsToUpdates(idocElement, context);
        TraceMappingComplete(context, updates);

        var requestPayload = MovuJsonSerializer.Serialize(updates);
        var responses = await ExecutePatchesAsync(updates, requestPayload, context, cancellationToken);

        return new MovuUpdateHandlingUnitStorageProfileFlowResult(
            Success: true,
            UpdatedHandlingUnitCount: updates.Count,
            RequestPayload: requestPayload,
            ResponsePayload: MovuJsonSerializer.Serialize(responses),
            ExecutedAtUtc: requestedAt);
    }

    private async Task<List<HandlingUnitStorageProfilePatchResponse>> ExecutePatchesAsync(
        List<HandlingUnitStorageProfilePatchRequest> updates,
        string requestPayload,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        context.AddTrace("Serialized Movu handling unit storage profile updates to JSON", data: new Dictionary<string, string> { ["jsonLength"] = requestPayload.Length.ToString(CultureInfo.InvariantCulture) });

        var responses = new List<HandlingUnitStorageProfilePatchResponse>();
        foreach (var update in updates)
        {
            var patchResponse = await ExecuteSinglePatchAsync(update, context, cancellationToken);
            responses.Add(patchResponse);
        }
        return responses;
    }

    private async Task<HandlingUnitStorageProfilePatchResponse> ExecuteSinglePatchAsync(
        HandlingUnitStorageProfilePatchRequest update,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var patchBody = MovuJsonSerializer.Serialize(update.StorageProfile);
        context.AddTrace("Sending handling unit storage profile patch to Movu outbound API via APIM", data: new Dictionary<string, string> { ["handlingUnitId"] = update.HandlingUnitId });

        try
        {
            var patchResponse = await apiClient.PatchHandlingUnitStorageProfileAsync(update.HandlingUnitId, patchBody, cancellationToken);
            context.AddTrace("Movu handling unit storage profile patch successful", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId,
                ["statusCode"] = ((int)patchResponse.StatusCode).ToString()
            });
            return new HandlingUnitStorageProfilePatchResponse(update.HandlingUnitId, (int)patchResponse.StatusCode, patchResponse.ResponseBody);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Movu handling unit storage profile patch failed for handlingUnitId {HandlingUnitId}", update.HandlingUnitId);
            context.AddTrace("Movu handling unit storage profile patch failed", level: "Error", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId,
                ["error"] = exception.Message
            });
            throw;
        }
    }

    private static void TraceInputReceived(FlowExecutionContext context, XDocument idocDocument) =>
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string> { ["rootElement"] = idocDocument.Root?.Name.LocalName ?? "(unknown)" });

    private static void TraceMappingComplete(FlowExecutionContext context, List<HandlingUnitStorageProfilePatchRequest> updates)
    {
        context.AddTrace("Mapped SAP WMMBXY IDOC to Movu handling unit storage profile updates", data: new Dictionary<string, string> { ["updateCount"] = updates.Count.ToString() });
        if (updates.Count == 0)
            context.AddTrace("No eligible WMMBXY segments found for handling unit storage profile updates.", level: "Warning");
    }

    private static List<HandlingUnitStorageProfilePatchRequest> MapSegmentsToUpdates(XElement idocElement, FlowExecutionContext context)
    {
        var updates = new List<HandlingUnitStorageProfilePatchRequest>();
        foreach (var segment in idocElement.Descendants("E1MBXYI"))
        {
            var postingIndicator = MovuFlowHelper.Normalize(segment.Element("SHKZG")?.Value);
            if (!string.Equals(postingIndicator, "S", StringComparison.OrdinalIgnoreCase)) continue;

            var handlingUnitId = MovuFlowHelper.FirstNonEmpty(
                MovuFlowHelper.Normalize(segment.Element("Z1MBXYI")?.Element("EXIDV")?.Value),
                MovuFlowHelper.Normalize(segment.Element("EXIDV")?.Value));
            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddTrace("Skipped WMMBXY segment with SHKZG='S' because handling unit id was missing (Z1MBXYI-EXIDV).", level: "Warning");
                continue;
            }

            var storageProfile = new Dictionary<string, object> { ["quality"] = MapQuality(MovuFlowHelper.Normalize(segment.Element("INSMK")?.Value)) };
            var bestBefore = ParseBestBeforeUtc(MovuFlowHelper.Normalize(segment.Element("VFDAT")?.Value));
            if (!string.IsNullOrWhiteSpace(bestBefore)) storageProfile["bestBefore"] = bestBefore;
            updates.Add(new HandlingUnitStorageProfilePatchRequest(handlingUnitId, storageProfile));
        }
        return updates;
    }

    private static string MapQuality(string? stockCategory) =>
        string.IsNullOrWhiteSpace(stockCategory) ? "A" : string.Equals(stockCategory, "X", StringComparison.OrdinalIgnoreCase) ? "Q" : stockCategory;

    private static string? ParseBestBeforeUtc(string? sapDate)
    {
        if (string.IsNullOrWhiteSpace(sapDate) || sapDate == "00000000") return null;
        if (!DateTime.TryParseExact(sapDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)) return null;
        var utcDate = new DateTimeOffset(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, TimeSpan.Zero);
        return utcDate.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }

    private static IReadOnlyDictionary<string, string> ExtractTrackedPropertiesFromIdoc(XElement idocElement)
    {
        var controlRecord = idocElement.Element("EDI_DC40") ?? idocElement.Descendants("EDI_DC40").FirstOrDefault();
        var messageType = MovuFlowHelper.Normalize(controlRecord?.Element("MESTYP")?.Value) ?? string.Empty;
        var idocType = MovuFlowHelper.Normalize(controlRecord?.Element("IDOCTYP")?.Value) ?? string.Empty;
        var receiverPartner = MovuFlowHelper.Normalize(controlRecord?.Element("RCVPRN")?.Value) ?? string.Empty;
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = MovuFlowHelper.Normalize(controlRecord?.Element("DOCNUM")?.Value) ?? string.Empty,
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

    private sealed record HandlingUnitStorageProfilePatchRequest(string HandlingUnitId, Dictionary<string, object> StorageProfile);
    private sealed record HandlingUnitStorageProfilePatchResponse(string HandlingUnitId, int StatusCode, string ResponsePayload);
}
