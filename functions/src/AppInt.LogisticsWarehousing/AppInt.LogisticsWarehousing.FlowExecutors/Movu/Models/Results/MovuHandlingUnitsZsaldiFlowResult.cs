using System.Text.Json.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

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
