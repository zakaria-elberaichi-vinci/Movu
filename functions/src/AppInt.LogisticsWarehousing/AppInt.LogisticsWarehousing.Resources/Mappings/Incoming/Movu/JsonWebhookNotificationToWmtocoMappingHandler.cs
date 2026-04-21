using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Inbound;
using AppInt.LogisticsWarehousing.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Resources.Mappings.Incoming.Movu;

public sealed class JsonWebhookNotificationToWmTocoMappingHandler : MappingHandlerBase<WebhookNotificationEnvelope, XDocument>
{
    public override string MappingKey => MappingKeys.JsonWebhookNotificationToWmtoco;
    public override string DisplayName => "Webhook notification payload to WMTCID03 SAP XML";
    public override string SourceFormat => FormatNames.Json;
    public override IReadOnlyCollection<string> SupportedTargetFormats => [FormatNames.Xml];
    public override string Version => "1.0.0";

    private const string InboundStorageUnitSegment = "E2LTCOX002";
    private const string OutboundHuSegment = "E2LCOHU000";
    private const string OutboundHeaderSegment = "E2LTCOH003";
    private const string OutboundItemSegment = "E2LTCOI004";
    private const string WarehouseNumber = "112";
    private const string TransferOrderItem = "0001";
    private const string YesFlag = "X";
    private const string RejectDestinationBin = "MOVUREJECT";
    private const string PendingCorrelation = "PENDING_CORRELATION";
    private const string SenderPartnerType = "LS";
    private const string SenderPartnerName = "BEMOVU1120";
    private const string MessageType = "WMTOCO";
    private const string BasicType = "WMTCID03";

    private static readonly XNamespace SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send";
    private static readonly XNamespace TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750";
    private static readonly XNamespace CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";

