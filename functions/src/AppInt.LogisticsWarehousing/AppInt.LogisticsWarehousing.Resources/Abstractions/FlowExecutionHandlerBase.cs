using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Models;

namespace AppInt.LogisticsWarehousing.Resources.Abstractions;

/// <summary>
/// Base class for flow execution handlers that don't return a result.
/// </summary>
public abstract class FlowExecutionHandlerBase : IFlowExecutionHandler
{
    public abstract string FlowKey { get; }

    public abstract string DisplayName { get; }

    public virtual string Version => MapperPlatformMetadata.ContractVersion;

    public Type ResultType => typeof(void);

    public abstract Task HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken);

    async Task<object?> IFlowExecutionHandler.HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken)
    {
        await HandleAsync(context, cancellationToken);
        return null;
    }
}

/// <summary>
/// Base class for flow execution handlers that return a result of type <typeparamref name="TOutput"/>.
/// </summary>
public abstract class FlowExecutionHandlerBase<TOutput> : IFlowExecutionHandler<TOutput>
{
    public abstract string FlowKey { get; }

    public abstract string DisplayName { get; }

    public virtual string Version => MapperPlatformMetadata.ContractVersion;

    public Type ResultType => typeof(TOutput);

    public abstract Task<TOutput> HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken);

    async Task<object?> IFlowExecutionHandler.HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken)
    {
        return await HandleAsync(context, cancellationToken);
    }
}
