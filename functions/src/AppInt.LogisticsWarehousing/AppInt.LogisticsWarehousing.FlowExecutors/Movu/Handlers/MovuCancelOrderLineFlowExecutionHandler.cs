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
        context.SetTrackedProperties(ExtractTrackedProperties(idoc));
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string>
        {
            ["rootElement"] = "ZWMCATO_EWMS"
        });

        var header = idoc.Header
            ?? throw new InvalidOperationException("Could not find E1LTCAH element in IDOC");

        var orderId = Normalize(header.CName);
        if (string.IsNullOrWhiteSpace(orderId))
        {
            throw new InvalidOperationException("Could not map cancellation order id from E1LTCAH/CNAME.");
        }

        var transferOrderNumber = Normalize(header.TaNum);
        if (string.IsNullOrWhiteSpace(transferOrderNumber))
        {
            throw new InvalidOperationException("Could not map cancellation order line id from E1LTCAH/TANUM.");
        }

        var orderLineId = $"TO-{transferOrderNumber}";
        context.SetTrackedProperties(ExtractTrackedProperties(idoc, orderId, orderLineId));

        context.AddTrace("Mapped SAP cancellation IDOC to Movu cancel request", data: new Dictionary<string, string>
        {
            ["orderId"] = orderId,
            ["orderLineId"] = orderLineId
        });

        _logger.LogInformation(
            "Mapped SAP cancellation IDOC to Movu cancel request for order {OrderId}, orderLine {OrderLineId}",
            orderId,
            orderLineId);

        var requestPayload = SerializeToXml(idoc);
        context.AddTrace(
            "Serialized SAP cancellation IDOC to XML",
            data: new Dictionary<string, string>
            {
                ["xmlLength"] = requestPayload.Length.ToString()
            });

        _logger.LogInformation(
            "Serialized SAP cancellation IDOC to XML for order {OrderId}, orderLine {OrderLineId} with length {Length}",
            orderId,
            orderLineId,
            requestPayload.Length);

        MovuOutboundOrderCancellationResponse cancellationResponse;
        try
        {
            context.AddTrace("Sending cancellation request to Movu outbound API via APIM");
            cancellationResponse = await _movuOutboundOrderCancellationService.CancelOrderLineAsync(
                orderId,
                orderLineId,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                exception,
                "Movu cancellation API call failed for order {OrderId}, orderLine {OrderLineId}",
                orderId,
                orderLineId);

            context.AddTrace(
                "Movu cancellation API call failed",
                level: "Error",
                data: new Dictionary<string, string>
                {
                    ["orderId"] = orderId,
                    ["orderLineId"] = orderLineId,
                    ["error"] = exception.Message
                });
            throw;
        }

        context.AddTrace(
            "Movu cancellation API call successful",
            data: new Dictionary<string, string>
            {
                ["statusCode"] = ((int)cancellationResponse.StatusCode).ToString()
            });

        _logger.LogInformation(
            "Movu cancellation API call succeeded for order {OrderId}, orderLine {OrderLineId} with status {StatusCode}",
            orderId,
            orderLineId,
            (int)cancellationResponse.StatusCode);

        return new MovuCancelOrderLineFlowResult(
            Success: true,
            OrderId: orderId,
            OrderLineId: orderLineId,
            RequestPayload: requestPayload,
            ResponsePayload: cancellationResponse.ResponseBody,
            ExecutedAtUtc: requestedAt);
    }

    private static IReadOnlyDictionary<string, string> ExtractTrackedProperties(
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
