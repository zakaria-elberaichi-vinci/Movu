namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed record MovuCancelOrderLineFlowResult(
    bool Success,
    string OrderId,
    string OrderLineId,
    DateTimeOffset ExecutedAtUtc);
