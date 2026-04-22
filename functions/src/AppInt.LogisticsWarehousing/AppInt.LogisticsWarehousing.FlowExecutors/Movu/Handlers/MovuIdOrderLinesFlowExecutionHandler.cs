using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Helpers;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Outbound;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP ZWMTOID01_EWMS IDOC to Movu order format and sends it to the Movu outbound API.
/// Based on: movu/la-stdrd/workflows/Artifacts/Maps/DataMapIdOrderLines.xslt
/// </summary>
public sealed class MovuIdOrderLinesFlowExecutionHandler(
    IMovuOutboundApiClient apiClient,
    ILogger<MovuIdOrderLinesFlowExecutionHandler> logger)
    : FlowInputHandlerBase<XDocument, MovuIdOrderLinesFlowResult>
{
    public override string FlowKey => FlowExecutionKeys.MovuIdOrderLines;
    public override string DisplayName => "Map SAP IDOC to Movu Order";
    public override string Version => "1.0.0";

    public override async Task<MovuIdOrderLinesFlowResult> HandleAsync(XDocument idocDocument, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        context.SetTrackedProperties(ExtractTrackedPropertiesFromIdoc(idocDocument));

        TraceInputReceived(context, idocDocument);

        var movuOrder = MapIdocToMovuOrder(idocDocument, context);
        var requestBody = MovuJsonSerializer.Serialize(movuOrder);
        TraceOrderMapped(context, movuOrder, requestBody);

        var upsertResponse = await SendToMovuAsync(movuOrder, requestBody, context, cancellationToken);

        return BuildResult(requestedAt, movuOrder, requestBody, upsertResponse);
    }

    private async Task<MovuApiResponse> SendToMovuAsync(MovuOrder movuOrder, string requestBody, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        context.AddTrace("Sending request to Movu outbound API via APIM");
        try
        {
            var response = await apiClient.UpsertOrderAsync(movuOrder.Id!, requestBody, cancellationToken);
            logger.LogInformation("Movu API call successful with action {UpsertAction}: {StatusCode}", response.Action, response.StatusCode);
            context.AddTrace("Movu API call successful", data: new Dictionary<string, string>
            {
                ["statusCode"] = ((int)response.StatusCode).ToString(),
                ["upsertAction"] = response.Action ?? string.Empty
            });
            return response;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Movu API call failed for order {OrderId}", movuOrder.Id);
            context.AddTrace("Movu API call failed", level: "Error", data: new Dictionary<string, string>
            {
                ["orderId"] = movuOrder.Id ?? string.Empty,
                ["error"] = exception.Message
            });
            throw;
        }
    }

    private static MovuIdOrderLinesFlowResult BuildResult(DateTimeOffset requestedAt, MovuOrder movuOrder, string requestBody, MovuApiResponse upsertResponse) =>
        new(
            Success: true,
            MovuOrderId: movuOrder.Id,
            OrderLineCount: movuOrder.OrderLines?.Count ?? 0,
            RequestPayload: requestBody,
            ResponsePayload: upsertResponse.ResponseBody,
            ExecutedAtUtc: requestedAt);

    private static void TraceInputReceived(FlowExecutionContext context, XDocument idocDocument)
    {
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string> { ["rootElement"] = idocDocument.Root?.Name.LocalName ?? "(unknown)" });
    }

    private void TraceOrderMapped(FlowExecutionContext context, MovuOrder movuOrder, string requestBody)
    {
        logger.LogInformation("Mapped to Movu order JSON with {LineCount} order lines", movuOrder.OrderLines?.Count ?? 0);
        context.AddTrace("Mapping SAP IDOC to Movu order format");
        context.AddTrace("Serialized Movu order to JSON", data: new Dictionary<string, string> { ["jsonLength"] = requestBody.Length.ToString() });
    }

    private static IReadOnlyDictionary<string, string> ExtractTrackedPropertiesFromIdoc(XDocument idocDocument)
    {
        var idocElement = GetIdocElement(idocDocument);
        var controlRecord = idocElement?.Element("EDI_DC40");
        var messageType = MovuFlowHelper.Normalize(controlRecord?.Element("MESTYP")?.Value) ?? string.Empty;
        var receiverPort = MovuFlowHelper.Normalize(controlRecord?.Element("RCVPOR")?.Value) ?? string.Empty;
        var idocType = MovuFlowHelper.Normalize(controlRecord?.Element("IDOCTYP")?.Value) ?? string.Empty;
        var receiverPartner = MovuFlowHelper.Normalize(controlRecord?.Element("RCVPRN")?.Value) ?? string.Empty;
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = MovuFlowHelper.Normalize(controlRecord?.Element("DOCNUM")?.Value) ?? string.Empty,
            ["BusinessProcessIdType1"] = "messageType",
            ["BusinessProcessId1"] = messageType,
            ["BusinessProcessIdType2"] = "receiverPort",
            ["BusinessProcessId2"] = receiverPort,
            ["BusinessProcessIdType3"] = "idocType",
            ["BusinessProcessId3"] = idocType,
            ["BusinessProcessIdType4"] = "RCVPRN",
            ["BusinessProcessId4"] = receiverPartner.ToLowerInvariant()
        };
    }

    private static XElement? GetIdocElement(XDocument idocDocument)
    {
        var root = idocDocument.Root;
        if (root is null) return null;
        return root.Name.LocalName == "ZWMTOID01_EWMS" ? root.Element("IDOC") : root;
    }

    private MovuOrder MapIdocToMovuOrder(XDocument idocDocument, FlowExecutionContext context)
    {
        var idocElement = GetIdocElement(idocDocument);
        if (idocElement == null) throw new InvalidOperationException("Could not find IDOC element in XML");

        var hdr = idocElement.Element("E1LTORH") ?? throw new InvalidOperationException("Could not find E1LTORH element in IDOC");
        var lines = hdr.Elements("E1LTORI").ToList();
        logger.LogInformation("Found {Count} order lines in IDOC", lines.Count);

        var orderId = BuildOrderId(hdr);
        var orderType = DetermineOrderType(hdr);
        var dueValue = ParseDueDate(hdr.Element("PLDAT")?.Value, hdr.Element("PZEIT")?.Value);
        var orderLineCount = CalculateOrderLineCount(lines);
        var terminalValue = ResolveTerminal(hdr);
        var priority = ResolvePriority(hdr, dueValue, orderId);
        var gateHdr = MovuFlowHelper.Normalize(hdr.Element("LGTOR")?.Value);
        var tanum = MovuFlowHelper.Normalize(hdr.Element("TANUM")?.Value);
        var mappedLines = lines.Select((line, index) => MapOrderLine(line, tanum, orderType, gateHdr, index)).ToList();

        context.AddTrace("Mapped IDOC to Movu order", data: new Dictionary<string, string>
        {
            ["orderId"] = orderId ?? "(null)",
            ["orderType"] = orderType,
            ["lineCount"] = mappedLines.Count.ToString()
        });

        return new MovuOrder
        {
            Terminal = terminalValue,
            TypeId = null,
            Released = true,
            Priority = priority,
            OrderLineCount = orderLineCount,
            Open = true,
            Barcode = null,
            CustomProperties = new Dictionary<string, string> { ["sourceapp"] = "SAP" },
            StorageProfile = null,
            Id = orderId,
            Type = orderType,
            Due = dueValue,
            OrderDemands = null,
            OrderLines = mappedLines
        };
    }

    private static string? BuildOrderId(XElement header)
    {
        var bety = MovuFlowHelper.Normalize(header.Element("BETYP")?.Value);
        var lznu = MovuFlowHelper.Normalize(header.Element("LZNUM")?.Value);
        return !string.IsNullOrEmpty(bety) && !string.IsNullOrEmpty(lznu) ? $"{bety}-{lznu}" : null;
    }

    private static string DetermineOrderType(XElement header)
    {
        var bety = MovuFlowHelper.Normalize(header.Element("BETYP")?.Value);
        return string.Equals(bety, "O", StringComparison.OrdinalIgnoreCase) ? "Out" : "In";
    }

    private static int CalculateOrderLineCount(List<XElement> lines)
    {
        var palSum = lines.Sum(l =>
        {
            var palCount = l.Element("Z1LTORI")?.Element("PAL_COUNT")?.Value;
            return !string.IsNullOrEmpty(palCount) && double.TryParse(palCount, out var pc) ? pc : 0;
        });
        return palSum > 0 ? (int)palSum : lines.Count;
    }

    private static string? ResolveTerminal(XElement header)
    {
        var refnr = MovuFlowHelper.Normalize(header.Element("REFNR")?.Value);
        var lznu = MovuFlowHelper.Normalize(header.Element("LZNUM")?.Value);
        return !string.IsNullOrEmpty(refnr) ? refnr : lznu;
    }

    private int? ResolvePriority(XElement header, string? dueValue, string? orderId)
    {
        var priorityValue = header.Element("TAPRI")?.Value;
        if (string.IsNullOrEmpty(priorityValue) || !int.TryParse(priorityValue, out var p)) return null;
        if (!string.IsNullOrEmpty(dueValue)) return p;

        logger.LogWarning("Skipping priority '{Priority}' because due date is missing for order '{OrderId}'", p, orderId);
        return null;
    }

    private MovuOrderLine MapOrderLine(XElement line, string? tanum, string orderType, string? gateHdr, int index)
    {
        var toId = $"TO-{tanum}";
        var len = GetAttributeValue(line, "PALLET_LENGTH_CM");
        var wid = GetAttributeValue(line, "PALLET_WIDTH_CM");
        var hei = GetAttributeValue(line, "PALLET_HEIGHT_CM");
        var huId = ResolveHandlingUnitId(line, orderType);
        var gateValue = MovuFlowHelper.FirstNonEmpty(gateHdr, MovuFlowHelper.Normalize(line.Element("LGTOR")?.Value));
        var storageProfile = ResolveStorageProfile(line, orderType, len, wid, hei);

        return new MovuOrderLine
        {
            Id = toId,
            Slot = null,
            HandlingUnitId = huId,
            Gate = gateValue,
            CarrierId = null,
            Carriers = new List<object>(),
            Barcodes = new List<object>(),
            StorageProfile = storageProfile,
            CustomProperties = null
        };
    }

    private static string? ResolveHandlingUnitId(XElement line, string orderType)
    {
        if (orderType == "Out")
        {
            var vlenr = MovuFlowHelper.Normalize(line.Element("VLENR")?.Value);
            return !string.IsNullOrEmpty(vlenr) ? vlenr : null;
        }
        var nlenr = MovuFlowHelper.Normalize(line.Element("NLENR")?.Value);
        return !string.IsNullOrEmpty(nlenr) ? nlenr : null;
    }

    private MovuStorageProfile? ResolveStorageProfile(XElement line, string orderType, string? len, string? wid, string? hei)
    {
        var vlenrForStorage = MovuFlowHelper.Normalize(line.Element("VLENR")?.Value);
        if (orderType == "Out" && !string.IsNullOrEmpty(vlenrForStorage)) return null;
        return BuildStorageProfile(line, len, wid, hei);
    }

    private MovuStorageProfile BuildStorageProfile(XElement line, string? len, string? wid, string? hei)
    {
        var matnr = RegexReplace(MovuFlowHelper.Normalize(line.Element("MATNR")?.Value) ?? "", "^0+", "");
        var altme = MovuFlowHelper.Normalize(line.Element("Z1LTORI")?.Element("ALTME")?.Value);
        var charg = MovuFlowHelper.Normalize(line.Element("CHARG")?.Value);
        var stockId = $"{matnr}-{altme}-{charg}";
        var categories = line.Elements("Z1MOVU_STCAT")
            .Where(z => !string.IsNullOrEmpty(MovuFlowHelper.Normalize(z.Element("MOV_STCAT")?.Value)))
            .Select(z => MovuFlowHelper.Normalize(z.Element("MOV_STCAT")?.Value)!)
            .ToList();
        var bestq = MovuFlowHelper.Normalize(line.Element("BESTQ")?.Value);
        var quality = string.IsNullOrEmpty(bestq) ? "A" : bestq;
        var vsola = MovuFlowHelper.Normalize(line.Element("Z1LTORI")?.Element("VSOLA")?.Value);
        var quantity = NumericParsingHelper.ParseNullableIntInvariant(vsola);
        if (!string.IsNullOrEmpty(vsola) && quantity is null)
            logger.LogWarning("Skipping non-integer VSOLA value '{Vsola}' for Movu storageProfile.quantity", vsola);
        var crtyp = MovuFlowHelper.Normalize(line.Element("Z1MOVU_STCAT")?.Element("MOV_CRTYP")?.Value);
        var dimensions = BuildDimensions(line, len, wid, hei);
        var bestBefore = ParseBestBefore(line);
        var cprop = MovuFlowHelper.Normalize(line.Element("Z1MOVU_STCAT")?.Element("MOV_CPROP")?.Value);
        Dictionary<string, string>? customProps = !string.IsNullOrEmpty(cprop) ? new Dictionary<string, string> { ["MOV_CPROP"] = cprop } : null;

        return new MovuStorageProfile
        {
            StockId = stockId,
            Categories = categories,
            Quality = quality,
            Quantity = quantity,
            CarrierType = crtyp,
            Dimensions = dimensions,
            BestBefore = bestBefore,
            Partial = false,
            CustomProperties = customProps
        };
    }

    private MovuDimensions BuildDimensions(XElement line, string? len, string? wid, string? hei)
    {
        var dimensions = new MovuDimensions
        {
            Length = ParseDouble(len),
            Width = ParseDouble(wid),
            Height = ParseDouble(hei),
            Weight = null
        };
        var brgew = MovuFlowHelper.Normalize(line.Element("Z1LTORI")?.Element("BRGEW")?.Value);
        if (!string.IsNullOrEmpty(brgew) && double.TryParse(brgew, out var weight))
            dimensions.Weight = weight;
        return dimensions;
    }

    private static double? ParseDouble(string? value) =>
        !string.IsNullOrEmpty(value) && double.TryParse(value, out var parsed) ? parsed : null;

    private static DateTimeOffset? ParseBestBefore(XElement line)
    {
        var vfdat = MovuFlowHelper.Normalize(line.Element("VFDAT")?.Value);
        if (string.IsNullOrEmpty(vfdat) || vfdat == "00000000" || vfdat.Length != 8) return null;
        if (DateTime.TryParseExact(vfdat, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var bd))
            return new DateTimeOffset(bd, TimeSpan.Zero);
        return null;
    }

    private string? GetAttributeValue(XElement line, string attributeName) =>
        line.Elements("ZMATMAS_CLAF").FirstOrDefault(z => MovuFlowHelper.Normalize(z.Element("ATNAM")?.Value) == attributeName)?.Element("AUSP1")?.Value;

    private string? ParseDueDate(string? pldat, string? pzeit)
    {
        if (string.IsNullOrEmpty(pldat) || pldat == "00000000" || pldat.Length != 8) return null;
        var year = pldat.Substring(0, 4); var month = pldat.Substring(4, 2); var day = pldat.Substring(6, 2);
        var time = !string.IsNullOrEmpty(pzeit) ? pzeit.PadLeft(6, '0') : "000000";
        var hour = time.Substring(0, 2); var minute = time.Substring(2, 2); var second = time.Substring(4, 2);
        return $"{year}-{month}-{day}T{hour}:{minute}:{second}Z";
    }

    private static string RegexReplace(string input, string pattern, string replacement) =>
        System.Text.RegularExpressions.Regex.Replace(input, pattern, replacement);
}
