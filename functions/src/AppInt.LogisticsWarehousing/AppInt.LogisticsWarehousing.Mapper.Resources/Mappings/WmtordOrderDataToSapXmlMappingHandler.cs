using System.Text.Json;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class WmtordOrderDataToSapXmlMappingHandler : MappingHandlerBase<JsonElement, XDocument>
{
    private const string WarehouseNumber = "112";
    private const string ConfirmedValue = "X";
    private const string RejectStorageBin = "MOVUREJECT";
    private const string TransferOrderItem = "0001";

    private static readonly XNamespace SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send";
    private static readonly XNamespace TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750";
    private static readonly XNamespace CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";

    public override string MappingKey => MappingKeys.SapWmtocoToSapXmlWmtoco;

    public override Task<XDocument> HandleAsync(
        JsonElement input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var sendElement = new XElement(SendNamespace + "Send");
        var notifications = EnumerateNotifications(input).ToList();

        if (notifications.Count == 0)
        {
            context.AddWarning("The webhook notification payload did not contain any sendable notifications.");
        }

        for (var index = 0; index < notifications.Count; index++)
        {
            var notification = notifications[index];
            var payload = GetPropertyOrDefault(notification, "payload");
            var order = GetOptionalString(payload, "order");
            var handlingUnitId = GetOptionalString(payload, "handlingUnitId");

            if (string.IsNullOrWhiteSpace(order) || string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddWarning("Skipped a webhook notification because payload.order or payload.handlingUnitId is missing.");
                continue;
            }

            var timestamp = ResolveTimestamp(notification);
            var docNumber = (index + 1).ToString();
            var idocData = new XElement(SendNamespace + "idocData",
                CreateControlRecord(docNumber, timestamp, payload));

            if (order.StartsWith("I-", StringComparison.OrdinalIgnoreCase))
            {
                idocData.Add(CreateInboundConfirmationSegment(docNumber, notification, payload));
            }
            else if (order.StartsWith("O-", StringComparison.OrdinalIgnoreCase))
            {
                var transferOrderNumber = GetOptionalString(payload, "id");
                if (string.IsNullOrWhiteSpace(transferOrderNumber))
                {
                    context.AddWarning($"Skipped outbound webhook notification for order '{order}' because payload.id is missing.");
                    continue;
                }

                idocData.Add(CreateOutboundConfirmationSegment(docNumber, transferOrderNumber, handlingUnitId));
            }
            else
            {
                context.AddWarning($"Skipped webhook notification because payload.order '{order}' does not identify an inbound or outbound order.");
                continue;
            }

            sendElement.Add(idocData);
        }

        return Task.FromResult(new XDocument(sendElement));
    }

    private static XElement CreateSegment(string name, params object[] content)
    {
        var element = new XElement(TypesNamespace + name, content);
        element.SetAttributeValue("SEGMENT", "1");
        return element;
    }

    private static XElement CreateTypesElement(string name, string value)
        => new(TypesNamespace + name, value);

    private static XElement CreateTypesElement(string name, params object[] content)
        => new(TypesNamespace + name, content);

    private static XElement CreateCommonElement(string name, string value)
        => new(CommonNamespace + name, value);

    private static void AddOptionalTypesElement(XElement parent, string elementName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        parent.Add(CreateTypesElement(elementName, value));
    }

    private static XElement CreateTypesValueElement(string docNumber, string name, params object[] content)
        => CreateSegment(name, CreateTypesElement("DATAHEADERCOLUMN_DOCNUM", docNumber), content);

    private static XElement CreateControlRecord(string docNumber, DateTimeOffset timestamp, JsonElement payload)
    {
        return CreateSegment("EDI_DC40",
            CreateCommonElement("TABNAM", "EDI_DC40"),
            CreateCommonElement("MANDT", "100"),
            CreateCommonElement("DOCNUM", docNumber),
            CreateCommonElement("DIRECT", "2"),
            CreateCommonElement("IDOCTYP", "WMTCID03"),
            CreateCommonElement("MESTYP", "WMTOCO"),
            CreateCommonElement("SNDPOR", string.Empty),
            CreateCommonElement("SNDPRT", "LS"),
            CreateCommonElement("SNDPRN", "BEMOVU1120"),
            CreateCommonElement("RCVPOR", string.Empty),
            CreateCommonElement("RCVPRT", string.Empty),
            CreateCommonElement("RCVPRN", string.Empty),
            CreateCommonElement("CREDAT", timestamp.UtcDateTime.ToString("yyyyMMdd")),
            CreateCommonElement("CRETIM", timestamp.UtcDateTime.ToString("HHmmss")),
            CreateCommonElement("REFMES", FirstNonEmpty(GetOptionalString(payload, "order"), GetOptionalString(payload, "id"))),
            CreateCommonElement("ARCKEY", "PENDING_CORRELATION"));
    }

    private static XElement CreateInboundConfirmationSegment(string docNumber, JsonElement notification, JsonElement payload)
    {
        var segment = CreateTypesValueElement(docNumber, "E2LTCOX002",
            CreateTypesElement("LGNUM", WarehouseNumber),
            CreateTypesElement("LENUM", GetString(payload, "handlingUnitId")),
            CreateTypesElement("SQUIT", ConfirmedValue));

        if (IsRejectedNotification(notification))
        {
            segment.Add(CreateTypesElement("NLPLA", RejectStorageBin));
        }

        return segment;
    }

    private static XElement CreateOutboundConfirmationSegment(string docNumber, string transferOrderNumber, string handlingUnitId)
    {
        var huData = CreateTypesValueElement(docNumber, "E2LCOHU000",
            CreateTypesElement("TANUM", transferOrderNumber),
            CreateTypesElement("TAPOS", TransferOrderItem),
            CreateTypesElement("VONHU", handlingUnitId),
            CreateTypesElement("NACHU", handlingUnitId),
            CreateTypesElement("HUENT", ConfirmedValue));

        var item = CreateTypesValueElement(docNumber, "E2LTCOI004",
            CreateTypesElement("TAPOS", TransferOrderItem),
            CreateTypesElement("LENUM", handlingUnitId),
            CreateTypesElement("VQUIT", ConfirmedValue),
            huData);

        return CreateTypesValueElement(docNumber, "E2LTCOH003",
            CreateTypesElement("LGNUM", WarehouseNumber),
            CreateTypesElement("TANUM", transferOrderNumber),
            item);
    }

    private static bool IsRejectedNotification(JsonElement notification)
    {
        var notificationType = FirstNonEmpty(
            GetOptionalString(notification, "notificationsType"),
            GetOptionalString(notification, "notificationType"));

        return string.Equals(notificationType, "OrderLineRejected", StringComparison.OrdinalIgnoreCase);
    }

    private static DateTimeOffset ResolveTimestamp(JsonElement notification)
    {
        var rawTimestamp = GetOptionalString(notification, "timeStamp");
        return DateTimeOffset.TryParse(rawTimestamp, out var parsedTimestamp)
            ? parsedTimestamp
            : DateTimeOffset.UtcNow;
    }

    private static JsonElement GetPropertyOrDefault(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var property))
        {
            return property;
        }

        return default;
    }

    private static string GetString(JsonElement element, string propertyName)
        => GetOptionalString(element, propertyName) ?? string.Empty;

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        var property = GetPropertyOrDefault(element, propertyName);
        return property.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.ToString(),
            JsonValueKind.True => bool.TrueString.ToLowerInvariant(),
            JsonValueKind.False => bool.FalseString.ToLowerInvariant(),
            _ => property.ToString()
        };
    }

    private static IEnumerable<JsonElement> EnumerateArrayOrEmpty(JsonElement element, string propertyName)
    {
        var property = GetPropertyOrDefault(element, propertyName);
        if (property.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return property.EnumerateArray();
    }

    private static IEnumerable<JsonElement> EnumerateNotifications(JsonElement input)
    {
        var notifications = GetPropertyOrDefault(input, "notifications");
        if (notifications.ValueKind == JsonValueKind.Array)
        {
            return notifications.EnumerateArray();
        }

        if (notifications.ValueKind == JsonValueKind.Object)
        {
            return [notifications];
        }

        return input.ValueKind == JsonValueKind.Object && GetPropertyOrDefault(input, "payload").ValueKind == JsonValueKind.Object
            ? [input]
            : [];
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }
}
