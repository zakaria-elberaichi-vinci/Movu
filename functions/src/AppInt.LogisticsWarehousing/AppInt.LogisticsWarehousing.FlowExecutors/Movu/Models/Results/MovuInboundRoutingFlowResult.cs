using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed class MovuInboundRoutingFlowResult
{
    public bool Success { get; init; }

    public int TotalNotificationCount { get; init; }

    public int RoutedNotificationCount { get; init; }

    public int SkippedNotificationCount { get; init; }

    public required IReadOnlyList<MovuInboundRoutingDispatch> Dispatches { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }
}

public sealed class MovuInboundRoutingDispatch
{
    public required string Domain { get; init; }

    public required string Action { get; init; }

    public required string Service { get; init; }

    public required string Version { get; init; }

    public required string PartnerKey { get; init; }

    public required string NotificationType { get; init; }

    public required ClaimCheckContent Content { get; init; }
}
