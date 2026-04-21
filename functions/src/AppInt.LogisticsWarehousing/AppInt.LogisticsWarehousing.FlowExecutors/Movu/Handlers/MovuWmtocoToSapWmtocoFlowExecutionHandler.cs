using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Inbound;
using AppInt.LogisticsWarehousing.Resources.Services;
using AppInt.LogisticsWarehousing.Resources.Transformations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;

public sealed class MovuWmtocoToSapWmtocoFlowExecutionHandler
    : FlowInputHandlerBase<WebhookNotificationEnvelope, MovuWmtocoToSapWmtocoFlowResult>
{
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
    private const string IntegrationTopicPrefix = "sbst-pubsub-app-integration-";
    private const string ClaimCheckContainerName = "movu-flow";
    private const string ClaimCheckFolderPathPattern = "{utcNow:yyyyMMdd}";
    private const string ClaimCheckFileNamePattern = "{guid:N}_{sourceFileNameWithoutExtension}";
    private const string ClaimCheckFileExtension = ".xml";
    private const string SourceFileNameMetadataKey = "sourceFileName";

    private static readonly XNamespace SendNamespace = "http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send";
    private static readonly XNamespace TypesNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750";
    private static readonly XNamespace CommonNamespace = "http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/";
    private static readonly HashSet<string> SupportedNotificationTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "OrderLineFinished",
        "OrderLineProcessed",
        "OrderLineRejected"
    };

    private readonly IConfiguration _configuration;
    private readonly IBlobStorageGateway _blobStorageGateway;
    private readonly MapperStorageOptions _storageOptions;

    public MovuWmtocoToSapWmtocoFlowExecutionHandler(
        IConfiguration configuration,
        IBlobStorageGateway blobStorageGateway,
        IOptions<MapperStorageOptions> storageOptions)
    {
        _configuration = configuration;
        _blobStorageGateway = blobStorageGateway;
        _storageOptions = storageOptions.Value;
    }

    public override string FlowKey => FlowExecutionKeys.MovuWmtocoToSapWmtoco;

    public override string DisplayName => "Map Movu webhook notifications to SAP WMTOCO confirmation IDOC";

    public override string Version => "1.0.0";

    public override async Task<MovuWmtocoToSapWmtocoFlowResult> HandleAsync(
        WebhookNotificationEnvelope input,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        var notificationTypes = GetNotificationTypes(input);
        context.SetTrackedProperties(BuildTrackedProperties(notificationTypes));
        context.AddTrace("Received Movu webhook notification input", data: new Dictionary<string, string>
        {
            ["notificationType"] = notificationTypes
        });

        context.AddTrace("Transforming Movu webhook notifications to SAP WMTOCO confirmation IDOC");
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
            context.AddTrace(
                "The webhook payload did not contain any supported notifications to transform into WMTOCO.",
                level: "Warning");
        }

        context.AddTrace("Transformed Movu webhook notifications into SAP WMTOCO confirmation IDOC", data: new Dictionary<string, string>
        {
            ["confirmationCount"] = idocDocuments.Count.ToString()
        });

        var idocDocument = new XDocument(
            new XElement(
                SendNamespace + "Send",
                idocDocuments));

        var serializedIdocXml = idocDocument.ToString(SaveOptions.DisableFormatting);
        var sourceFileName = ResolveSourceFileName(context);
        var claimCheckTarget = BlobStoragePathBuilder.BuildClaimCheckReference(
            _storageOptions.DefaultAccountName ?? throw new InvalidOperationException("Claim check storage account must be configured."),
            ClaimCheckContainerName,
            FlowKey,
            executedAtUtc,
            sourceFileName,
            ClaimCheckFolderPathPattern,
            ClaimCheckFileNamePattern,
            ClaimCheckFileExtension);
        context.AddTrace("Sending transformed WMTOCO IDOC to blob storage", data: new Dictionary<string, string>
        {
            ["accountName"] = claimCheckTarget.AccountName ?? string.Empty,
            ["container"] = claimCheckTarget.Container ?? string.Empty,
            ["folderPath"] = claimCheckTarget.FolderPath ?? string.Empty,
            ["fileName"] = claimCheckTarget.FileName ?? string.Empty
        });
        var claimCheckReference = await _blobStorageGateway.WriteTextAsync(
            claimCheckTarget,
            ClaimCheckFileExtension,
            serializedIdocXml,
            "application/xml",
            cancellationToken);
        var claimCheckFullFilePath = EnsureLeadingSlash(claimCheckReference.FullFilePath);

        context.AddTrace("Transformed WMTOCO IDOC written to blob storage", data: new Dictionary<string, string>
        {
            ["blobFilePath"] = claimCheckFullFilePath,
            ["blobFileName"] = claimCheckReference.FileName ?? string.Empty
        });

        return new MovuWmtocoToSapWmtocoFlowResult
        {
            Success = true,
            MessageType = MessageType,
            BasicType = BasicType,
            ConfirmationCount = idocDocuments.Count,
            NotificationType = notificationTypes,
            IdocXml = serializedIdocXml,
            Content = new ClaimCheckContent(
                claimCheckFullFilePath,
                claimCheckReference.FileName!,
                ResolveBusinessFlow()),
            ExecutedAtUtc = executedAtUtc,
            SBProps = new ServiceBusProperties(
                Domain: "SAP",
                Action: "Send",
                Service: "IDocAsync",
                Version: "1.0",
                TopicName: BuildIntegrationTopicName(),
                MessageType: BasicType)
        };
    }

    private static string EnsureLeadingSlash(string? fullFilePath)
    {
        if (string.IsNullOrWhiteSpace(fullFilePath))
        {
            return "/";
        }

        return fullFilePath.StartsWith('/')
            ? fullFilePath
            : $"/{fullFilePath}";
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

    private static string GetNotificationTypes(WebhookNotificationEnvelope input)
    {
        var notificationTypes = EnumerateNotifications(input)
            .Select(notification => (notification.NotificationsType ?? notification.NotificationType).NormalizeWhitespace())
            .Where(static notificationType => !string.IsNullOrWhiteSpace(notificationType))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return notificationTypes.Length == 0
            ? string.Empty
            : string.Join(",", notificationTypes);
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(string notificationTypes)
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["notificationType"] = notificationTypes,
            ["BusinessProcessIdType1"] = "notificationType",
            ["BusinessProcessId1"] = notificationTypes,
            ["messageType"] = MessageType,
            ["sourceSystem"] = "movu"
        };
    }

    private static bool TryMapNotification(
        WebhookNotification notification,
        FlowExecutionContext context,
        out XElement idocData)
    {
        idocData = default!;

        var notificationType = (notification.NotificationsType ?? notification.NotificationType).NormalizeWhitespace();
        if (!SupportedNotificationTypes.Contains(notificationType))
        {
            context.AddTrace(
                $"Skipped webhook notification with unsupported type '{FormatNotificationType(notificationType)}'.",
                level: "Warning");
            return false;
        }

        if (notification.Payload is null)
        {
            context.AddTrace(
                $"Skipped webhook notification '{notificationType}' because the payload section was missing or invalid.",
                level: "Warning");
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
                context.AddTrace(
                    $"Skipped inbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.",
                    level: "Warning");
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
                context.AddTrace(
                    $"Skipped outbound webhook notification '{notificationType}' because payload.id was missing.",
                    level: "Warning");
                return false;
            }

            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddTrace(
                    $"Skipped outbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.",
                    level: "Warning");
                return false;
            }

            var outboundTransferOrderNumber = NormalizeOutboundTransferOrderNumber(transferOrderNumber);
            if (string.IsNullOrWhiteSpace(outboundTransferOrderNumber))
            {
                context.AddTrace(
                    $"Skipped outbound webhook notification '{notificationType}' because payload.id did not contain a valid transfer order number.",
                    level: "Warning");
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

        context.AddTrace(
            $"Skipped webhook notification '{notificationType}' because payload.order '{order}' did not start with 'I-' or 'O-'.",
            level: "Warning");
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

    private string BuildIntegrationTopicName()
    {
        var environment = _configuration["environment"]?.Trim();
        if (string.IsNullOrWhiteSpace(environment))
        {
            throw new InvalidOperationException("environment configuration is missing.");
        }

        return $"{IntegrationTopicPrefix}{environment}01";
    }

    private string ResolveSourceFileName(FlowExecutionContext context)
    {
        foreach (var key in new[] { SourceFileNameMetadataKey, "originalFileName", "fileName" })
        {
            if (context.Metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return "mapped.xml";
    }

    private string ResolveBusinessFlow()
    {
        var businessFlow = _configuration["businessFlow"]?.Trim();
        if (!string.IsNullOrWhiteSpace(businessFlow))
        {
            return businessFlow;
        }

        return SenderPartnerName.ToLowerInvariant();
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
