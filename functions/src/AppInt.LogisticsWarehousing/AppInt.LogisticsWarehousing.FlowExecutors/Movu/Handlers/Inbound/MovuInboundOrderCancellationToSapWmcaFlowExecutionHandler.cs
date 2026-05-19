using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers.Inbound;

public sealed class MovuInboundOrderNotificationToSapWmcaFlowExecutionHandler(
    IConfiguration configuration,
    IBlobStorageGateway blobStorageGateway,
    IOptions<MapperStorageOptions> storageOptions)
    : FlowInputHandlerBase<CdmNotificationEnvelope, MovuWmcaToSapWmcaFlowResult>
{
    private const string DefaultBusinessFlow = "bemovu1120";

    private const string NotificationTypeOrderLineCancelled = "OrderLineCancelled";

    private const string MessageType = "WMCATO";
    private const string BasicType = "WMCAID01";

    private const string WarehouseNumber = "112";
    private const string YesFlag = "X";
    private const string FixedItemPosition = "0001";
    private const string SenderPartnerType = "LS";
    private const string SenderPartnerName = "BEMOVU1120";
    private const string PendingCorrelation = "PENDING_CORRELATION";

    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuOrderNotificationToSapWmcato;
    public override string DisplayName => "Map Movu OrderLineCancelled webhook to SAP WMCAID01";
    public override string Version => "1.0.0";

    public override async Task<MovuWmcaToSapWmcaFlowResult> HandleAsync(
        CdmNotificationEnvelope input,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;

        context.StoreArtifact("incomingWebhookPayload", MovuJsonSerializer.Serialize(input), "application/json");

        var notification = input.Notification;
        var notificationType = NormalizeNotificationType(notification) ?? string.Empty;

        context.SetTrackedProperties(BuildTrackedProperties(notification, notificationType));

        if (notification is null)
        {
            context.AddTrace("Skipped webhook payload because notification is missing.", level: "Warning");
            return BuildSkippedResult(notificationType, executedAtUtc);
        }

        if (!string.Equals(notificationType, NotificationTypeOrderLineCancelled, StringComparison.OrdinalIgnoreCase))
        {
            context.AddTrace($"Skipped webhook notification with unsupported type '{notificationType}'.", level: "Warning");
            return BuildSkippedResult(notificationType, executedAtUtc);
        }

        if (notification.Payload is null)
        {
            context.AddTrace($"Skipped webhook notification '{notificationType}' because payload was missing.", level: "Warning");
            return BuildSkippedResult(notificationType, executedAtUtc);
        }

        var payloadId = MovuFlowHelper.Normalize(notification.Payload.Id);
        if (string.IsNullOrWhiteSpace(payloadId))
        {
            context.AddTrace($"Skipped webhook notification '{notificationType}' because payload.id was missing.", level: "Warning");
            return BuildSkippedResult(notificationType, executedAtUtc);
        }

        var tanum = RemoveToPrefix(payloadId);
        context.AddTrace(
            "Mapped OrderLineCancelled notification to SAP WMCA cancellation payload",
            data: new Dictionary<string, string>
            {
                ["notificationType"] = notificationType,
                ["orderLineId"] = tanum
            });

        var idoc = BuildWmcaIdoc(tanum, notification, executedAtUtc);
        var idocXml = SerializeWmcaIdoc(idoc);
        context.StoreArtifact("mappedWmcaIdocXml", idocXml, "application/xml");

        var (claimCheckReference, claimCheckFullFilePath) = await MovuFlowHelper.UploadMappedPayloadClaimCheckAsync(
            blobStorageGateway,
            _storageOptions,
            context,
            FlowKey,
            executedAtUtc,
            idocXml,
            MovuFlowHelper.ClaimCheckFileExtension,
            "application/xml",
            "Sending mapped WMCAID01 payload to blob storage",
            "Mapped WMCAID01 payload written to blob storage",
            cancellationToken);

       
        context.SetServiceBusReturnProperties(new ServiceBusProperties(
            Domain: "SAP",
            Action: "Send",
            Service: "IDocAsync",
            Version: "1.0",
            TopicName: MovuFlowHelper.BuildIntegrationTopicName(configuration),
            MessageType: BasicType));

        return new MovuWmcaToSapWmcaFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            NotificationType = notificationType,
            Content = new ClaimCheckContent(
                claimCheckFullFilePath,
                claimCheckReference.FileName ?? string.Empty,
                ResolveBusinessFlow()),
            ExecutedAtUtc = executedAtUtc
        };
    }

    private static WmcaSendIdoc BuildWmcaIdoc(string tanum, WebhookNotification notification, DateTimeOffset fallbackTimestamp)
    {
        var timestamp = ParseTimestampOrFallback(notification.TimeStamp, fallbackTimestamp);
        var referenceMessage = MovuFlowHelper.FirstNonEmpty(notification.NotificationId, notification.NotificationsId, notification.Payload?.Id) ?? string.Empty;

        return new WmcaSendIdoc
        {
            IdocData = new WmcaSendIdocData
            {
                ControlRecord = new WmcaSendControlRecord
                {
                    Segment = "1",
                    TabNam = "EDI_DC40",
                    Mandt = "100",
                    DocNum = string.Empty,
                    Direct = "2",
                    MessageType = MessageType,
                    IdocType = BasicType,
                    StandardMessageType = MessageType,
                    SenderPartnerType = SenderPartnerType,
                    SenderPartner = SenderPartnerName,
                    CreatedOn = timestamp.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                    CreatedAt = timestamp.ToString("HHmmss", CultureInfo.InvariantCulture),
                    ReferenceMessage = referenceMessage,
                    ArchiveKey = PendingCorrelation
                },
                Header = new WmcaSendCancellationHeaderSegment
                {
                    Segment = "1",
                    WarehouseNumber = WarehouseNumber,
                    TransferOrderNumber = tanum,
                    CancellationConfirmed = YesFlag,
                    Item = new WmcaSendCancellationItemSegment
                    {
                        Segment = "1",
                        TransferOrderItem = FixedItemPosition
                    }
                }
            }
        };
    }

    private static DateTimeOffset ParseTimestampOrFallback(string? value, DateTimeOffset fallback) =>
        DateTimeOffset.TryParse(value, out var parsed) ? parsed : fallback;

    private static string SerializeWmcaIdoc(WmcaSendIdoc idoc)
    {
        var serializer = new XmlSerializer(typeof(WmcaSendIdoc));
        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add("ns0", WmcaSendIdoc.SendNamespace);
        namespaces.Add("ns1", WmcaSendIdoc.TypesNamespace);
        namespaces.Add("ns2", WmcaSendIdoc.CommonNamespace);

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        using var xmlWriter = XmlWriter.Create(writer, new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            Indent = true
        });

        serializer.Serialize(xmlWriter, idoc, namespaces);
        return writer.ToString();
    }

    private static string? NormalizeNotificationType(WebhookNotification? notification)
    {
        return MovuFlowHelper.FirstNonEmpty(notification?.NotificationType, notification?.NotificationsType);
    }

    private static string RemoveToPrefix(string value)
    {
        var trimmed = value.Trim();

        if (trimmed.StartsWith("TO", StringComparison.OrdinalIgnoreCase))
        {
            var normalized = trimmed[2..].TrimStart('-', '_', '/', ' ');
            return string.IsNullOrWhiteSpace(normalized) ? trimmed : normalized;
        }

        return trimmed;
    }

    private string ResolveBusinessFlow() => MovuFlowHelper.ResolveBusinessFlow(configuration, DefaultBusinessFlow);

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(WebhookNotification? notification, string notificationType)
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["flowKey"] = FlowExecutionKeys.MovuOrderNotificationToSapWmcato,
            ["BusinessProcessId1Type"] = "notificationType",
            ["BusinessProcessId1"] = notificationType,
            ["BusinessProcessId2Type"] = "notificationId",
            ["BusinessProcessId2"] = MovuFlowHelper.FirstNonEmpty(notification?.NotificationId, notification?.NotificationsId) ?? string.Empty,
            ["BusinessProcessId3Type"] = "payloadId",
            ["BusinessProcessId3"] = notification?.Payload?.Id ?? string.Empty,
            ["BusinessProcessId4Type"] = "orderId",
            ["BusinessProcessId4"] = notification?.Payload?.Order ?? string.Empty,
            ["BusinessProcessId5Type"] = "handlingUnitId",
            ["BusinessProcessId5"] = notification?.Payload?.HandlingUnitId ?? string.Empty
        };
    }

    private static MovuWmcaToSapWmcaFlowResult BuildSkippedResult(string notificationType, DateTimeOffset executedAtUtc)
    {
        return new MovuWmcaToSapWmcaFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            NotificationType = notificationType,
            Content = new ClaimCheckContent(string.Empty, string.Empty, string.Empty),
            ExecutedAtUtc = executedAtUtc
        };
    }
}