    private static readonly HashSet<string> SupportedNotificationTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "OrderLineFinished",
        "OrderLineProcessed",
        "OrderLineRejected"
    };

    public override Task<XDocument> HandleAsync(
        WebhookNotificationEnvelope input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var idocDocuments = new List<XElement>();

        foreach (var notification in EnumerateNotifications(input))
        {
            if (TryMapNotification(notification, context, out var idocData))
            {
                idocDocuments.Add(idocData);
            }
        }

        if (idocDocuments.Count == 0)
        {
            context.AddWarning("The webhook payload did not contain any supported notifications to map to WMTOCO.");
        }

        return Task.FromResult(new XDocument(
            new XElement(
                SendNamespace + "Send",
                idocDocuments)));
    }

    private static IEnumerable<WebhookNotification> EnumerateNotifications(WebhookNotificationEnvelope input)
    {
        if (input.Notifications is { Count: > 0 })
        {
            foreach (var notification in input.Notifications)
            {
                if (notification is not null)
                {
                    yield return notification;
                }
            }

            yield break;
        }

        if (!string.IsNullOrWhiteSpace(input.NotificationsType) ||
            !string.IsNullOrWhiteSpace(input.NotificationType) ||
            input.Payload is not null)
        {
            yield return new WebhookNotification
            {
                NotificationsType = input.NotificationsType ?? input.NotificationType,
                NotificationsId = input.NotificationsId ?? input.NotificationId,
                TimeStamp = input.TimeStamp,
                ContextType = input.ContextType,
                Payload = input.Payload
            };
        }
    }

    private static bool TryMapNotification(
        WebhookNotification notification,
        MappingExecutionContext context,
        out XElement idocData)
    {
        idocData = default!;

        var notificationType = (notification.NotificationsType ?? notification.NotificationType).NormalizeWhitespace();
        if (!SupportedNotificationTypes.Contains(notificationType))
        {
            context.AddWarning(
                $"Skipped webhook notification with unsupported type '{FormatNotificationType(notificationType)}'.");
            return false;
        }

        if (notification.Payload is null)
        {
            context.AddWarning(
                $"Skipped webhook notification '{notificationType}' because the payload section was missing or invalid.");
            return false;
        }

        var transferOrderNumber = notification.Payload.Id.NormalizeWhitespace();
        var order = notification.Payload.Order.NormalizeWhitespace();
        var handlingUnitId = notification.Payload.HandlingUnitId.NormalizeWhitespace();
        var referenceMessage = FirstNonEmpty(
            (notification.NotificationsId ?? notification.NotificationId).NormalizeWhitespace(),
            transferOrderNumber,
            handlingUnitId);
        var messageTimestamp = ParseTimestampOrUtcNow(notification.TimeStamp.NormalizeWhitespace());

        var segments = new List<object>
        {
            CreateControlRecord(messageTimestamp, referenceMessage)
        };

        if (order.StartsWith("I-", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddWarning(
                    $"Skipped inbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.");
                return false;
            }

            segments.Add(
                CreateDefinitionSegment(
                    InboundStorageUnitSegment,
                    CreateTypesElement("LGNUM", WarehouseNumber),
                    CreateTypesElement("LENUM", handlingUnitId),
                    CreateTypesElement("SQUIT", YesFlag),
                    CreateOptionalTypesElement(
                        "NLPLA",
                        string.Equals(notificationType, "OrderLineRejected", StringComparison.OrdinalIgnoreCase)
                            ? RejectDestinationBin
                            : null)));

            idocData = new XElement(SendNamespace + "idocData", segments);

            return true;
        }

        if (order.StartsWith("O-", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(transferOrderNumber))
            {
                context.AddWarning(
                    $"Skipped outbound webhook notification '{notificationType}' because payload.id was missing.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddWarning(
                    $"Skipped outbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.");
                return false;
            }

            var outboundTransferOrderNumber = NormalizeOutboundTransferOrderNumber(transferOrderNumber);
            if (string.IsNullOrWhiteSpace(outboundTransferOrderNumber))
            {
                context.AddWarning(
                    $"Skipped outbound webhook notification '{notificationType}' because payload.id did not contain a valid transfer order number.");
                return false;
            }

            segments.Add(
                CreateDefinitionSegment(
                    OutboundHuSegment,
                    CreateTypesElement("TANUM", outboundTransferOrderNumber),
                    CreateTypesElement("TAPOS", TransferOrderItem),
                    CreateTypesElement("VONHU", handlingUnitId),
                    CreateTypesElement("NACHU", handlingUnitId),
                    CreateTypesElement("HUENT", YesFlag)));

            segments.Add(
                CreateDefinitionSegment(
                    OutboundHeaderSegment,
                    CreateTypesElement("LGNUM", WarehouseNumber),
                    CreateTypesElement("TANUM", outboundTransferOrderNumber),
                    CreateDefinitionSegment(
                        OutboundItemSegment,
                        CreateTypesElement("TAPOS", TransferOrderItem),
                        CreateTypesElement("LENUM", handlingUnitId),
                        CreateTypesElement("VQUIT", YesFlag))));

            idocData = new XElement(SendNamespace + "idocData", segments);

            return true;
        }

        context.AddWarning(
            $"Skipped webhook notification '{notificationType}' because payload.order '{order}' did not start with 'I-' or 'O-'.");
        return false;
    }

    private static string FormatNotificationType(string? notificationType)
    {
        return string.IsNullOrWhiteSpace(notificationType)
            ? "<empty>"
            : notificationType;
    }

    private static XElement CreateControlRecord(DateTimeOffset timestamp, string referenceMessage)
    {
        var controlRecord = new XElement(
            TypesNamespace + "EDI_DC40",
            CreateCommonElement("TABNAM", "EDI_DC40"),
            CreateCommonElement("MANDT", "100"),
            CreateCommonElement("DOCNUM", string.Empty),
            CreateCommonElement("DIRECT", "2"),
            CreateCommonElement("IDOCTYP", BasicType),
            CreateCommonElement("MESTYP", MessageType),
            CreateCommonElement("STDMES", MessageType),
            CreateCommonElement("SNDPRT", SenderPartnerType),
            CreateCommonElement("SNDPRN", SenderPartnerName),
            CreateCommonElement("CREDAT", timestamp.ToString("yyyyMMdd")),
            CreateCommonElement("CRETIM", timestamp.ToString("HHmmss")),
            CreateCommonElement("REFMES", referenceMessage),
            CreateCommonElement("ARCKEY", PendingCorrelation));

        controlRecord.SetAttributeValue("SEGMENT", "1");

        return controlRecord;
    }

    private static XElement CreateDefinitionSegment(string name, params object?[] content)
        => new(TypesNamespace + name, content.Where(static item => item is not null));

    private static XElement CreateTypesElement(string name, string value)
        => new(TypesNamespace + name, value);

    private static XElement? CreateOptionalTypesElement(string name, string? value)
        => string.IsNullOrWhiteSpace(value) ? null : CreateTypesElement(name, value);

    private static XElement CreateCommonElement(string name, string value)
        => new(CommonNamespace + name, value);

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

    private static DateTimeOffset ParseTimestampOrUtcNow(string? value)
    {
        if (DateTimeOffset.TryParse(value, out var parsed))
        {
            return parsed;
        }

        return DateTimeOffset.UtcNow;
    }

    private static string NormalizeOutboundTransferOrderNumber(string transferOrderNumber)
    {
        var trimmed = transferOrderNumber.Trim();
        if (!trimmed.StartsWith("TO", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var normalized = trimmed[2..].TrimStart('-', '_', '/', ' ');
        return string.IsNullOrWhiteSpace(normalized)
            ? trimmed
            : normalized;
    }
}
