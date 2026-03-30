namespace AppInt.LogisticsWarehousing.Mapper.FunctionApp.Infrastructure;

public interface IExecutionContextAccessor
{
    string CorrelationId { get; set; }

    string TraceId { get; set; }
}

public sealed class ExecutionContextAccessor : IExecutionContextAccessor
{
    private static readonly AsyncLocal<string?> CorrelationIdState = new();
    private static readonly AsyncLocal<string?> TraceIdState = new();

    public string CorrelationId
    {
        get => CorrelationIdState.Value ?? string.Empty;
        set => CorrelationIdState.Value = value;
    }

    public string TraceId
    {
        get => TraceIdState.Value ?? string.Empty;
        set => TraceIdState.Value = value;
    }
}

