namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed record SapOutWmtoid01ToMovuOrderFlowResult(
    bool Success,
    string? MovuOrderId,
    int OrderLineCount,
    DateTimeOffset ExecutedAtUtc);
