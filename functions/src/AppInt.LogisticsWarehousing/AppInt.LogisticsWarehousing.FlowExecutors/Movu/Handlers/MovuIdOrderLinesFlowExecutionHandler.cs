using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Helpers;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Outbound;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

/// <summary>
/// Flow execution handler that maps SAP ZWMTOID01_EWMS IDOC to Movu order format
/// and sends it to the Movu outbound API.
/// Based on: movu/la-stdrd/workflows/Artifacts/Maps/DataMapIdOrderLines.xslt
/// </summary>
public sealed class MovuIdOrderLinesFlowExecutionHandler : FlowInputHandlerBase<XDocument, MovuIdOrderLinesFlowResult>
{
    public override string FlowKey => FlowExecutionKeys.MovuIdOrderLines;
    public override string DisplayName => "Map SAP IDOC to Movu Order";
    public override string Version => "1.0.0";

    private readonly IMovuOutboundOrderUpsertService _movuOutboundOrderUpsertService;
    private readonly ILogger<MovuIdOrderLinesFlowExecutionHandler> _logger;

    public MovuIdOrderLinesFlowExecutionHandler(
        IMovuOutboundOrderUpsertService movuOutboundOrderUpsertService,
        ILogger<MovuIdOrderLinesFlowExecutionHandler> logger)
    {
        _movuOutboundOrderUpsertService = movuOutboundOrderUpsertService;
        _logger = logger;
    }

    public override async Task<MovuIdOrderLinesFlowResult> HandleAsync(
        XDocument idocDocument,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        context.SetTrackedProperties(ExtractTrackedPropertiesFromIdoc(idocDocument));

        // 1. Log input
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string>
        {
            ["rootElement"] = idocDocument.Root?.Name.LocalName ?? "(unknown)"
        });

        _logger.LogInformation("Processing SAP IDOC with root element: {RootElement}",
            idocDocument.Root?.Name.LocalName ?? "(unknown)");

        // 2. Map SAP IDOC to Movu order format (replicating XSLT logic)
        context.AddTrace("Mapping SAP IDOC to Movu order format");
        var movuOrder = MapIdocToMovuOrder(idocDocument, context);

