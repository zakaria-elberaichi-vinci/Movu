namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed record MovuSapOrderToMovuOrderFlowResult(
    bool Success,
    string? MovuOrderId,
    int OrderLineCount,
    DateTimeOffset ExecutedAtUtc);
