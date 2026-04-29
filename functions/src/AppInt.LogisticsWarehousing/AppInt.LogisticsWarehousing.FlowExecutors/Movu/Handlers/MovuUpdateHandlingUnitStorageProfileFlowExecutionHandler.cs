using System.Globalization;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP WMMBXY IDOC transfer postings to Movu handling unit storage profile updates.
/// </summary>
public sealed class MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler(
    IMovuOutboundApiClient apiClient,
    IBlobStorageGateway blobStorageGateway,
    IOptions<MapperStorageOptions> storageOptions,
    ILogger<MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler> logger)
    : FlowInputHandlerBase<Zwmmbxy01EwmsIdoc, MovuUpdateHandlingUnitStorageProfileFlowResult>
{
    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile;
    public override string DisplayName => "Update Movu Handling Unit Storage Profile";
    public override string Version => "1.0.0";

    public override async Task<MovuUpdateHandlingUnitStorageProfileFlowResult> HandleAsync(Zwmmbxy01EwmsIdoc idoc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;

        context.SetTrackedProperties(ExtractTrackedPropertiesFromIdoc(idoc));
        TraceInputReceived(context);

        context.AddTrace("Mapping SAP WMMBXY IDOC to Movu handling unit storage profile updates");
        var updates = MapSegmentsToUpdates(idoc, context);
        TraceMappingComplete(context, updates);

        var requestPayload = MovuJsonSerializer.Serialize(updates);
        context.StoreArtifact("mappedHandlingUnitStorageProfileUpdates", requestPayload, "application/json");
        var (claimCheckReference, claimCheckFullFilePath) = await MovuFlowHelper.UploadMappedPayloadClaimCheckAsync(
            blobStorageGateway,
            _storageOptions,
            context,
            FlowKey,
            requestedAt,
            requestPayload,
            ".json",
            "application/json",
            "Sending mapped handling unit storage profile payload to blob storage",
            "Mapped handling unit storage profile payload written to blob storage",
            cancellationToken);
        TraceClaimCheckReference(context, claimCheckReference.FileName, claimCheckFullFilePath);
        var responses = await ExecutePatchesAsync(updates, requestPayload, claimCheckReference.FileName, claimCheckFullFilePath, context, cancellationToken);
        var responsePayload = MovuJsonSerializer.Serialize(responses);
        context.StoreArtifact("movuStorageProfilePatchResponses", responsePayload, "application/json");

        return BuildResult(updates, requestedAt);
    }

    private static MovuUpdateHandlingUnitStorageProfileFlowResult BuildResult(List<HandlingUnitStorageProfilePatchRequest> updates, DateTimeOffset requestedAt)
    {
        return new MovuUpdateHandlingUnitStorageProfileFlowResult(
            Success: true,
            UpdatedHandlingUnitCount: updates.Count,
            ExecutedAtUtc: requestedAt);
    }

    private async Task<List<HandlingUnitStorageProfilePatchResponse>> ExecutePatchesAsync(
        List<HandlingUnitStorageProfilePatchRequest> updates,
        string requestPayload,
        string? claimCheckFileName,
        string claimCheckFullFilePath,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        context.AddTrace("Serialized Movu handling unit storage profile updates to JSON", data: new Dictionary<string, string> { ["jsonLength"] = requestPayload.Length.ToString(CultureInfo.InvariantCulture) });

        var responses = new List<HandlingUnitStorageProfilePatchResponse>();
        foreach (var update in updates)
        {
            var patchResponse = await ExecuteSinglePatchAsync(update, claimCheckFileName, claimCheckFullFilePath, context, cancellationToken);
            responses.Add(patchResponse);
        }
        return responses;
    }

    private async Task<HandlingUnitStorageProfilePatchResponse> ExecuteSinglePatchAsync(
        HandlingUnitStorageProfilePatchRequest update,
        string? claimCheckFileName,
        string claimCheckFullFilePath,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var patchBody = MovuJsonSerializer.Serialize(update.StorageProfile);
        var handlingUnitArtifactKey = MovuFlowHelper.GetFileFriendlyFlowKey(update.HandlingUnitId);
        context.StoreArtifact($"movuStorageProfilePatchRequest_{handlingUnitArtifactKey}", patchBody, "application/json");
        context.AddTrace("Sending handling unit storage profile patch to Movu outbound API via APIM", data: new Dictionary<string, string> { ["handlingUnitId"] = update.HandlingUnitId });

        try
        {
            var patchResponse = await apiClient.PatchHandlingUnitStorageProfileAsync(update.HandlingUnitId, patchBody, cancellationToken);
            StoreMovuApiArtifacts(context, patchResponse, handlingUnitArtifactKey);
            context.StoreArtifact($"movuStorageProfilePatchResponse_{handlingUnitArtifactKey}", patchResponse.ResponseBody, "application/json");
            context.AddTrace("Movu handling unit storage profile patch successful", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId,
                ["statusCode"] = ((int)patchResponse.StatusCode).ToString()
            });
            return new HandlingUnitStorageProfilePatchResponse(update.HandlingUnitId, (int)patchResponse.StatusCode, patchResponse.ResponseBody);
        }
        catch (MovuApiRequestException exception)
        {
            StoreMovuApiArtifacts(context, exception.Response, handlingUnitArtifactKey);
            logger.LogError(exception, "Movu handling unit storage profile patch failed for handlingUnitId {HandlingUnitId}", update.HandlingUnitId);
            context.AddTrace("Movu handling unit storage profile patch failed", level: "Error", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId,
                ["error"] = exception.Message
            });
            context.AddTrace("Mapped payload claim-check is available for troubleshooting", level: "Error", data: new Dictionary<string, string>
            {
                ["blobFilePath"] = claimCheckFullFilePath,
                ["blobFileName"] = claimCheckFileName ?? string.Empty
            });
            logger.LogError(
                "Mapped handling unit payload claim-check available for failed patch {HandlingUnitId}: {BlobFilePath}",
                update.HandlingUnitId,
                claimCheckFullFilePath);
            throw;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Movu handling unit storage profile patch failed for handlingUnitId {HandlingUnitId}", update.HandlingUnitId);
            context.AddTrace("Movu handling unit storage profile patch failed", level: "Error", data: new Dictionary<string, string>
            {
                ["handlingUnitId"] = update.HandlingUnitId,
                ["error"] = exception.Message
            });
            context.AddTrace("Mapped payload claim-check is available for troubleshooting", level: "Error", data: new Dictionary<string, string>
            {
                ["blobFilePath"] = claimCheckFullFilePath,
                ["blobFileName"] = claimCheckFileName ?? string.Empty
            });
            logger.LogError(
                "Mapped handling unit payload claim-check available for failed patch {HandlingUnitId}: {BlobFilePath}",
                update.HandlingUnitId,
                claimCheckFullFilePath);
            throw;
        }
    }

    private static void StoreMovuApiArtifacts(FlowExecutionContext context, MovuApiResponse response, string handlingUnitArtifactKey)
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
                $"movuApiRequest_{handlingUnitArtifactKey}_{sequence}",
                JsonSerializer.Serialize(new { sequence, method = exchange.Method, url = exchange.Url, body = exchange.RequestBody }),
                "application/json");
            context.StoreArtifact(
                $"movuApiResponse_{handlingUnitArtifactKey}_{sequence}",
                JsonSerializer.Serialize(new { sequence, statusCode = exchange.StatusCode, reasonPhrase = exchange.ReasonPhrase, body = exchange.ResponseBody }),
                "application/json");
        }
    }

    private void TraceClaimCheckReference(FlowExecutionContext context, string? claimCheckFileName, string claimCheckFullFilePath)
    {
        context.AddTrace("Mapped payload claim-check reference prepared", data: new Dictionary<string, string>
        {
            ["blobFilePath"] = claimCheckFullFilePath,
            ["blobFileName"] = claimCheckFileName ?? string.Empty
        });
        logger.LogInformation("Mapped handling unit payload claim-check reference prepared at {BlobFilePath}", claimCheckFullFilePath);
    }

    private static void TraceInputReceived(FlowExecutionContext context) =>
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string> { ["rootElement"] = "ZWMMBID02" });

    private static void TraceMappingComplete(FlowExecutionContext context, List<HandlingUnitStorageProfilePatchRequest> updates)
    {
        context.AddTrace("Mapped SAP WMMBXY IDOC to Movu handling unit storage profile updates", data: new Dictionary<string, string> { ["updateCount"] = updates.Count.ToString() });
        if (updates.Count == 0)
            context.AddTrace("No eligible WMMBXY segments found for handling unit storage profile updates.", level: "Warning");
    }

    private static List<HandlingUnitStorageProfilePatchRequest> MapSegmentsToUpdates(Zwmmbxy01EwmsIdoc idoc, FlowExecutionContext context)
    {
        var updates = new List<HandlingUnitStorageProfilePatchRequest>();
        foreach (var segment in idoc.Segments ?? [])
        {
            var postingIndicator = MovuFlowHelper.Normalize(segment.Shkzg);
            if (!string.Equals(postingIndicator, "S", StringComparison.OrdinalIgnoreCase)) continue;

            var handlingUnitId = MovuFlowHelper.FirstNonEmpty(
                MovuFlowHelper.Normalize(segment.Z1MbxyI?.ExIdv),
                MovuFlowHelper.Normalize(segment.ExIdv));
            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddTrace("Skipped WMMBXY segment with SHKZG='S' because handling unit id was missing (Z1MBXYI-EXIDV).", level: "Warning");
                continue;
            }

            var storageProfile = new Dictionary<string, object> { ["quality"] = MapQuality(MovuFlowHelper.Normalize(segment.Insmk)) };
            var bestBefore = ParseBestBeforeUtc(MovuFlowHelper.Normalize(segment.VfDat));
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

    private static IReadOnlyDictionary<string, string> ExtractTrackedPropertiesFromIdoc(Zwmmbxy01EwmsIdoc idoc)
    {
        var controlRecord = idoc.ControlRecord;
        var messageType = MovuFlowHelper.Normalize(controlRecord?.MessageType) ?? string.Empty;
        var idocType = MovuFlowHelper.Normalize(controlRecord?.IdocType) ?? string.Empty;
        var receiverPartner = MovuFlowHelper.Normalize(controlRecord?.ReceiverPartner) ?? string.Empty;
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = MovuFlowHelper.Normalize(controlRecord?.DocNum) ?? string.Empty,
            ["BusinessProcessIdType1"] = "messageType",
            ["BusinessProcessId1"] = messageType,
            ["BusinessProcessIdType2"] = "idocType",
            ["BusinessProcessId2"] = idocType,
            ["BusinessProcessIdType3"] = "RCVPRN",
            ["BusinessProcessId3"] = receiverPartner.ToLowerInvariant(),
            ["BusinessProcessIdType4"] = "flowKey",
            ["BusinessProcessId4"] = FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile,
            ["BusinessProcessIdType5"] = "sourceSystem",
            ["BusinessProcessId5"] = "sap"
        };
    }

    private sealed class HandlingUnitStorageProfilePatchRequest
    {
        public HandlingUnitStorageProfilePatchRequest(string handlingUnitId, Dictionary<string, object> storageProfile)
        {
            HandlingUnitId = handlingUnitId;
            StorageProfile = storageProfile;
        }

        public string HandlingUnitId { get; }

        public Dictionary<string, object> StorageProfile { get; }
    }

    private sealed class HandlingUnitStorageProfilePatchResponse(
        string handlingUnitId,
        int statusCode,
        string responsePayload)
    {
        public string HandlingUnitId { get; } = handlingUnitId;

        public int StatusCode { get; } = statusCode;

        public string ResponsePayload { get; } = responsePayload;
    }
}
