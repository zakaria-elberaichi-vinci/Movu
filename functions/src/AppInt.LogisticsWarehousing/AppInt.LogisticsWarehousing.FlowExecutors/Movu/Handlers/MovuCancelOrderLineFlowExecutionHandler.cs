using System.Text;
using System.Xml.Serialization;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Outbound;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP WMCAID01 IDOC to a Movu order line cancellation call.
/// </summary>
public sealed class MovuCancelOrderLineFlowExecutionHandler : FlowInputHandlerBase<WmcaId01Idoc, MovuCancelOrderLineFlowResult>
{
    private const string SourceRootElementName = "ZWMCATO_EWMS";

    private readonly IMovuOutboundOrderCancellationService _movuOutboundOrderCancellationService;
    private readonly ILogger<MovuCancelOrderLineFlowExecutionHandler> _logger;

    public MovuCancelOrderLineFlowExecutionHandler(
        IMovuOutboundOrderCancellationService movuOutboundOrderCancellationService,
        ILogger<MovuCancelOrderLineFlowExecutionHandler> logger)
    {
        _movuOutboundOrderCancellationService = movuOutboundOrderCancellationService;
        _logger = logger;
    }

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
        TraceSerialization(context, cancellationRequest, requestPayload);

        MovuOutboundOrderCancellationResponse cancellationResponse;
        try
        {
            TraceCancellationRequestSent(context);
            cancellationResponse = await _movuOutboundOrderCancellationService.CancelOrderLineAsync(cancellationRequest.OrderId, cancellationRequest.OrderLineId, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            TraceCancellationFailure(context, cancellationRequest, exception);
            throw;
        }

        TraceCancellationSuccess(context, cancellationRequest, cancellationResponse);

        return new MovuCancelOrderLineFlowResult(
            Success: true,
            OrderId: cancellationRequest.OrderId,
            OrderLineId: cancellationRequest.OrderLineId,
            RequestPayload: requestPayload,
            ResponsePayload: cancellationResponse.ResponseBody,
            ExecutedAtUtc: requestedAt);
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(
        WmcaId01Idoc idoc,
        string? orderId = null,
        string? orderLineId = null)
    {
        var controlRecord = idoc.ControlRecord;
        var messageType = Normalize(controlRecord?.MessageType) ?? string.Empty;
        var idocType = Normalize(controlRecord?.IdocType) ?? string.Empty;
        var receiverPartner = Normalize(controlRecord?.ReceiverPartner) ?? string.Empty;

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = Normalize(controlRecord?.DocNum) ?? string.Empty,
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
            ["flowKey"] = FlowExecutionKeys.MovuCancelOrderLine,
            ["orderId"] = orderId ?? string.Empty,
            ["orderLineId"] = orderLineId ?? string.Empty
        };
    }

    private static CancellationRequest BuildCancellationRequest(WmcaId01Idoc idoc)
    {
        var header = idoc.Header
            ?? throw new InvalidOperationException("Could not find E1LTCAH element in IDOC");

        var orderId = RequireNormalized(header.CName, "Could not map cancellation order id from E1LTCAH/CNAME.");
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
        _logger.LogInformation(
            "Mapped SAP cancellation IDOC to Movu cancel request for order {OrderId}, orderLine {OrderLineId}",
            request.OrderId,
            request.OrderLineId);
    }

    private void TraceSerialization(FlowExecutionContext context, CancellationRequest request, string requestPayload)
    {
        context.AddTrace("Serialized SAP cancellation IDOC to XML", data: new Dictionary<string, string> { ["xmlLength"] = requestPayload.Length.ToString() });
        _logger.LogInformation(
            "Serialized SAP cancellation IDOC to XML for order {OrderId}, orderLine {OrderLineId} with length {Length}",
            request.OrderId,
            request.OrderLineId,
            requestPayload.Length);
    }

    private static void TraceCancellationRequestSent(FlowExecutionContext context)
    {
        context.AddTrace("Sending cancellation request to Movu outbound API via APIM");
    }

    private void TraceCancellationFailure(FlowExecutionContext context, CancellationRequest request, HttpRequestException exception)
    {
        _logger.LogError(exception, "Movu cancellation API call failed for order {OrderId}, orderLine {OrderLineId}", request.OrderId, request.OrderLineId);
        context.AddTrace("Movu cancellation API call failed", level: "Error", data: new Dictionary<string, string> { ["orderId"] = request.OrderId, ["orderLineId"] = request.OrderLineId, ["error"] = exception.Message });
    }

    private void TraceCancellationSuccess(FlowExecutionContext context, CancellationRequest request, MovuOutboundOrderCancellationResponse cancellationResponse)
    {
        context.AddTrace("Movu cancellation API call successful", data: new Dictionary<string, string> { ["statusCode"] = ((int)cancellationResponse.StatusCode).ToString() });
        _logger.LogInformation("Movu cancellation API call succeeded for order {OrderId}, orderLine {OrderLineId} with status {StatusCode}", request.OrderId, request.OrderLineId, (int)cancellationResponse.StatusCode);
    }

    private static string RequireNormalized(string? value, string errorMessage)
    {
        return Normalize(value) ?? throw new InvalidOperationException(errorMessage);
    }

    private sealed record CancellationRequest(string OrderId, string OrderLineId);

    private static string SerializeToXml(WmcaId01Idoc idoc)
    {
        using var stringWriter = new StringWriter();
        using var xmlWriter = new System.Xml.XmlTextWriter(stringWriter)
        {
            Formatting = System.Xml.Formatting.Indented
        };
        var serializer = new XmlSerializer(typeof(WmcaId01Idoc));
        serializer.Serialize(xmlWriter, idoc);
        return stringWriter.ToString();
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
