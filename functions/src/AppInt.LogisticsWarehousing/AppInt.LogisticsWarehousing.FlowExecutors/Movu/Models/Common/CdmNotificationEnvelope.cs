using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

public sealed class CdmNotificationEnvelope
{
    public required WebhookNotification Notification { get; init; }

    public string VersionId { get; init; } = "1";

    public string CollectionName { get; init; } = "notifications";
}
