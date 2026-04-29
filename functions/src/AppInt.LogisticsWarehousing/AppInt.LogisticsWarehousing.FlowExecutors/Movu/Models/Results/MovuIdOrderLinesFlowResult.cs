namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed record MovuIdOrderLinesFlowResult(
    bool Success,
    string? MovuOrderId,
    int OrderLineCount,
    DateTimeOffset ExecutedAtUtc);
