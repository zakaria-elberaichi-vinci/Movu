namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;

public sealed class WebhookNotificationEnvelope
{
    public IReadOnlyList<WebhookNotification>? Notifications { get; init; }

    public string? NotificationsType { get; init; }

    public string? NotificationType { get; init; }

    public string? NotificationsId { get; init; }

    public string? NotificationId { get; init; }

    public string? TimeStamp { get; init; }

    public string? ContextType { get; init; }

    public WebhookNotificationPayload? Payload { get; init; }
}

public sealed class WebhookNotification
{
    public string? NotificationsType { get; init; }

    public string? NotificationType { get; init; }

    public string? NotificationsId { get; init; }

    public string? NotificationId { get; init; }

    public string? TimeStamp { get; init; }

    public string? ContextType { get; init; }

    public WebhookNotificationPayload? Payload { get; init; }
}

public sealed class WebhookNotificationPayload
{
    public string? Id { get; init; }

    public string? Order { get; init; }

    public string? TerminalId { get; init; }

    public string? GateId { get; init; }

    public string? HandlingUnitId { get; init; }
}
