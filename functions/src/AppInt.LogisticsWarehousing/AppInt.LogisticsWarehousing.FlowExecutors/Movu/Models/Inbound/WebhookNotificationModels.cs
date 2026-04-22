using System.Text.Json.Serialization;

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

public sealed class MovuWmtocoToSapWmtocoFlowResult
{
    public bool Success { get; init; }

    public required string MessageType { get; init; }

    public required string BasicType { get; init; }

    public int ConfirmationCount { get; init; }

    public string? NotificationType { get; init; }

    public required string IdocXml { get; init; }

    public required ClaimCheckContent Content { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }

    [JsonPropertyName("sBProps")]
    public required ServiceBusProperties SBProps { get; init; }
}

public sealed class MovuHandlingUnitsZsaldiFlowResult
{
    public bool Success { get; init; }

    public required string MessageType { get; init; }

    public required string BasicType { get; init; }

    public int RecordCount { get; init; }

    public required string IdocXml { get; init; }

    public required ClaimCheckContent Content { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }

    [JsonPropertyName("sBProps")]
    public required ServiceBusProperties SBProps { get; init; }
}

public sealed record ClaimCheckContent(
    [property: JsonPropertyName("blob-filePath")] string BlobFilePath,
    [property: JsonPropertyName("blob-fileName")] string BlobFileName,
    [property: JsonPropertyName("businessFlow")] string BusinessFlow);

public sealed record ServiceBusProperties(
    string Domain,
    string Action,
    string Service,
    string Version,
    string TopicName,
    string MessageType);
