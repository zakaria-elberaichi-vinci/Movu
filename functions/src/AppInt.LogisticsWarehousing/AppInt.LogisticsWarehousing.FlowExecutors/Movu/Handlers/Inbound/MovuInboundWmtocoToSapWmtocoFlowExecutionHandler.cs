using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Xml;
using System.Xml.Serialization;
using AppInt.Common.FlowPlatform.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Sap;
using AppInt.Common.FlowPlatform.Services;
using AppInt.Common.FlowPlatform.Transformations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers.Inbound;

public sealed class MovuInboundWmtocoToSapWmtocoFlowExecutionHandler(
    IConfiguration configuration,
    IBlobStorageGateway blobStorageGateway,
    IOptions<MapperStorageOptions> storageOptions)
    : FlowInputHandlerBase<CdmNotificationEnvelope, MovuWmtocoToSapWmtocoFlowResult>
{
    private const string WarehouseNumber = "112",
        TransferOrderItem = "0001",
        YesFlag = "X",
        RejectDestinationBin = "MOVUREJECT",
        DiscardDestinationBin = "MOVUDISCAR",
        PendingCorrelation = "PENDING_CORRELATION";

    private const string HandlingUnitDiscardedNotificationType = "HandlingUnitDiscarded";
    private const string SenderPartnerType = "LS", SenderPartnerName = "BEMOVU1120", MessageType = "WMTOCO", BasicType = "WMTCID03";

    private static readonly HashSet<string> SupportedNotificationTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "OrderLineFinished",
        "OrderLineProcessed",
        "OrderLineRejected",
        "HandlingUnitDiscarded"
    };

    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuWmtocoToSapWmtoco;
    public override string DisplayName => "Map Movu webhook notifications to SAP WMTOCO confirmation IDOC";
    public override string Version => "1.0.0";

    public override async Task<MovuWmtocoToSapWmtocoFlowResult> HandleAsync(CdmNotificationEnvelope input, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        var notification = input.Notification;
        var notificationType = GetNotificationType(notification);

        context.StoreArtifact("incomingWebhookPayload", JsonSerializer.Serialize(input), "application/json");
        context.SetTrackedProperties(BuildTrackedProperties(notificationType));

        TraceInputReceived(context, notificationType);
        var idocDocument = TransformNotification(notification, context);
        var confirmationCount = idocDocument is null ? 0 : 1;
        TraceTransformComplete(context, confirmationCount);

        if (idocDocument is null)
        {
            context.AddTrace("No WMTOCO mappings were produced. Flow ended gracefully without blob upload or service bus dispatch.");
            return BuildSkippedResult(notificationType, executedAtUtc);
        }

        var (claimCheckReference, claimCheckFullFilePath) = await UploadIdocAsync(idocDocument, executedAtUtc, context, cancellationToken);

        return BuildResult(context, confirmationCount, notificationType, claimCheckReference, claimCheckFullFilePath, executedAtUtc);
    }

    private static WmtocoSendIdocData? TransformNotification(WebhookNotification? notification, FlowExecutionContext context)
    {
        if (notification is not null && TryMapNotification(notification, context, out var idocData))
        {
            return idocData;
        }

        return null;
    }

    private async Task<(BlobStorageReference Reference, string FullFilePath)> UploadIdocAsync(WmtocoSendIdocData idocData, DateTimeOffset executedAtUtc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var idocDocument = new WmtocoSendIdoc
        {
            IdocData = new List<WmtocoSendIdocData> { idocData }
        };
        var serializedIdocXml = SerializeWmtocoIdoc(idocDocument);
        context.StoreArtifact("mappedWmtocoIdocXml", serializedIdocXml, "application/xml");

        var sourceFileName = MovuFlowHelper.ResolveSourceFileName(context);
        var fileFriendlyFlowKey = MovuFlowHelper.GetFileFriendlyFlowKey(FlowKey);
        var storageAccount = _storageOptions.DefaultAccountName ?? throw new InvalidOperationException("Claim check storage account must be configured.");
        var claimCheckTarget = BlobStoragePathBuilder.BuildClaimCheckReference(storageAccount, MovuFlowHelper.ClaimCheckContainerName, fileFriendlyFlowKey, executedAtUtc, sourceFileName, MovuFlowHelper.ClaimCheckFolderPathPattern, MovuFlowHelper.ClaimCheckFileNamePattern, MovuFlowHelper.ClaimCheckFileExtension);

        TraceUploadStarted(context, claimCheckTarget);
        var claimCheckReference = await blobStorageGateway.WriteTextAsync(claimCheckTarget, MovuFlowHelper.ClaimCheckFileExtension, serializedIdocXml, "application/xml", cancellationToken);
        var claimCheckFullFilePath = MovuFlowHelper.EnsureLeadingSlash(claimCheckReference.FullFilePath);

        TraceUploadCompleted(context, claimCheckFullFilePath, claimCheckReference.FileName);
        return (claimCheckReference, claimCheckFullFilePath);
    }

    private MovuWmtocoToSapWmtocoFlowResult BuildResult(FlowExecutionContext context, int confirmationCount, string notificationTypes, BlobStorageReference claimCheck, string claimCheckFullFilePath, DateTimeOffset executedAtUtc)
    {
        context.SetServiceBusReturnProperties(new ServiceBusProperties(Domain: "SAP", Action: "Send", Service: "IDocAsync", Version: "1.0", TopicName: BuildIntegrationTopicName(), MessageType: BasicType));

        return new MovuWmtocoToSapWmtocoFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            ConfirmationCount = confirmationCount,
            NotificationType = notificationTypes,
            Content = new ClaimCheckContent(claimCheckFullFilePath, claimCheck.FileName!, ResolveBusinessFlow()),
            ExecutedAtUtc = executedAtUtc
        };
    }

    private MovuWmtocoToSapWmtocoFlowResult BuildSkippedResult(string notificationTypes, DateTimeOffset executedAtUtc)
    {
        return new MovuWmtocoToSapWmtocoFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            ConfirmationCount = 0,
            NotificationType = notificationTypes,
            Content = new ClaimCheckContent(string.Empty, string.Empty, ResolveBusinessFlow()),
            ExecutedAtUtc = executedAtUtc
        };
    }

    private static void TraceInputReceived(FlowExecutionContext context, string notificationTypes)
    {
        context.AddTrace("Received Movu webhook notification input", data: new Dictionary<string, string> { ["notificationType"] = notificationTypes });
        context.AddTrace("Transforming Movu webhook notifications to SAP WMTOCO confirmation IDOC");
    }

    private static void TraceTransformComplete(FlowExecutionContext context, int count)
    {
        if (count == 0) context.AddTrace("The webhook payload did not contain any supported notifications to transform into WMTOCO.", level: "Warning");
        context.AddTrace("Transformed Movu webhook notifications into SAP WMTOCO confirmation IDOC", data: new Dictionary<string, string> { ["confirmationCount"] = count.ToString() });
    }

    private static void TraceUploadStarted(FlowExecutionContext context, BlobStorageReference target) =>
        context.AddTrace("Sending transformed WMTOCO IDOC to blob storage", data: new Dictionary<string, string>
        {
            ["accountName"] = target.AccountName ?? string.Empty,
            ["container"] = target.Container ?? string.Empty,
            ["folderPath"] = target.FolderPath ?? string.Empty,
            ["fileName"] = target.FileName ?? string.Empty
        });

    private static void TraceUploadCompleted(FlowExecutionContext context, string filePath, string? fileName) =>
        context.AddTrace("Transformed WMTOCO IDOC written to blob storage", data: new Dictionary<string, string> { ["blobFilePath"] = filePath, ["blobFileName"] = fileName ?? string.Empty });

    private static string GetNotificationType(WebhookNotification? notification)
    {
        return (notification?.NotificationsType ?? notification?.NotificationType).NormalizeWhitespace() ?? string.Empty;
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(string notificationTypes) =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["flowKey"] = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
            ["BusinessProcessIdType1"] = "notificationType",
            ["BusinessProcessId1"] = notificationTypes,
            ["BusinessProcessIdType2"] = "flowKey",
            ["BusinessProcessId2"] = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
            ["BusinessProcessIdType3"] = "messageType",
            ["BusinessProcessId3"] = MessageType,
            ["BusinessProcessIdType4"] = "sourceSystem",
            ["BusinessProcessId4"] = "movu"
        };

    private static bool TryMapNotification(WebhookNotification notification, FlowExecutionContext context, out WmtocoSendIdocData idocData)
    {
        idocData = default!;
        var notificationType = (notification.NotificationsType ?? notification.NotificationType).NormalizeWhitespace();

        if (!SupportedNotificationTypes.Contains(notificationType))
        {
            context.AddTrace($"Skipped webhook notification with unsupported type '{FormatNotificationType(notificationType)}'.", level: "Warning");
            return false;
        }

        if (notification.Payload is null)
        {
            context.AddTrace($"Skipped webhook notification '{notificationType}' because the payload section was missing or invalid.", level: "Warning");
            return false;
        }

        var payloadId = notification.Payload.Id.NormalizeWhitespace();
        var order = notification.Payload.Order.NormalizeWhitespace();
        var handlingUnitId = notification.Payload.HandlingUnitId.NormalizeWhitespace();
        var referenceMessage = MovuFlowHelper.FirstNonEmpty((notification.NotificationsId ?? notification.NotificationId).NormalizeWhitespace(), payloadId, handlingUnitId) ?? string.Empty;
        var messageTimestamp = ParseTimestampOrUtcNow(notification.TimeStamp.NormalizeWhitespace());

        // Excel rule: segment E1LTCOX must be filled for type In AND for notificationType "HandlingUnitDiscarded"
        // => force HandlingUnitDiscarded into inbound mapping regardless of order prefix.
        if (string.Equals(notificationType, HandlingUnitDiscardedNotificationType, StringComparison.OrdinalIgnoreCase))
        {
            return TryMapInboundNotification(notificationType, payloadId, handlingUnitId, messageTimestamp, referenceMessage, context, out idocData);
        }

        if (order.StartsWith("I-", StringComparison.OrdinalIgnoreCase))
            return TryMapInboundNotification(notificationType, payloadId, handlingUnitId, messageTimestamp, referenceMessage, context, out idocData);

        if (order.StartsWith("O-", StringComparison.OrdinalIgnoreCase))
            return TryMapOutboundNotification(notificationType, payloadId, handlingUnitId, messageTimestamp, referenceMessage, context, out idocData);

        context.AddTrace($"Skipped webhook notification '{notificationType}' because payload.order '{order}' did not start with 'I-' or 'O-'.", level: "Warning");
        return false;
    }

    private static bool TryMapInboundNotification(
        string notificationType,
        string? payloadId,
        string? handlingUnitId,
        DateTimeOffset timestamp,
        string referenceMessage,
        FlowExecutionContext context,
        out WmtocoSendIdocData idocData)
    {
        idocData = default!;

        // Excel rule: E1LTCOX-LENUM = handlingUnitId OR payload/{id} for notificationType "HandlingUnitDiscarded"
        // User confirmed: priority handlingUnitId first, then payload.id
        var lenum = MovuFlowHelper.FirstNonEmpty(handlingUnitId, payloadId)?.NormalizeWhitespace();
        if (string.IsNullOrWhiteSpace(lenum))
        {
            context.AddTrace($"Skipped inbound webhook notification '{notificationType}' because payload.handlingUnitId and payload.id were missing.", level: "Warning");
            return false;
        }

        // Excel rule: remove 'TO-' for notificationType "HandlingUnitDiscarded"
        if (string.Equals(notificationType, HandlingUnitDiscardedNotificationType, StringComparison.OrdinalIgnoreCase))
        {
            lenum = NormalizeOutboundTransferOrderNumber(lenum);
        }

        // Excel rules for NLPLA:
        // - only fill MOVUREJECT for notificationType "OrderLineRejected"
        // - only fill MOVUDISCAR for notificationType "HandlingUnitDiscarded"
        string? destinationBin = null;
        if (string.Equals(notificationType, "OrderLineRejected", StringComparison.OrdinalIgnoreCase))
        {
            destinationBin = RejectDestinationBin;
        }
        else if (string.Equals(notificationType, HandlingUnitDiscardedNotificationType, StringComparison.OrdinalIgnoreCase))
        {
            destinationBin = DiscardDestinationBin;
        }

        idocData = new WmtocoSendIdocData
        {
            ControlRecord = CreateControlRecord(timestamp, referenceMessage),
            InboundStorageUnit = new WmtocoSendInboundStorageUnitSegment
            {
                Segment = "1",
                WarehouseNumber = WarehouseNumber,
                HandlingUnitId = lenum,
                StorageUnitConfirmed = YesFlag,
                DestinationBin = destinationBin
            }
        };
        return true;
    }

    private static bool TryMapOutboundNotification(string notificationType, string? transferOrderNumber, string? handlingUnitId, DateTimeOffset timestamp, string referenceMessage, FlowExecutionContext context, out WmtocoSendIdocData idocData)
    {
        idocData = default!;
        if (string.IsNullOrWhiteSpace(transferOrderNumber)) { context.AddTrace($"Skipped outbound webhook notification '{notificationType}' because payload.id was missing.", level: "Warning"); return false; }
        if (string.IsNullOrWhiteSpace(handlingUnitId)) { context.AddTrace($"Skipped outbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.", level: "Warning"); return false; }

        var outboundTransferOrderNumber = NormalizeOutboundTransferOrderNumber(transferOrderNumber);
        if (string.IsNullOrWhiteSpace(outboundTransferOrderNumber)) { context.AddTrace($"Skipped outbound webhook notification '{notificationType}' because payload.id did not contain a valid transfer order number.", level: "Warning"); return false; }

        idocData = new WmtocoSendIdocData
        {
            ControlRecord = CreateControlRecord(timestamp, referenceMessage),
            OutboundHu = new WmtocoSendOutboundHuSegment
            {
                Segment = "1",
                TransferOrderNumber = outboundTransferOrderNumber,
                TransferOrderItem = TransferOrderItem,
                SourceHandlingUnitId = handlingUnitId,
                DestinationHandlingUnitId = handlingUnitId,
                HandlingUnitConfirmed = YesFlag
            },
            OutboundHeader = new WmtocoSendOutboundHeaderSegment
            {
                Segment = "1",
                WarehouseNumber = WarehouseNumber,
                TransferOrderNumber = outboundTransferOrderNumber,
                Item = new WmtocoSendOutboundItemSegment
                {
                    TransferOrderItem = TransferOrderItem,
                    HandlingUnitId = handlingUnitId,
                    TransferOrderConfirmed = YesFlag
                }
            }
        };
        return true;
    }

    private static string FormatNotificationType(string? notificationType) => string.IsNullOrWhiteSpace(notificationType) ? "<empty>" : notificationType;

    private static WmtocoSendControlRecord CreateControlRecord(DateTimeOffset timestamp, string referenceMessage)
    {
        return new WmtocoSendControlRecord
        {
            Segment = "1",
            TabNam = "EDI_DC40",
            Mandt = "100",
            DocNum = string.Empty,
            Direct = "2",
            IdocType = BasicType,
            MessageType = MessageType,
            StandardMessageType = MessageType,
            SenderPartnerType = SenderPartnerType,
            SenderPartner = SenderPartnerName,
            CreatedOn = timestamp.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            CreatedAt = timestamp.ToString("HHmmss", CultureInfo.InvariantCulture),
            ReferenceMessage = referenceMessage,
            ArchiveKey = PendingCorrelation
        };
    }

    private static string SerializeWmtocoIdoc(WmtocoSendIdoc idoc)
    {
        var serializer = new XmlSerializer(typeof(WmtocoSendIdoc));
        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add(string.Empty, WmtocoSendIdoc.SendNamespace);

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        using var xmlWriter = XmlWriter.Create(writer, new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            Indent = false
        });
        serializer.Serialize(xmlWriter, idoc, namespaces);
        return writer.ToString();
    }

    private string BuildIntegrationTopicName() => MovuFlowHelper.BuildIntegrationTopicName(configuration);

    private string ResolveBusinessFlow() => MovuFlowHelper.ResolveBusinessFlow(configuration, SenderPartnerName.ToLowerInvariant());

    private static DateTimeOffset ParseTimestampOrUtcNow(string? value) => DateTimeOffset.TryParse(value, out var parsed) ? parsed : DateTimeOffset.UtcNow;

    private static string NormalizeOutboundTransferOrderNumber(string transferOrderNumber)
    {
        var trimmed = transferOrderNumber.Trim();
        if (!trimmed.StartsWith("TO", StringComparison.OrdinalIgnoreCase)) return trimmed;
        var normalized = trimmed[2..].TrimStart('-', '_', '/', ' ');
        return string.IsNullOrWhiteSpace(normalized) ? trimmed : normalized;
    }
}