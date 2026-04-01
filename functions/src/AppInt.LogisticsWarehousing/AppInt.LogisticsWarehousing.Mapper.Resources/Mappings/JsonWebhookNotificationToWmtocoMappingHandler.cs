using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class JsonWebhookNotificationToWmtocoMappingHandler : MappingHandlerBase<WebhookNotificationEnvelope, WmtocoWebhookResult>
{
    private const string WarehouseNumber = "112";
    private const string TransferOrderItem = "0001";
    private const string YesFlag = "X";
    private const string RejectDestinationBin = "MOVUREJECT";

    // Only these webhook notification types are mapped to WMTOCO according to the business sheet.
    private static readonly HashSet<string> SupportedNotificationTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "OrderLineFinished",
        "OrderLineProcessed",
        "OrderLineRejected"
    };

    public override string MappingKey => MappingKeys.JsonWebhookNotificationToWmtoco;

    public override Task<WmtocoWebhookResult> HandleAsync(
        WebhookNotificationEnvelope input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var confirmations = new List<WmtocoTransferOrderConfirmation>();

        foreach (var notification in EnumerateNotifications(input))
        {
            if (TryMapNotification(notification, context, out var confirmation))
            {
                confirmations.Add(confirmation);
            }
        }

        if (confirmations.Count == 0)
        {
            context.AddWarning("The webhook payload did not contain any supported notifications to map to WMTOCO.");
        }

        return Task.FromResult(new WmtocoWebhookResult(
            "WMTOCO",
            "WMTCID03",
            confirmations));
    }

    private static IEnumerable<WebhookNotification> EnumerateNotifications(WebhookNotificationEnvelope input)
    {
        // The payload can either contain a notifications array or a single notification at the root level.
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

        if (!string.IsNullOrWhiteSpace(input.NotificationsType) || input.Payload is not null)
        {
            yield return new WebhookNotification
            {
                NotificationsType = input.NotificationsType,
                NotificationsId = input.NotificationsId,
                TimeStamp = input.TimeStamp,
                ContextType = input.ContextType,
                Payload = input.Payload
            };
        }
    }

    private static bool TryMapNotification(
        WebhookNotification notification,
        MappingExecutionContext context,
        out WmtocoTransferOrderConfirmation confirmation)
    {
        confirmation = default!;

        var notificationType = notification.NotificationsType.NormalizeWhitespace();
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

        // Orders starting with I- are treated as inbound and only fill the E1LTCOX segment.
        if (order.StartsWith("I-", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(handlingUnitId))
            {
                context.AddWarning(
                    $"Skipped inbound webhook notification '{notificationType}' because payload.handlingUnitId was missing.");
                return false;
            }

            confirmation = new WmtocoTransferOrderConfirmation(
                new WmtocoStorageUnitConfirmationSegment(
                    WarehouseNumber,
                    handlingUnitId,
                    YesFlag,
                    string.Equals(notificationType, "OrderLineRejected", StringComparison.OrdinalIgnoreCase)
                        ? RejectDestinationBin
                        : null),
                null,
                null,
                null);

            return true;
        }

        // Orders starting with O- are treated as outbound and fill the HU, header and item segments.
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

            confirmation = new WmtocoTransferOrderConfirmation(
                null,
                new WmtocoHuDataSegment(
                    transferOrderNumber,
                    TransferOrderItem,
                    handlingUnitId,
                    handlingUnitId,
                    YesFlag),
                new WmtocoTransferOrderHeaderSegment(
                    WarehouseNumber,
                    transferOrderNumber),
                new WmtocoTransferOrderItemSegment(
                    TransferOrderItem,
                    handlingUnitId,
                    YesFlag));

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
}
