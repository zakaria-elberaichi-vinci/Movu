namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;

public sealed record MovuUpdateHandlingUnitStorageProfileFlowResult(
    bool Success,
    int UpdatedHandlingUnitCount,
    string RequestPayload,
    string? ResponsePayload,
    DateTimeOffset ExecutedAtUtc);
