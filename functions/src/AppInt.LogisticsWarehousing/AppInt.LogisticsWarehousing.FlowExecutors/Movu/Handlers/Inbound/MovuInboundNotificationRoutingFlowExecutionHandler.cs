using AppInt.Common.FlowPlatform.Abstractions;
using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers.Inbound;

public sealed class MovuInboundNotificationRoutingFlowExecutionHandler(
    IConfiguration configuration,
    IBlobStorageGateway blobStorageGateway,
    IOptions<MapperStorageOptions> storageOptions)
    : FlowInputHandlerBase<WebhookNotificationEnvelope, MovuInboundRoutingFlowResult>
{
    private const string DefaultBusinessFlow = "bemovu1120";
  private static readonly Dictionary<string, DispatchRoute> NotificationTypeToRoute = new(StringComparer.OrdinalIgnoreCase)
    {
    ["OrderLineFinished"] = new("movuInbound", "notificationTransformed", "orderWebhookNotification", "1.0", "movu-wmtoco"),
    ["OrderLineProcessed"] = new("movuInbound", "notificationTransformed", "orderWebhookNotification", "1.0", "movu-wmtoco"),
    ["OrderLineRejected"] = new("movuInbound", "notificationTransformed", "orderWebhookNotification", "1.0", "movu-wmtoco"),
    ["HandlingUnitDiscarded"] = new("movuInbound", "notificationTransformed", "handlingUnitWebhookNotification", "1.0", "movu-wmtoco"),

    ["OrderLineCancelled"] = new("movuInbound", "notificationTransformed", "orderCancellationWebhookNotification", "1.0", "movu-wmcato"),
    };

    private readonly MapperStorageOptions _storageOptions = storageOptions.Value;

    public override string FlowKey => FlowExecutionKeys.MovuInboundRouteNotifications;
    public override string DisplayName => "Route Movu inbound webhook notifications";
    public override string Version => "1.0.0";

    public override async Task<MovuInboundRoutingFlowResult> HandleAsync(
        WebhookNotificationEnvelope input,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var executedAtUtc = DateTimeOffset.UtcNow;
        context.StoreArtifact("incomingWebhookPayload", MovuJsonSerializer.Serialize(input), "application/json");

        var notifications = EnumerateNotifications(input).ToList();
        context.AddTrace(
            "Received Movu inbound webhook payload for notification routing",
            data: new Dictionary<string, string>
            {
                ["notificationCount"] = notifications.Count.ToString()
            });

        var dispatches = new List<MovuInboundRoutingDispatch>();
        var skippedCount = 0;

        for (var index = 0; index < notifications.Count; index++)
        {
            var notification = notifications[index];
            var notificationType = NormalizeNotificationType(notification);
            if (string.IsNullOrWhiteSpace(notificationType))
            {
                skippedCount++;
                context.AddTrace(
                    "Skipped webhook notification because notificationType was missing.",
                    level: "Warning");
                continue;
            }

            if (!NotificationTypeToRoute.TryGetValue(notificationType, out var route))
            {
                skippedCount++;
                context.AddTrace(
                    $"Skipped webhook notification with unsupported type '{notificationType}'.",
                    level: "Warning");
                continue;
            }

            if (notification.Payload is null)
            {
                skippedCount++;
                context.AddTrace(
                    $"Skipped webhook notification '{notificationType}' because payload was missing.",
                    level: "Warning");
                continue;
            }

            var cdmNotificationEnvelope = BuildCdmNotificationEnvelope(notification, notificationType);
            var routedPayload = MovuJsonSerializer.Serialize(cdmNotificationEnvelope);
            var routedArtifactKey = $"routedNotification_{(index + 1).ToString("D2")}_{MovuFlowHelper.GetFileFriendlyFlowKey(notificationType)}";
            context.StoreArtifact(routedArtifactKey, routedPayload, "application/json");

            context.AddTrace(
                "Routing supported inbound notification",
                data: new Dictionary<string, string>
                {
                    ["notificationType"] = notificationType,
                    ["domain"] = route.Domain,
                    ["action"] = route.Action,
                    ["service"] = route.Service,
                    ["version"] = route.Version
                });

            var (claimCheckReference, claimCheckFullFilePath) = await MovuFlowHelper.UploadMappedPayloadClaimCheckAsync(
                blobStorageGateway,
                _storageOptions,
                context,
                FlowKey,
                executedAtUtc,
                routedPayload,
                ".json",
                "application/json",
                "Sending transformed CDM notification to blob storage",
                "Transformed CDM notification written to blob storage",
                cancellationToken);

            dispatches.Add(new MovuInboundRoutingDispatch
            {
                Domain = route.Domain,
                Action = route.Action,
                Service = route.Service,
                Version = route.Version,
                PartnerKey = route.PartnerKey,
                NotificationType = notificationType,
                Content = new ClaimCheckContent(
                    claimCheckFullFilePath,
                    claimCheckReference.FileName ?? string.Empty,
                    ResolveBusinessFlow())
            });
        }

        context.SetTrackedProperties(BuildTrackedProperties(notifications, dispatches, skippedCount));
        context.AddTrace(
            "Completed inbound notification routing",
            data: new Dictionary<string, string>
            {
                ["totalNotifications"] = notifications.Count.ToString(),
                ["routedNotifications"] = dispatches.Count.ToString(),
                ["skippedNotifications"] = skippedCount.ToString()
            });

        return new MovuInboundRoutingFlowResult
        {
            Success = true,
            TotalNotificationCount = notifications.Count,
            RoutedNotificationCount = dispatches.Count,
            SkippedNotificationCount = skippedCount,
            Dispatches = dispatches,
            ExecutedAtUtc = executedAtUtc
        };
    }

    private string ResolveBusinessFlow() => MovuFlowHelper.ResolveBusinessFlow(configuration, DefaultBusinessFlow);

    private static IEnumerable<WebhookNotification> EnumerateNotifications(WebhookNotificationEnvelope input)
    {
        if (input.Notifications is { Count: > 0 })
        {
            foreach (var notification in input.Notifications)
            {
                yield return notification;
            }

            yield break;
        }

        if (input.Notification is not null)
        {
            yield return input.Notification;
            yield break;
        }

        if (!string.IsNullOrWhiteSpace(input.NotificationsType) ||
            !string.IsNullOrWhiteSpace(input.NotificationType) ||
            input.Payload is not null)
        {
            yield return new WebhookNotification
            {
                NotificationsType = input.NotificationsType,
                NotificationType = input.NotificationType,
                NotificationsId = input.NotificationsId,
                NotificationId = input.NotificationId,
                TimeStamp = input.TimeStamp,
                ContextType = input.ContextType,
                Payload = input.Payload
            };
        }
    }

    private static string? NormalizeNotificationType(WebhookNotification notification)
    {
        return MovuFlowHelper.Normalize(notification.NotificationsType)
               ?? MovuFlowHelper.Normalize(notification.NotificationType);
    }

    private static CdmNotificationEnvelope BuildCdmNotificationEnvelope(WebhookNotification notification, string notificationType)
    {
        return new CdmNotificationEnvelope
        {
            Notification = new WebhookNotification
            {
                NotificationType = notificationType,
                NotificationId = notification.NotificationId ?? notification.NotificationsId,
                TimeStamp = notification.TimeStamp,
                ContextType = notification.ContextType,
                Payload = notification.Payload
            }
        };
    }

    private static IReadOnlyDictionary<string, string> BuildTrackedProperties(
        IReadOnlyList<WebhookNotification> notifications,
        IReadOnlyList<MovuInboundRoutingDispatch> dispatches,
        int skippedCount)
    {
        var notificationTypes = notifications
            .Select(NormalizeNotificationType)
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var notificationIds = notifications
            .Select(notification => MovuFlowHelper.FirstNonEmpty(notification.NotificationId, notification.NotificationsId))
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var contextTypes = notifications
            .Select(notification => MovuFlowHelper.Normalize(notification.ContextType))
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var payloadIds = notifications
            .Select(notification => MovuFlowHelper.Normalize(notification.Payload?.Id))
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var orderIds = notifications
            .Select(notification => MovuFlowHelper.Normalize(notification.Payload?.Order))
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var handlingUnitIds = notifications
            .Select(notification => MovuFlowHelper.Normalize(notification.Payload?.HandlingUnitId))
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["flowKey"] = FlowExecutionKeys.MovuInboundRouteNotifications,
            ["BusinessProcessId1Type"] = "notificationTypes",
            ["BusinessProcessId1"] = string.Join(",", notificationTypes),
            ["BusinessProcessId2Type"] = "routedCount",
            ["BusinessProcessId2"] = dispatches.Count.ToString(),
            ["BusinessProcessId3Type"] = "skippedCount",
            ["BusinessProcessId3"] = skippedCount.ToString(),
            ["BusinessProcessId4Type"] = "notificationIds",
            ["BusinessProcessId4"] = string.Join(",", notificationIds),
            ["BusinessProcessId5Type"] = "contextTypes",
            ["BusinessProcessId5"] = string.Join(",", contextTypes),
            ["BusinessProcessId6Type"] = "payloadIds",
            ["BusinessProcessId6"] = string.Join(",", payloadIds),
            ["BusinessProcessId7Type"] = "orderIds",
            ["BusinessProcessId7"] = string.Join(",", orderIds),
            ["BusinessProcessId8Type"] = "handlingUnitIds",
            ["BusinessProcessId8"] = string.Join(",", handlingUnitIds)
        };
    }

    private sealed record DispatchRoute(
        string Domain,
        string Action,
        string Service,
        string Version,
        string PartnerKey);
}
