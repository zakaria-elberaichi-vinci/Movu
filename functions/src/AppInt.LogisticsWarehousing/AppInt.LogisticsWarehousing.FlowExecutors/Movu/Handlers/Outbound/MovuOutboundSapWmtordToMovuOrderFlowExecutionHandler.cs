using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Helpers;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Outbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers.Outbound;

/// <summary>
/// Flow execution handler that maps SAP ZWMTOID01_EWMS IDOC to Movu order format and sends it to the Movu outbound API.
/// Legacy XSLT reference: movu/la-stdrd/workflows/Artifacts/Maps/DataMapIdOrderLines.xslt
/// </summary>
public sealed class MovuOutboundSapWmtordToMovuOrderFlowExecutionHandler(
    IMovuOutboundApiClient apiClient,
    ILogger<MovuOutboundSapWmtordToMovuOrderFlowExecutionHandler> logger)
    : FlowInputHandlerBase<Zwmtoid01EwmsIdoc, MovuSapOrderToMovuOrderFlowResult>
{
    public override string FlowKey => FlowExecutionKeys.MovuSapOrderToMovuOrder;
    public override string DisplayName => "Map SAP IDOC to Movu Order";
    public override string Version => "1.0.0";

    public override async Task<MovuSapOrderToMovuOrderFlowResult> HandleAsync(Zwmtoid01EwmsIdoc idoc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        context.SetTrackedProperties(BuildTrackedPropertiesFromIdoc(idoc, operation: "orderUpsert"));

        TraceInputReceived(context);
        context.StoreArtifact("incomingSapOrderIdocXml", MovuFlowHelper.SerializeXml(idoc), "application/xml");

        if (IsCloseOrderRequest(idoc))
        {
            var cancellationRequest = BuildCloseCancellationRequest(idoc);
            context.SetTrackedProperties(BuildTrackedPropertiesFromIdoc(
                idoc,
                operation: "orderCancel",
                orderId: cancellationRequest.OrderId,
                orderLineId: cancellationRequest.OrderLineId));

            context.AddTrace("Detected CLOSE request in SAP IDOC; switching to Movu order line cancellation flow.");
            context.AddTrace("Mapped SAP CLOSE request to Movu cancel request", data: new Dictionary<string, string>
            {
                ["orderId"] = cancellationRequest.OrderId,
                ["orderLineId"] = cancellationRequest.OrderLineId
            });

            var cancellationResponse = await SendCancellationAsync(cancellationRequest, context, cancellationToken);
            StoreMovuApiArtifacts(context, cancellationResponse);
            context.StoreArtifact("movuApiResponse", cancellationResponse.ResponseBody, "application/json");
            context.StoreArtifact("movuCancelOrderLineResponse", cancellationResponse.ResponseBody, "application/json");

            return new MovuSapOrderToMovuOrderFlowResult(
                Success: true,
                MovuOrderId: cancellationRequest.OrderId,
                OrderLineCount: 0,
                ExecutedAtUtc: requestedAt);
        }

        var movuOrder = MapIdocToMovuOrder(idoc, context);
        context.SetTrackedProperties(BuildTrackedPropertiesFromIdoc(idoc, operation: "orderUpsert", orderId: movuOrder.Id));
        WarnIfMultipleOrderLines(movuOrder, context);
        var requestBody = MovuJsonSerializer.Serialize(movuOrder);
        context.StoreArtifact("mappedMovuOrderPayload", requestBody, "application/json");
        TraceOrderMapped(context, movuOrder, requestBody);

        var upsertResponse = await SendToMovuAsync(
            movuOrder,
            requestBody,
            context,
            cancellationToken);
        StoreMovuApiArtifacts(context, upsertResponse);
        var dispatchedRequestPayload = BuildDispatchedRequestPayload(movuOrder, requestBody, upsertResponse.Action);
        context.StoreArtifact("movuApiDispatchedRequestPayload", dispatchedRequestPayload, "application/json");
        context.StoreArtifact("movuApiResponse", upsertResponse.ResponseBody, "application/json");

        return BuildResult(requestedAt, movuOrder);
    }

    private static bool IsCloseOrderRequest(Zwmtoid01EwmsIdoc idoc)
    {
        var tanum = MovuFlowHelper.Normalize(idoc.Header?.TaNum);
        return string.Equals(tanum, "CLOSE", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<MovuApiResponse> SendToMovuAsync(
        MovuOrder movuOrder,
        string requestBody,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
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
        catch (MovuApiRequestException exception)
        {
            StoreMovuApiArtifacts(context, exception.Response);
            logger.LogError(exception, "Movu API call failed for order {OrderId}", movuOrder.Id);
            context.AddTrace("Movu API call failed", level: "Error", data: new Dictionary<string, string>
            {
                ["orderId"] = movuOrder.Id ?? string.Empty,
                ["error"] = exception.Message
            });
            throw;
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

    private async Task<MovuApiResponse> SendCancellationAsync(
        CancellationRequest cancellationRequest,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        context.AddTrace("Sending cancellation request to Movu outbound API via APIM");
        try
        {
            var response = await apiClient.CancelOrderLineAsync(cancellationRequest.OrderId, cancellationRequest.OrderLineId, cancellationToken);
            context.AddTrace("Movu cancellation API call successful", data: new Dictionary<string, string>
            {
                ["statusCode"] = ((int)response.StatusCode).ToString()
            });
            return response;
        }
        catch (MovuApiRequestException exception)
        {
            StoreMovuApiArtifacts(context, exception.Response);
            context.AddTrace("Movu cancellation API call failed", level: "Error", data: new Dictionary<string, string>
            {
                ["orderId"] = cancellationRequest.OrderId,
                ["orderLineId"] = cancellationRequest.OrderLineId,
                ["error"] = exception.Message
            });
            throw;
        }
        catch (HttpRequestException exception)
        {
            context.AddTrace("Movu cancellation API call failed", level: "Error", data: new Dictionary<string, string>
            {
                ["orderId"] = cancellationRequest.OrderId,
                ["orderLineId"] = cancellationRequest.OrderLineId,
                ["error"] = exception.Message
            });
            throw;
        }
    }

    private static void StoreMovuApiArtifacts(FlowExecutionContext context, MovuApiResponse response)
    {
        MovuFlowHelper.StoreMovuApiExchangeArtifacts(context, response.Exchanges);
    }

    private static MovuSapOrderToMovuOrderFlowResult BuildResult(DateTimeOffset requestedAt, MovuOrder movuOrder)
    {
        return new(
            Success: true,
            MovuOrderId: movuOrder.Id,
            OrderLineCount: movuOrder.OrderLines?.Count ?? 0,
            ExecutedAtUtc: requestedAt);
    }

    private static string BuildDispatchedRequestPayload(MovuOrder movuOrder, string mappedOrderPayload, string? upsertAction)
    {
        if (string.Equals(upsertAction, "post-orderlines", StringComparison.OrdinalIgnoreCase))
        {
            var orderLines = movuOrder.OrderLines ?? [];
            if (orderLines.Count == 0)
            {
                return "{}";
            }

            if (orderLines.Count == 1)
            {
                return MovuJsonSerializer.Serialize(orderLines[0]);
            }

            return MovuJsonSerializer.Serialize(orderLines);
        }

        if (string.Equals(upsertAction, "post-orderlines-skipped", StringComparison.OrdinalIgnoreCase))
        {
            return "{}";
        }

        return mappedOrderPayload;
    }

    private static void TraceInputReceived(FlowExecutionContext context)
    {
        context.AddTrace("Received SAP IDOC input", data: new Dictionary<string, string> { ["rootElement"] = "ZWMTOID01_EWMS" });
    }

    private void TraceOrderMapped(FlowExecutionContext context, MovuOrder movuOrder, string requestBody)
    {
        logger.LogInformation("Mapped to Movu order JSON with {LineCount} order lines", movuOrder.OrderLines?.Count ?? 0);
        context.AddTrace("Mapping SAP IDOC to Movu order format");
        context.AddTrace("Serialized Movu order to JSON", data: new Dictionary<string, string> { ["jsonLength"] = requestBody.Length.ToString() });
    }

    private static void WarnIfMultipleOrderLines(MovuOrder movuOrder, FlowExecutionContext context)
    {
        var orderLines = movuOrder.OrderLines ?? [];
        if (orderLines.Count > 1)
        {
            context.AddTrace(
                "Mapped order contains multiple order lines while SAP split flow is expected to send one line per order.",
                level: "Warning",
                data: new Dictionary<string, string> { ["orderLineCount"] = orderLines.Count.ToString() });
        }
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedPropertiesFromIdoc(
        Zwmtoid01EwmsIdoc idoc,
        string operation,
        string? orderId = null,
        string? orderLineId = null)
    {
        var controlRecord = idoc.ControlRecord;
        var messageType = MovuFlowHelper.Normalize(controlRecord?.MessageType) ?? string.Empty;
        var idocType = MovuFlowHelper.Normalize(controlRecord?.IdocType) ?? string.Empty;
        var receiverPartner = MovuFlowHelper.Normalize(controlRecord?.ReceiverPartner) ?? string.Empty;
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["flowKey"] = FlowExecutionKeys.MovuSapOrderToMovuOrder,
            ["idocNumber"] = MovuFlowHelper.Normalize(controlRecord?.DocNum) ?? string.Empty,
            ["BusinessProcessId1Type"] = "messageType",
            ["BusinessProcessId1"] = messageType,
            ["BusinessProcessId2Type"] = "idocType",
            ["BusinessProcessId2"] = idocType,
            ["BusinessProcessId3Type"] = "RCVPRN",
            ["BusinessProcessId3"] = receiverPartner.ToLowerInvariant(),
            ["BusinessProcessId4Type"] = "sourceSystem",
            ["BusinessProcessId4"] = "sap",
            ["BusinessProcessId5Type"] = "operation",
            ["BusinessProcessId5"] = operation,
            ["BusinessProcessId6Type"] = "orderId",
            ["BusinessProcessId6"] = orderId ?? string.Empty,
            ["BusinessProcessId7Type"] = "orderLineId",
            ["BusinessProcessId7"] = orderLineId ?? string.Empty
        };
    }

    private MovuOrder MapIdocToMovuOrder(Zwmtoid01EwmsIdoc idoc, FlowExecutionContext context)
    {
        var hdr = idoc.Header ?? throw new InvalidOperationException("Could not find E1LTORH element in IDOC");
        var lines = hdr.OrderLines ?? [];
        logger.LogInformation("Found {Count} order lines in IDOC", lines.Count);

        var orderId = BuildOrderId(hdr);
        var orderType = DetermineOrderType(hdr);
        var dueValue = ParseDueDate(hdr.PlDat, hdr.PZeit);
        var orderLineCount = CalculateOrderLineCount(lines);
        var terminalValue = ResolveTerminal(hdr);
        var priority = ResolvePriority(hdr, dueValue, orderId);
        var gateHdr = MovuFlowHelper.Normalize(hdr.LgTor);
        var queueHeader = MovuFlowHelper.Normalize(hdr.Queue);
        var slot = ResolveSlot(orderType, queueHeader, context);
        var tanum = MovuFlowHelper.Normalize(hdr.TaNum);
        var mappedLines = lines.Select(line => MapOrderLine(line, tanum, orderType, gateHdr, slot)).ToList();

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

            OrderDemands = [],

            OrderLines = mappedLines
        };  
    }

    private static CancellationRequest BuildCloseCancellationRequest(Zwmtoid01EwmsIdoc idoc)
    {
        var header = idoc.Header ?? throw new InvalidOperationException("Could not find E1LTORH element in IDOC.");
        var orderId = RequireNormalized(header.Solex, "Could not map cancellation order id from E1LTORH/SOLEX.");
        var orderLineNumber = RequireNormalized(header.TaNum, "Could not map cancellation order line id from E1LTORH/TANUM.");
        return new CancellationRequest(orderId, EnsureToPrefix(orderLineNumber));
    }

    private static string? BuildOrderId(E1Ltorh header)
    {
        var bety = MovuFlowHelper.Normalize(header.BeTyp);
        var lznu = MovuFlowHelper.Normalize(header.LzNum);
        return !string.IsNullOrEmpty(bety) && !string.IsNullOrEmpty(lznu) ? $"{bety}-{lznu}" : null;
    }

    private static string DetermineOrderType(E1Ltorh header)
    {
        var bety = MovuFlowHelper.Normalize(header.BeTyp);
        return string.Equals(bety, "O", StringComparison.OrdinalIgnoreCase) ? "Out" : "In";
    }

    private static int CalculateOrderLineCount(List<E1LtorI> lines)
    {
        var palSum = lines.Sum(l =>
        {
            var palCount = l.Z1LtorI?.PalCount;
            return !string.IsNullOrEmpty(palCount) && double.TryParse(palCount, out var pc) ? pc : 0;
        });
        return palSum > 0 ? (int)palSum : lines.Count;
    }

    private static string? ResolveTerminal(E1Ltorh header)
    {
        var refnr = MovuFlowHelper.Normalize(header.RefNr);
        var lznu = MovuFlowHelper.Normalize(header.LzNum);
        return !string.IsNullOrEmpty(refnr) ? refnr : lznu;
    }

    private int? ResolvePriority(E1Ltorh header, string? dueValue, string? orderId)
    {
        var priorityValue = header.TaPri;
        if (string.IsNullOrEmpty(priorityValue) || !int.TryParse(priorityValue, out var p)) return null;
        if (!string.IsNullOrEmpty(dueValue)) return p;

        logger.LogWarning("Skipping priority '{Priority}' because due date is missing for order '{OrderId}'", p, orderId);
        return null;
    }

    private MovuOrderLine MapOrderLine(E1LtorI line, string? tanum, string orderType, string? gateHdr, int? slot)
    {
        var toId = $"TO-{tanum}";
        var len = GetAttributeValue(line, "PALLET_LENGTH_CM");
        var wid = GetAttributeValue(line, "PALLET_WIDTH_CM");
        var hei = GetAttributeValue(line, "PALLET_HEIGHT_CM");
        var destinationStorageUnitNumber = MovuFlowHelper.Normalize(line.NlEnr);
        var huId = ResolveHandlingUnitId(line, orderType);
        var gateValue = MovuFlowHelper.FirstNonEmpty(gateHdr, MovuFlowHelper.Normalize(line.LgTor));
        var storageProfile = ResolveStorageProfile(line, orderType, len, wid, hei);

        var barcodes = ResolveBarcodes(orderType, line, destinationStorageUnitNumber);

        return new MovuOrderLine
        {
            Id = toId,
            Slot = slot,
            HandlingUnitId = huId,
            Gate = gateValue,
            CarrierId = null,
            Carriers = new List<object>(),
            Barcodes = barcodes,
            StorageProfile = storageProfile,
            CustomProperties = null
        };
    }

    private static List<object> ResolveBarcodes(string orderType, E1LtorI line, string? destinationStorageUnitNumber)
    {
        // Excel: only to be filled for type In
        if (!string.Equals(orderType, "In", StringComparison.OrdinalIgnoreCase))
        {
            return new List<object>();
        }

        var sourceStorageType = MovuFlowHelper.Normalize(line.VlTyp);
        var sourceStorageBin = MovuFlowHelper.Normalize(line.VlPla);

        if (string.Equals(sourceStorageType, "MOP", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(sourceStorageBin))
        {
            return new List<object> { sourceStorageBin };
        }

        // Primary default: E1LTORI-NLENR
        if (!string.IsNullOrWhiteSpace(destinationStorageUnitNumber))
        {
            return new List<object> { destinationStorageUnitNumber };
        }

        return new List<object>();
    }

    private static string? ResolveHandlingUnitId(E1LtorI line, string orderType)
    {
        if (orderType == "Out")
        {
            var vlenr = MovuFlowHelper.Normalize(line.VlEnr);
            return !string.IsNullOrEmpty(vlenr) ? vlenr : null;
        }
        var nlenr = MovuFlowHelper.Normalize(line.NlEnr);
        return !string.IsNullOrEmpty(nlenr) ? nlenr : null;
    }

    private static int? ResolveSlot(string orderType, string? queue, FlowExecutionContext context)
    {
        if (!string.Equals(orderType, "Out", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(queue))
        {
            return null;
        }

        var normalizedQueue = queue.Trim();
        if (normalizedQueue.Length < 10)
        {
            context.AddTrace(
                "Could not map Movu slot from E1LTORH-QUEUE because the value is shorter than 10 characters.",
                level: "Warning",
                data: new Dictionary<string, string> { ["queue"] = normalizedQueue });
            return null;
        }

        var slotValue = normalizedQueue.Substring(8, 2);
        if (!int.TryParse(slotValue, out var parsedSlot))
        {
            context.AddTrace(
                "Could not map Movu slot from E1LTORH-QUEUE because positions 9-10 are not numeric.",
                level: "Warning",
                data: new Dictionary<string, string>
                {
                    ["queue"] = normalizedQueue,
                    ["slotCandidate"] = slotValue
                });
            return null;
        }

        if (slotValue == "00")
        {
            return null;
        }

        if (slotValue[0] == '0')
        {
            return slotValue[1] - '0';
        }

        return parsedSlot;
    }

    private MovuStorageProfile? ResolveStorageProfile(E1LtorI line, string orderType, string? len, string? wid, string? hei)
    {
        var vlenrForStorage = MovuFlowHelper.Normalize(line.VlEnr);
        if (orderType == "Out" && !string.IsNullOrEmpty(vlenrForStorage)) return null;
        return BuildStorageProfile(line, len, wid, hei);
    }

    private MovuStorageProfile BuildStorageProfile(E1LtorI line, string? len, string? wid, string? hei)
    {
        var matnr = RegexReplace(MovuFlowHelper.Normalize(line.MatNr) ?? "", "^0+", "");
        var altme = MovuFlowHelper.Normalize(line.Z1LtorI?.AltMe);
        var charg = MovuFlowHelper.Normalize(line.Charg);
        var stockId = $"{matnr}-{altme}-{charg}";
        var categories = (line.Z1MovuStcat ?? [])
            .Where(z => !string.IsNullOrEmpty(MovuFlowHelper.Normalize(z.MovStcat)))
            .Select(z => MovuFlowHelper.Normalize(z.MovStcat)!)
            .ToList();
        var bestq = MovuFlowHelper.Normalize(line.BestQ);
        var quality = string.IsNullOrEmpty(bestq) ? "A" : bestq;
        var vsola = MovuFlowHelper.Normalize(line.Z1LtorI?.Vsola);
        var quantity = NumericParsingHelper.ParseNullableIntInvariant(vsola);
        if (!string.IsNullOrEmpty(vsola) && quantity is null)
            logger.LogWarning("Skipping non-integer VSOLA value '{Vsola}' for Movu storageProfile.quantity", vsola);
        var crtyp = MovuFlowHelper.Normalize(line.Z1MovuStcat?.FirstOrDefault()?.MovCrtyp);
        var dimensions = BuildDimensions(line, len, wid, hei);
        var bestBefore = ParseBestBefore(line);
        var customProps = BuildStorageCustomProperties(line);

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

    private Dictionary<string, object>? BuildStorageCustomProperties(E1LtorI line)
    {
        var customProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var movCprop in (line.Z1MovuStcat ?? [])
                     .Select(entry => MovuFlowHelper.Normalize(entry.MovCprop))
                     .Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            AddParsedCustomProperties(customProperties, movCprop!);
        }

        return customProperties.Count == 0 ? null : customProperties;
    }

    private void AddParsedCustomProperties(Dictionary<string, object> customProperties, string movCprop)
    {
        var entries = movCprop.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var entry in entries)
        {
            var separatorIndex = entry.IndexOf(':');
            if (separatorIndex <= 0 || separatorIndex == entry.Length - 1)
            {
                logger.LogWarning("Skipping MOV_CPROP entry '{MovCprop}' because it is not in 'key:value' format.", entry);
                continue;
            }

            var key = entry[..separatorIndex].Trim();
            var rawValue = entry[(separatorIndex + 1)..].Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                logger.LogWarning("Skipping MOV_CPROP entry '{MovCprop}' because key is empty.", entry);
                continue;
            }

            customProperties[key] = ParseCustomPropertyValue(rawValue);
        }
    }

    private static object ParseCustomPropertyValue(string rawValue)
    {
        if (bool.TryParse(rawValue, out var boolValue))
        {
            return boolValue;
        }

        return rawValue;
    }

    private MovuDimensions BuildDimensions(E1LtorI line, string? len, string? wid, string? hei)
    {
        var dimensions = new MovuDimensions
        {
            Length = ParseDouble(len),
            Width = ParseDouble(wid),
            Height = ParseDouble(hei),
            Weight = null
        };
        var brgew = MovuFlowHelper.Normalize(line.Z1LtorI?.BrGew);
        if (!string.IsNullOrEmpty(brgew) && double.TryParse(brgew, out var weight))
            dimensions.Weight = weight;
        return dimensions;
    }

    private static double? ParseDouble(string? value) =>
        !string.IsNullOrEmpty(value) && double.TryParse(value, out var parsed) ? parsed : null;

    private static DateTimeOffset? ParseBestBefore(E1LtorI line)
    {
        var vfdat = MovuFlowHelper.Normalize(line.VfDat);
        if (string.IsNullOrEmpty(vfdat) || vfdat == "00000000" || vfdat.Length != 8) return null;
        if (DateTime.TryParseExact(vfdat, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var bd))
            return new DateTimeOffset(bd, TimeSpan.Zero);
        return null;
    }

    private string? GetAttributeValue(E1LtorI line, string attributeName) =>
        line.ZmatmasClaf?.FirstOrDefault(z => MovuFlowHelper.Normalize(z.AtNam) == attributeName)?.AusP1;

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

    private static string RequireNormalized(string? value, string errorMessage)
    {
        return MovuFlowHelper.Normalize(value) ?? throw new InvalidOperationException(errorMessage);
    }

    private static string EnsureToPrefix(string value)
    {
        return value.StartsWith("TO-", StringComparison.OrdinalIgnoreCase)
            ? value
            : $"TO-{value}";
    }

    private sealed record CancellationRequest(string OrderId, string OrderLineId);
}
