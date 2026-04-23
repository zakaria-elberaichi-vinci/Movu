namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed record MovuCancelOrderLineFlowResult(
    bool Success,
    string OrderId,
    string OrderLineId,
    string RequestPayload,
    string? ResponsePayload,
    DateTimeOffset ExecutedAtUtc);
