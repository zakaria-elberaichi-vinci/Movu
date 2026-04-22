using System.Text.Json.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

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
