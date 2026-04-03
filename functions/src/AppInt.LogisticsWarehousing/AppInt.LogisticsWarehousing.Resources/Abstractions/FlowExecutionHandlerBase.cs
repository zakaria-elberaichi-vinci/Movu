using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Models;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Abstractions;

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
