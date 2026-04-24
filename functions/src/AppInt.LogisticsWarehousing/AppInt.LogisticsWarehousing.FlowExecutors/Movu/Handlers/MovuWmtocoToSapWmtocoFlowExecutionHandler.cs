using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Services;
using AppInt.LogisticsWarehousing.Resources.Transformations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

public sealed class MovuWmtocoToSapWmtocoFlowExecutionHandler(
    IConfiguration configuration,
    IBlobStorageGateway blobStorageGateway,
    IOptions<MapperStorageOptions> storageOptions)
    : FlowInputHandlerBase<WebhookNotificationEnvelope, MovuWmtocoToSapWmtocoFlowResult>
{
    private const string InboundStorageUnitSegment = "E2LTCOX002", OutboundHuSegment = "E2LCOHU000", OutboundHeaderSegment = "E2LTCOH003", OutboundItemSegment = "E2LTCOI004";
    private const string WarehouseNumber = "112", TransferOrderItem = "0001", YesFlag = "X", RejectDestinationBin = "MOVUREJECT", PendingCorrelation = "PENDING_CORRELATION";
    private const string SenderPartnerType = "LS", SenderPartnerName = "BEMOVU1120", MessageType = "WMTOCO", BasicType = "WMTCID03";

    private static readonly XNamespace SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send";
    private static readonly XNamespace TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750";
    private static readonly XNamespace CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";
    private static readonly HashSet<string> SupportedNotificationTypes = new(StringComparer.OrdinalIgnoreCase) { "OrderLineFinished", "OrderLineProcessed", "OrderLineRejected" };

    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuWmtocoToSapWmtoco;
    public override string DisplayName => "Map Movu webhook notifications to SAP WMTOCO confirmation IDOC";
    public override string Version => "1.0.0";

    public override async Task<MovuWmtocoToSapWmtocoFlowResult> HandleAsync(WebhookNotificationEnvelope input, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        var notificationTypes = GetNotificationTypes(input);

        context.SetTrackedProperties(BuildTrackedProperties(notificationTypes));
        
        TraceInputReceived(context, notificationTypes);
        var idocDocuments = TransformNotifications(input, context);
        TraceTransformComplete(context, idocDocuments.Count);

        if (idocDocuments.Count == 0)
        {
            context.AddTrace("No WMTOCO mappings were produced. Flow ended gracefully without blob upload or service bus dispatch.");
            return BuildSkippedResult(notificationTypes, executedAtUtc);
        }

        var (serializedIdocXml, claimCheckReference, claimCheckFullFilePath) = await UploadIdocAsync(idocDocuments, executedAtUtc, context, cancellationToken);

        return BuildResult(context, idocDocuments.Count, notificationTypes, serializedIdocXml, claimCheckReference, claimCheckFullFilePath, executedAtUtc);
    }

    private List<XElement> TransformNotifications(WebhookNotificationEnvelope input, FlowExecutionContext context)
    {
        var idocDocuments = new List<XElement>();
        foreach (var notification in EnumerateNotifications(input))
        {
            if (TryMapNotification(notification, context, out var idocData))
            {
                idocDocuments.Add(idocData);
            }
        }
        return idocDocuments;
    }

    private async Task<(string SerializedXml, BlobStorageReference Reference, string FullFilePath)> UploadIdocAsync(List<XElement> idocDocuments, DateTimeOffset executedAtUtc, FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var idocDocument = new XDocument(new XElement(SendNamespace + "Send", idocDocuments));
        var serializedIdocXml = idocDocument.ToString(SaveOptions.DisableFormatting);

        var sourceFileName = MovuFlowHelper.ResolveSourceFileName(context);
        var fileFriendlyFlowKey = MovuFlowHelper.GetFileFriendlyFlowKey(FlowKey);
        var storageAccount = _storageOptions.DefaultAccountName ?? throw new InvalidOperationException("Claim check storage account must be configured.");
        var claimCheckTarget = BlobStoragePathBuilder.BuildClaimCheckReference(storageAccount, MovuFlowHelper.ClaimCheckContainerName, fileFriendlyFlowKey, executedAtUtc, sourceFileName, MovuFlowHelper.ClaimCheckFolderPathPattern, MovuFlowHelper.ClaimCheckFileNamePattern, MovuFlowHelper.ClaimCheckFileExtension);

        TraceUploadStarted(context, claimCheckTarget);
        var claimCheckReference = await blobStorageGateway.WriteTextAsync(claimCheckTarget, MovuFlowHelper.ClaimCheckFileExtension, serializedIdocXml, "application/xml", cancellationToken);
        var claimCheckFullFilePath = MovuFlowHelper.EnsureLeadingSlash(claimCheckReference.FullFilePath);

        TraceUploadCompleted(context, claimCheckFullFilePath, claimCheckReference.FileName);
        return (serializedIdocXml, claimCheckReference, claimCheckFullFilePath);
    }

    private MovuWmtocoToSapWmtocoFlowResult BuildResult(FlowExecutionContext context, int confirmationCount, string notificationTypes, string serializedIdocXml, BlobStorageReference claimCheck, string claimCheckFullFilePath, DateTimeOffset executedAtUtc)
    {
        context.SetServiceBusReturnProperties(new ServiceBusProperties(Domain: "SAP", Action: "Send", Service: "IDocAsync", Version: "1.0", TopicName: BuildIntegrationTopicName(), MessageType: BasicType));

        return new MovuWmtocoToSapWmtocoFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            ConfirmationCount = confirmationCount,
            NotificationType = notificationTypes,
            IdocXml = serializedIdocXml,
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
            IdocXml = string.Empty,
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

    private static IEnumerable<WebhookNotification> EnumerateNotifications(WebhookNotificationEnvelope input)
    {
        if (input.Notifications is { Count: > 0 }) { foreach (var notification in input.Notifications) if (notification is not null) yield return notification; yield break; }
        if (!string.IsNullOrWhiteSpace(input.NotificationsType) || !string.IsNullOrWhiteSpace(input.NotificationType) || input.Payload is not null)
            yield return new WebhookNotification { NotificationsType = input.NotificationsType ?? input.NotificationType, NotificationsId = input.NotificationsId ?? input.NotificationId, TimeStamp = input.TimeStamp, ContextType = input.ContextType, Payload = input.Payload };
    }

    private static string GetNotificationTypes(WebhookNotificationEnvelope input)
    {
        var notificationTypes = EnumerateNotifications(input)
            .Select(notification => (notification.NotificationsType ?? notification.NotificationType).NormalizeWhitespace())
            .Where(static notificationType => !string.IsNullOrWhiteSpace(notificationType))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        
        return notificationTypes.Length == 0 ? string.Empty : string.Join(",", notificationTypes);
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(string notificationTypes) =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["BusinessProcessIdType1"] = "notificationType",
            ["BusinessProcessId1"] = notificationTypes,
            ["BusinessProcessIdType2"] = "flowKey",
            ["BusinessProcessId2"] = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
            ["BusinessProcessIdType3"] = "messageType",
            ["BusinessProcessId3"] = MessageType,
            ["BusinessProcessIdType4"] = "sourceSystem",
            ["BusinessProcessId4"] = "movu"
        };

    private static bool TryMapNotification(WebhookNotification notification, FlowExecutionContext context, out XElement idocData)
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

        var transferOrderNumber = notification.Payload.Id.NormalizeWhitespace();
        var order = notification.Payload.Order.NormalizeWhitespace();
        var handlingUnitId = notification.Payload.HandlingUnitId.NormalizeWhitespace();
        var referenceMessage = MovuFlowHelper.FirstNonEmpty((notification.NotificationsId ?? notification.NotificationId).NormalizeWhitespace(), transferOrderNumber, handlingUnitId) ?? string.Empty;
        var messageTimestamp = ParseTimestampOrUtcNow(notification.TimeStamp.NormalizeWhitespace());
        var segments = new List<object> { CreateControlRecord(messageTimestamp, referenceMessage) };

        if (order.StartsWith("I-", StringComparison.OrdinalIgnoreCase))
            return TryMapInboundNotification(notificationType, handlingUnitId, segments, context, out idocData);

        if (order.StartsWith("O-", StringComparison.OrdinalIgnoreCase))
            return TryMapOutboundNotification(notificationType, transferOrderNumber, handlingUnitId, segments, context, out idocData);

        context.AddTrace($"Skipped webhook notification '{notificationType}' because payload.order '{order}' did not start with 'I-' or 'O-'.", level: "Warning");
        return false;
    }

    private static bool TryMapInboundNotification(string notificationType, string? handlingUnitId, List<object> segments, FlowExecutionContext context, out XElement idocData)
    {
        idocData = default!;
        if (string.IsNullOrWhiteSpace(handlingUnitId)) { context.AddTrace($"Skipped inbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.", level: "Warning"); return false; }
        segments.Add(CreateDefinitionSegment(InboundStorageUnitSegment,
            CreateTypesElement("LGNUM", WarehouseNumber),
            CreateTypesElement("LENUM", handlingUnitId),
            CreateTypesElement("SQUIT", YesFlag),
            CreateOptionalTypesElement("NLPLA", string.Equals(notificationType, "OrderLineRejected", StringComparison.OrdinalIgnoreCase) ? RejectDestinationBin : null)));
        idocData = new XElement(SendNamespace + "idocData", segments);
        return true;
    }

    private static bool TryMapOutboundNotification(string notificationType, string? transferOrderNumber, string? handlingUnitId, List<object> segments, FlowExecutionContext context, out XElement idocData)
    {
        idocData = default!;
        if (string.IsNullOrWhiteSpace(transferOrderNumber)) { context.AddTrace($"Skipped outbound webhook notification '{notificationType}' because payload.id was missing.", level: "Warning"); return false; }
        if (string.IsNullOrWhiteSpace(handlingUnitId)) { context.AddTrace($"Skipped outbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.", level: "Warning"); return false; }

        var outboundTransferOrderNumber = NormalizeOutboundTransferOrderNumber(transferOrderNumber);
        if (string.IsNullOrWhiteSpace(outboundTransferOrderNumber)) { context.AddTrace($"Skipped outbound webhook notification '{notificationType}' because payload.id did not contain a valid transfer order number.", level: "Warning"); return false; }

        segments.Add(CreateDefinitionSegment(OutboundHuSegment,
            CreateTypesElement("TANUM", outboundTransferOrderNumber),
            CreateTypesElement("TAPOS", TransferOrderItem),
            CreateTypesElement("VONHU", handlingUnitId),
            CreateTypesElement("NACHU", handlingUnitId),
            CreateTypesElement("HUENT", YesFlag)));
        segments.Add(CreateDefinitionSegment(OutboundHeaderSegment,
            CreateTypesElement("LGNUM", WarehouseNumber),
            CreateTypesElement("TANUM", outboundTransferOrderNumber),
            CreateDefinitionSegment(OutboundItemSegment,
                CreateTypesElement("TAPOS", TransferOrderItem),
                CreateTypesElement("LENUM", handlingUnitId),
                CreateTypesElement("VQUIT", YesFlag))));
        idocData = new XElement(SendNamespace + "idocData", segments);
        return true;
    }

    private static string FormatNotificationType(string? notificationType) => string.IsNullOrWhiteSpace(notificationType) ? "<empty>" : notificationType;

    private static XElement CreateControlRecord(DateTimeOffset timestamp, string referenceMessage)
    {
        var controlRecord = new XElement(TypesNamespace + "EDI_DC40",
            CreateCommonElement("TABNAM", "EDI_DC40"), CreateCommonElement("MANDT", "100"), CreateCommonElement("DOCNUM", string.Empty), CreateCommonElement("DIRECT", "2"),
            CreateCommonElement("IDOCTYP", BasicType), CreateCommonElement("MESTYP", MessageType), CreateCommonElement("STDMES", MessageType), CreateCommonElement("SNDPRT", SenderPartnerType),
            CreateCommonElement("SNDPRN", SenderPartnerName), CreateCommonElement("CREDAT", timestamp.ToString("yyyyMMdd")), CreateCommonElement("CRETIM", timestamp.ToString("HHmmss")),
            CreateCommonElement("REFMES", referenceMessage), CreateCommonElement("ARCKEY", PendingCorrelation));
        controlRecord.SetAttributeValue("SEGMENT", "1");
        return controlRecord;
    }

    private static XElement CreateDefinitionSegment(string name, params object?[] content) => new(TypesNamespace + name, content.Where(static item => item is not null));

    private static XElement CreateTypesElement(string name, string value) => new(TypesNamespace + name, value);

    private static XElement? CreateOptionalTypesElement(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null : CreateTypesElement(name, value);

    private static XElement CreateCommonElement(string name, string value) => new(CommonNamespace + name, value);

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
