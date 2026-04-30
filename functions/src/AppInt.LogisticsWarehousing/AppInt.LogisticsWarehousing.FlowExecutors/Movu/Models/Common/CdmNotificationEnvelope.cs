using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

public sealed class CdmNotificationEnvelope
{
    public required CdmNotification Notification { get; init; }

    public string VersionId { get; init; } = "1";

    public string CollectionName { get; init; } = "notifications";
}

public sealed class CdmNotification
{
    public string? NotificationType { get; init; }

    public string? NotificationId { get; init; }

    public string? TimeStamp { get; init; }

    public string? ContextType { get; init; }

    public WebhookNotificationPayload? Payload { get; init; }
}

