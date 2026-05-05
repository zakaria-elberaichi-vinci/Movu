namespace AppInt.LogisticsWarehousing.FlowExecutors.Example.Models.Results;

public sealed class XsltTransformationTestFlowResult
{
    public bool Success { get; init; }

    public required string TransformedXml { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }
}