        // 3. Serialize to JSON
        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true
        };
        var requestBody = JsonSerializer.Serialize(movuOrder, jsonOptions);

        _logger.LogInformation("Mapped to Movu order JSON with {LineCount} order lines",
            movuOrder.OrderLines?.Count ?? 0);
        context.AddTrace("Serialized Movu order to JSON",
            data: new Dictionary<string, string> { ["jsonLength"] = requestBody.Length.ToString() });

        // 4. Send to Movu outbound API via APIM
        context.AddTrace("Sending request to Movu outbound API via APIM");
        MovuOutboundOrderUpsertResponse upsertResponse;
        try
        {
            upsertResponse = await _movuOutboundOrderUpsertService.UpsertOrderAsync(
                movuOrder.Id,
                requestBody,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Movu API call failed for order {OrderId}", movuOrder.Id);
            context.AddTrace("Movu API call failed",
                level: "Error",
                data: new Dictionary<string, string>
                {
                    ["orderId"] = movuOrder.Id ?? string.Empty,
                    ["error"] = exception.Message
                });
            throw;
        }

        _logger.LogInformation(
            "Movu API call successful with action {UpsertAction}: {StatusCode}",
            upsertResponse.UpsertAction,
            upsertResponse.StatusCode);
        context.AddTrace("Movu API call successful",
            data: new Dictionary<string, string>
            {
                ["statusCode"] = ((int)upsertResponse.StatusCode).ToString(),
                ["upsertAction"] = upsertResponse.UpsertAction
            });

        // 5. Return result
        return new MovuIdOrderLinesFlowResult(
            Success: true,
            MovuOrderId: movuOrder.Id,
            OrderLineCount: movuOrder.OrderLines?.Count ?? 0,
            RequestPayload: requestBody,
            ResponsePayload: upsertResponse.ResponseBody,
            ExecutedAtUtc: requestedAt);
    }

    private static IReadOnlyDictionary<string, string> ExtractTrackedPropertiesFromIdoc(XDocument idocDocument)
    {
        var idocElement = GetIdocElement(idocDocument);
        var controlRecord = idocElement?.Element("EDI_DC40");
        var messageType = Normalize(controlRecord?.Element("MESTYP")?.Value) ?? string.Empty;
        var receiverPort = Normalize(controlRecord?.Element("RCVPOR")?.Value) ?? string.Empty;
        var idocType = Normalize(controlRecord?.Element("IDOCTYP")?.Value) ?? string.Empty;
        var receiverPartner = Normalize(controlRecord?.Element("RCVPRN")?.Value) ?? string.Empty;

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idocNumber"] = Normalize(controlRecord?.Element("DOCNUM")?.Value) ?? string.Empty,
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
        if (root is null)
        {
            return null;
        }

        return root.Name.LocalName == "ZWMTOID01_EWMS"
            ? root.Element("IDOC")
            : root;
    }

    private MovuOrder MapIdocToMovuOrder(XDocument idocDocument, FlowExecutionContext context)
    {
        // Navigate to IDOC element (supports both /ZWMTOID01_EWMS/IDOC and /IDOC)
        var idocElement = GetIdocElement(idocDocument);

        if (idocElement == null)
        {
            throw new InvalidOperationException("Could not find IDOC element in XML");
        }

        var hdr = idocElement.Element("E1LTORH");
        if (hdr == null)
        {
            throw new InvalidOperationException("Could not find E1LTORH element in IDOC");
        }

        var lines = hdr.Elements("E1LTORI").ToList();
        _logger.LogInformation("Found {Count} order lines in IDOC", lines.Count);

        // Extract header values
        var bety = Normalize(hdr.Element("BETYP")?.Value);
        var lznu = Normalize(hdr.Element("LZNUM")?.Value);
        var orderId = !string.IsNullOrEmpty(bety) && !string.IsNullOrEmpty(lznu)
            ? $"{bety}-{lznu}"
            : null;

        // Determine order type: O = Out, otherwise In
        var orderType = string.Equals(bety, "O", StringComparison.OrdinalIgnoreCase) ? "Out" : "In";

        // Parse due date/time
        var dueValue = ParseDueDate(hdr.Element("PLDAT")?.Value, hdr.Element("PZEIT")?.Value);

        // Calculate order line count (sum of PAL_COUNT if available, otherwise count of lines)
        var palSum = lines.Sum(l =>
        {
            var palCount = l.Element("Z1LTORI")?.Element("PAL_COUNT")?.Value;
            return !string.IsNullOrEmpty(palCount) && double.TryParse(palCount, out var pc) ? pc : 0;
        });
        var orderLineCount = palSum > 0 ? (int)palSum : lines.Count;

        // Terminal value: REFNR if available, otherwise LZNUM
        var refnr = Normalize(hdr.Element("REFNR")?.Value);
        var terminalValue = !string.IsNullOrEmpty(refnr) ? refnr : lznu;

        // Priority
        var priorityValue = hdr.Element("TAPRI")?.Value;
        int? priority = !string.IsNullOrEmpty(priorityValue) && int.TryParse(priorityValue, out var p) ? p : null;
        if (priority is not null && string.IsNullOrEmpty(dueValue))
        {
            _logger.LogWarning(
                "Skipping priority '{Priority}' because due date is missing for order '{OrderId}'",
                priority,
                orderId);
            priority = null;
        }

        // Gate header value
        var gateHdr = Normalize(hdr.Element("LGTOR")?.Value);

        // Map order lines
        var tanum = Normalize(hdr.Element("TANUM")?.Value);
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

    private MovuOrderLine MapOrderLine(XElement line, string? tanum, string orderType, string? gateHdr, int index)
    {
        var toId = $"TO-{tanum}";

        // Get dimensions from ZMATMAS_CLAF elements
        var len = GetAttributeValue(line, "PALLET_LENGTH_CM");
        var wid = GetAttributeValue(line, "PALLET_WIDTH_CM");
        var hei = GetAttributeValue(line, "PALLET_HEIGHT_CM");

        // Handling unit ID: VLENR for Out, NLENR for In
        string? huId = null;
        if (orderType == "Out")
        {
            var vlenr = Normalize(line.Element("VLENR")?.Value);
            huId = !string.IsNullOrEmpty(vlenr) ? vlenr : null;
        }
        else
        {
            var nlenr = Normalize(line.Element("NLENR")?.Value);
            huId = !string.IsNullOrEmpty(nlenr) ? nlenr : null;
        }

        // Gate value
        var gateLine = Normalize(line.Element("LGTOR")?.Value);
        var gateValue = !string.IsNullOrEmpty(gateHdr) ? gateHdr : gateLine;

        // Storage profile (only for In orders or when VLENR is empty)
        var vlenrForStorage = Normalize(line.Element("VLENR")?.Value);
        MovuStorageProfile? storageProfile = null;

        if (orderType != "Out" || string.IsNullOrEmpty(vlenrForStorage))
        {
            storageProfile = BuildStorageProfile(line, len, wid, hei);
        }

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

    private MovuStorageProfile? BuildStorageProfile(XElement line, string? len, string? wid, string? hei)
    {
        var matnr = RegexReplace(Normalize(line.Element("MATNR")?.Value) ?? "", "^0+", "");
        var altme = Normalize(line.Element("Z1LTORI")?.Element("ALTME")?.Value);
        var charg = Normalize(line.Element("CHARG")?.Value);
        var stockId = $"{matnr}-{altme}-{charg}";

        // Storage categories from Z1MOVU_STCAT
        var categories = line.Elements("Z1MOVU_STCAT")
            .Where(z => !string.IsNullOrEmpty(Normalize(z.Element("MOV_STCAT")?.Value)))
            .Select(z => Normalize(z.Element("MOV_STCAT")?.Value)!)
            .ToList();

        // Quality
        var bestq = Normalize(line.Element("BESTQ")?.Value);
        var quality = string.IsNullOrEmpty(bestq) ? "A" : bestq;

        // Quantity is expected as nullable int by the Movu API.
        var vsola = Normalize(line.Element("Z1LTORI")?.Element("VSOLA")?.Value);
        var quantity = NumericParsingHelper.ParseNullableIntInvariant(vsola);
        if (!string.IsNullOrEmpty(vsola) && quantity is null)
        {
            _logger.LogWarning(
                "Skipping non-integer VSOLA value '{Vsola}' for Movu storageProfile.quantity",
                vsola);
        }

        // Carrier type
        var crtyp = Normalize((line.Element("Z1MOVU_STCAT")?.Element("MOV_CRTYP")?.Value));

        // Dimensions
        var dimensions = new MovuDimensions
        {
            Length = !string.IsNullOrEmpty(len) && double.TryParse(len, out var l) ? l : null,
            Width = !string.IsNullOrEmpty(wid) && double.TryParse(wid, out var w) ? w : null,
            Height = !string.IsNullOrEmpty(hei) && double.TryParse(hei, out var h) ? h : null,
            Weight = null
        };

        // Weight
        var brgew = Normalize(line.Element("Z1LTORI")?.Element("BRGEW")?.Value);
        if (!string.IsNullOrEmpty(brgew) && double.TryParse(brgew, out var weight))
        {
            dimensions.Weight = weight;
        }

        // Best before date
        var vfdat = Normalize(line.Element("VFDAT")?.Value);
        DateTimeOffset? bestBefore = null;
        if (!string.IsNullOrEmpty(vfdat) && vfdat != "00000000" && vfdat.Length == 8)
        {
            if (DateTime.TryParseExact(vfdat, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var bd))
            {
                bestBefore = new DateTimeOffset(bd, TimeSpan.Zero);
            }
        }

        // Custom properties
        var cprop = Normalize((line.Element("Z1MOVU_STCAT")?.Element("MOV_CPROP")?.Value));
        Dictionary<string, string>? customProps = null;
        if (!string.IsNullOrEmpty(cprop))
        {
            customProps = new Dictionary<string, string> { ["MOV_CPROP"] = cprop };
        }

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

    private string? GetAttributeValue(XElement line, string attributeName)
    {
        return line.Elements("ZMATMAS_CLAF")
            .FirstOrDefault(z => Normalize(z.Element("ATNAM")?.Value) == attributeName)
            ?.Element("AUSP1")?.Value;
    }

    private string? ParseDueDate(string? pldat, string? pzeit)
    {
        if (string.IsNullOrEmpty(pldat) || pldat == "00000000" || pldat.Length != 8)
        {
            return null;
        }

        // Format: YYYYMMDD
        var year = pldat.Substring(0, 4);
        var month = pldat.Substring(4, 2);
        var day = pldat.Substring(6, 2);

        // Time: HHMMSS (from pzeit, default 000000)
        var time = !string.IsNullOrEmpty(pzeit) ? pzeit.PadLeft(6, '0') : "000000";
        var hour = time.Substring(0, 2);
        var minute = time.Substring(2, 2);
        var second = time.Substring(4, 2);

        return $"{year}-{month}-{day}T{hour}:{minute}:{second}Z";
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string RegexReplace(string input, string pattern, string replacement)
    {
        return System.Text.RegularExpressions.Regex.Replace(input, pattern, replacement);
    }
}
