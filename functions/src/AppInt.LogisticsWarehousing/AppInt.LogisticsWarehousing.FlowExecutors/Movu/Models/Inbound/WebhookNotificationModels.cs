using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;

public abstract class WebhookNotificationBase
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NotificationsType { get; init; }

    public string? NotificationType { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NotificationsId { get; init; }

    public string? NotificationId { get; init; }

    public string? TimeStamp { get; init; }

    public string? ContextType { get; init; }

    public WebhookNotificationPayload? Payload { get; init; }
}

public sealed class WebhookNotificationEnvelope : WebhookNotificationBase
{
    public WebhookNotification? Notification { get; init; }

    public IReadOnlyList<WebhookNotification>? Notifications { get; init; }

    public string? VersionId { get; init; }

    public string? CollectionName { get; init; }
}

public sealed class WebhookNotification : WebhookNotificationBase
{
}

public sealed class WebhookNotificationPayload
{
    public string? Id { get; init; }

    public string? Order { get; init; }

    public string? TerminalId { get; init; }

    public string? GateId { get; init; }

    public string? HandlingUnitId { get; init; }
}
