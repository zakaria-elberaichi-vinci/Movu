using AppInt.LogisticsWarehousing.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Resources.Models;

namespace AppInt.LogisticsWarehousing.Resources.Interfaces;

public abstract class MappingHandlerBase<TSource, TTarget> : IMappingHandler<TSource, TTarget>
{
    public abstract string MappingKey { get; }

    public abstract string DisplayName { get; }

    public abstract string SourceFormat { get; }

    public abstract IReadOnlyCollection<string> SupportedTargetFormats { get; }

    public virtual string Version => MapperPlatformMetadata.ContractVersion;

    public Type SourceType => typeof(TSource);

    public Type TargetType => typeof(TTarget);

    public abstract Task<TTarget> HandleAsync(TSource input, MappingExecutionContext context, CancellationToken cancellationToken);

    async Task<object?> IMappingHandler.HandleAsync(object input, MappingExecutionContext context, CancellationToken cancellationToken)
    {
        if (input is not TSource typedInput)
        {
            throw new MappingExecutionException(
                MappingKey,
                $"The mapping handler expected payload type '{typeof(TSource).Name}' but received '{input.GetType().Name}'.");
        }

        return await HandleAsync(typedInput, context, cancellationToken);
    }
}
