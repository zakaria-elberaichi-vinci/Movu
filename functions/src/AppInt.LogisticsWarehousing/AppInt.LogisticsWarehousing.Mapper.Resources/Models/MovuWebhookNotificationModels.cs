namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed class MovuWebhookNotificationDocument
{
    public IReadOnlyList<MovuWebhookNotification> Notifications { get; init; } = [];
}

public sealed class MovuWebhookNotification
{
    public string? NotificationsType { get; init; }

    public string? NotificationsId { get; init; }

    public string? TimeStamp { get; init; }

    public string? ContextType { get; init; }

    public MovuWebhookNotificationPayload Payload { get; init; } = new();
}

public sealed class MovuWebhookNotificationPayload
{
    public string? Id { get; init; }

    public string Order { get; init; } = string.Empty;

    public string? TerminalId { get; init; }

    public string? GateId { get; init; }

    public string HandlingUnitId { get; init; } = string.Empty;
}
