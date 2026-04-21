using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Outbound;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu;

/// <summary>
/// Flow execution handler that maps SAP WMCAID01 IDOC to a Movu order line cancellation call.
/// </summary>
public sealed class MovuCancelOrderLineFlowExecutionHandler : FlowInputHandlerBase<XDocument, MovuCancelOrderLineFlowResult>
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

        var header = idocElement.Element("E1LTCAH")
            ?? throw new InvalidOperationException("Could not find E1LTCAH element in IDOC");

        var orderId = Normalize(header.Element("CNAME")?.Value);
        if (string.IsNullOrWhiteSpace(orderId))
        {
            throw new InvalidOperationException("Could not map cancellation order id from E1LTCAH/CNAME.");
        }

        var transferOrderNumber = Normalize(header.Element("TANUM")?.Value);
        if (string.IsNullOrWhiteSpace(transferOrderNumber))
        {
            throw new InvalidOperationException("Could not map cancellation order line id from E1LTCAH/TANUM.");
        }

        var orderLineId = $"TO-{transferOrderNumber}";
        context.SetTrackedProperties(ExtractTrackedPropertiesFromIdoc(idocElement, orderId, orderLineId));

        context.AddTrace("Mapped SAP cancellation IDOC to Movu cancel request", data: new Dictionary<string, string>
        {
            ["orderId"] = orderId,
            ["orderLineId"] = orderLineId
        });

        _logger.LogInformation(
            "Mapped SAP cancellation IDOC to Movu cancel request for order {OrderId}, orderLine {OrderLineId}",
            orderId,
            orderLineId);

        var requestPayload = idocDocument.ToString(SaveOptions.DisableFormatting);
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

    private static IReadOnlyDictionary<string, string> ExtractTrackedPropertiesFromIdoc(
        XElement idocElement,
        string? orderId = null,
        string? orderLineId = null)
    {
        var controlRecord = idocElement.Element("EDI_DC40");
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

        return root.Element("IDOC");
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
