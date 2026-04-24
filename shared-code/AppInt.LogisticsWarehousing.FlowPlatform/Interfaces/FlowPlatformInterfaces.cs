using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;
using AppInt.LogisticsWarehousing.FlowPlatform.Models;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;

public interface IFlowRequestContractParser
{
    Task<FlowExecutionRequest> ParseAsync(string requestBody, CancellationToken cancellationToken);
}

public interface IFlowExecutionDefinition
{
    string FlowKey { get; }

    string DisplayName { get; }

    Type ResultType { get; }

    string Version { get; }
}

public interface IFlowExecutionHandler
{
    string FlowKey { get; }

    string DisplayName { get; }

    string Version { get; }

    Type ResultType { get; }

    Task<object?> HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken);
}

public interface IFlowExecutionHandler<TOutput> : IFlowExecutionHandler
{
    new Task<TOutput> HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken);
}

public interface IFlowExecutionHandler<TInput, TOutput> : IFlowExecutionHandler<TOutput>
{
    Type InputType { get; }

    Task<TOutput> HandleAsync(TInput input, FlowExecutionContext context, CancellationToken cancellationToken);
}

public interface IFlowRegistry
{
    FlowExecutionRegistration Get(string flowKey);

    IReadOnlyCollection<IFlowExecutionDefinition> GetAll();
}

public interface IFlowExecutionService
{
    Task<FlowExecutionOutcome> ExecuteAsync(
        FlowExecutionRequest request,
        RequestExecutionMetadata executionMetadata,
        CancellationToken cancellationToken);
}

public interface IFlowResponseFactory
{
    FlowSuccessResponse CreateSuccess(
        FlowExecutionOutcome outcome,
        RequestExecutionMetadata executionMetadata);

    FlowErrorResponse CreateError(
        Exception exception,
        RequestExecutionMetadata executionMetadata,
        bool includeExceptionDetails);
}
