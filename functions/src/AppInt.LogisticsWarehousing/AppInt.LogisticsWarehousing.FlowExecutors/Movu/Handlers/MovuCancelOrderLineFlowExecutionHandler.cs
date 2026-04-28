using System.Xml.Serialization;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP WMCAID01 IDOC to a Movu order line cancellation call.
/// </summary>
public sealed class MovuCancelOrderLineFlowExecutionHandler(
    IMovuOutboundApiClient apiClient,
    IBlobStorageGateway blobStorageGateway,
    IOptions<MapperStorageOptions> storageOptions,
    ILogger<MovuCancelOrderLineFlowExecutionHandler> logger)
    : FlowInputHandlerBase<WmcaId01Idoc, MovuCancelOrderLineFlowResult>
{
    private const string SourceRootElementName = "WMCAID01";
    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuCancelOrderLine;
    public override string DisplayName => "Cancel Movu Order Line";
    public override string Version => "1.0.0";

    public override async Task<MovuCancelOrderLineFlowResult> HandleAsync(
        WmcaId01Idoc idoc,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        context.SetTrackedProperties(BuildTrackedProperties(idoc));
        TraceSourceReceived(context);

        var cancellationRequest = BuildCancellationRequest(idoc);
        context.SetTrackedProperties(BuildTrackedProperties(idoc, cancellationRequest.OrderId, cancellationRequest.OrderLineId));
        TraceCancellationRequestMapped(context, cancellationRequest);

        var requestPayload = SerializeToXml(idoc);
        context.StoreArtifact("mappedCancelOrderLineXml", requestPayload, "application/xml");
        TraceSerialization(context, cancellationRequest, requestPayload);
        var (claimCheckReference, claimCheckFullFilePath) = await MovuFlowHelper.UploadMappedPayloadClaimCheckAsync(
            blobStorageGateway,
            _storageOptions,
            context,
            FlowKey,
            requestedAt,
            requestPayload,
            MovuFlowHelper.ClaimCheckFileExtension,
            "application/xml",
            "Sending mapped cancellation payload to blob storage",
            "Mapped cancellation payload written to blob storage",
            cancellationToken);
        TraceClaimCheckReference(context, claimCheckReference.FileName, claimCheckFullFilePath);

        var cancellationResponse = await SendCancellationAsync(
            cancellationRequest,
            claimCheckReference.FileName,
            claimCheckFullFilePath,
            context,
            cancellationToken);
        StoreMovuApiArtifacts(context, cancellationResponse);
        context.StoreArtifact("movuCancelOrderLineResponse", cancellationResponse.ResponseBody, "application/json");
        TraceCancellationSuccess(context, cancellationRequest, cancellationResponse);

        return BuildResult(cancellationRequest, requestedAt);
    }

    private static MovuCancelOrderLineFlowResult BuildResult(CancellationRequest cancellationRequest, DateTimeOffset requestedAt)
    {
        return new MovuCancelOrderLineFlowResult(
            Success: true,
            OrderId: cancellationRequest.OrderId,
            OrderLineId: cancellationRequest.OrderLineId,
            ExecutedAtUtc: requestedAt);
    }

    private async Task<MovuApiResponse> SendCancellationAsync(
        CancellationRequest request,
        string? claimCheckFileName,
        string claimCheckFullFilePath,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        TraceCancellationRequestSent(context);
        try
        {
            return await apiClient.CancelOrderLineAsync(request.OrderId, request.OrderLineId, cancellationToken);
        }
        catch (MovuApiRequestException exception)
        {
            StoreMovuApiArtifacts(context, exception.Response);
            TraceCancellationFailure(context, request, claimCheckFileName, claimCheckFullFilePath, exception);
            throw;
        }
        catch (HttpRequestException exception)
        {
            TraceCancellationFailure(context, request, claimCheckFileName, claimCheckFullFilePath, exception);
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

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(
        WmcaId01Idoc idoc,
        string? orderId = null,
        string? orderLineId = null)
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
            ["BusinessProcessId4"] = FlowExecutionKeys.MovuCancelOrderLine,
            ["BusinessProcessIdType5"] = "orderId",
            ["BusinessProcessId5"] = orderId ?? string.Empty,
            ["BusinessProcessIdType6"] = "orderLineId",
            ["BusinessProcessId6"] = orderLineId ?? string.Empty,
            ["BusinessProcessIdType7"] = "sourceSystem",
            ["BusinessProcessId7"] = "sap"
        };
    }

    private static CancellationRequest BuildCancellationRequest(WmcaId01Idoc idoc)
    {
        var header = idoc.Header
            ?? throw new InvalidOperationException("Could not find E1LTCAH element in IDOC");

        var orderId = RequireNormalized(header.Solex, "Could not map cancellation order id from E1LTCAH/SOLEX.");
        var transferOrderNumber = RequireNormalized(header.TaNum, "Could not map cancellation order line id from E1LTCAH/TANUM.");

        // Movu expects transfer orders prefixed with `TO-`, so we normalize that here.
        return new CancellationRequest(orderId, $"TO-{transferOrderNumber}");
    }

    private static void TraceSourceReceived(FlowExecutionContext context)
    {
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string> { ["rootElement"] = SourceRootElementName });
    }

    private void TraceCancellationRequestMapped(FlowExecutionContext context, CancellationRequest request)
    {
        context.AddTrace("Mapped SAP cancellation IDOC to Movu cancel request", data: new Dictionary<string, string> { ["orderId"] = request.OrderId, ["orderLineId"] = request.OrderLineId });
        logger.LogInformation(
            "Mapped SAP cancellation IDOC to Movu cancel request for order {OrderId}, orderLine {OrderLineId}",
            request.OrderId,
            request.OrderLineId);
    }

    private void TraceSerialization(FlowExecutionContext context, CancellationRequest request, string requestPayload)
    {
        context.AddTrace("Serialized SAP cancellation IDOC to XML", data: new Dictionary<string, string> { ["xmlLength"] = requestPayload.Length.ToString() });
        logger.LogInformation(
            "Serialized SAP cancellation IDOC to XML for order {OrderId}, orderLine {OrderLineId} with length {Length}",
            request.OrderId,
            request.OrderLineId,
            requestPayload.Length);
    }

    private static void TraceCancellationRequestSent(FlowExecutionContext context)
    {
        context.AddTrace("Sending cancellation request to Movu outbound API via APIM");
    }

    private void TraceCancellationFailure(
        FlowExecutionContext context,
        CancellationRequest request,
        string? claimCheckFileName,
        string claimCheckFullFilePath,
        HttpRequestException exception)
    {
        logger.LogError(exception, "Movu cancellation API call failed for order {OrderId}, orderLine {OrderLineId}", request.OrderId, request.OrderLineId);
        context.AddTrace("Movu cancellation API call failed", level: "Error", data: new Dictionary<string, string> { ["orderId"] = request.OrderId, ["orderLineId"] = request.OrderLineId, ["error"] = exception.Message });
        context.AddTrace("Mapped payload claim-check is available for troubleshooting", level: "Error", data: new Dictionary<string, string>
        {
            ["blobFilePath"] = claimCheckFullFilePath,
            ["blobFileName"] = claimCheckFileName ?? string.Empty
        });
        logger.LogError(
            "Mapped cancellation payload claim-check available for failed order {OrderId}, orderLine {OrderLineId}: {BlobFilePath}",
            request.OrderId,
            request.OrderLineId,
            claimCheckFullFilePath);
    }

    private void TraceCancellationSuccess(FlowExecutionContext context, CancellationRequest request, MovuApiResponse cancellationResponse)
    {
        context.AddTrace("Movu cancellation API call successful", data: new Dictionary<string, string> { ["statusCode"] = ((int)cancellationResponse.StatusCode).ToString() });
        logger.LogInformation("Movu cancellation API call succeeded for order {OrderId}, orderLine {OrderLineId} with status {StatusCode}", request.OrderId, request.OrderLineId, (int)cancellationResponse.StatusCode);
    }

    private void TraceClaimCheckReference(FlowExecutionContext context, string? claimCheckFileName, string claimCheckFullFilePath)
    {
        context.AddTrace("Mapped payload claim-check reference prepared", data: new Dictionary<string, string>
        {
            ["blobFilePath"] = claimCheckFullFilePath,
            ["blobFileName"] = claimCheckFileName ?? string.Empty
        });
        logger.LogInformation("Mapped cancellation payload claim-check reference prepared at {BlobFilePath}", claimCheckFullFilePath);
    }

    private static string RequireNormalized(string? value, string errorMessage)
    {
        return MovuFlowHelper.Normalize(value) ?? throw new InvalidOperationException(errorMessage);
    }

    private sealed record CancellationRequest(string OrderId, string OrderLineId);

    private static string SerializeToXml(WmcaId01Idoc idoc)
    {
        using var stringWriter = new StringWriter();
        using var xmlWriter = System.Xml.XmlWriter.Create(stringWriter, new System.Xml.XmlWriterSettings
        {
            Indent = true
        });
        var serializer = new XmlSerializer(typeof(WmcaId01Idoc));
        serializer.Serialize(xmlWriter, idoc);
        return stringWriter.ToString();
    }
}
