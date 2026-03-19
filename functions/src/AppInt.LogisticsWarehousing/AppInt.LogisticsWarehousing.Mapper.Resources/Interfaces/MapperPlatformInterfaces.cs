using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;

public interface IRequestContractParser
{
    Task<MappingExecutionRequest> ParseAsync(string requestBody, CancellationToken cancellationToken);
}

public interface IMappingDefinition
{
    string MappingKey { get; }

    string DisplayName { get; }

    string SourceFormat { get; }

    string TargetFormat { get; }

    Type SourceType { get; }

    Type TargetType { get; }

    string Version { get; }
}

public interface IMappingHandler
{
    string MappingKey { get; }

    Type SourceType { get; }

    Type TargetType { get; }

    Task<object?> HandleAsync(object input, MappingExecutionContext context, CancellationToken cancellationToken);
}

public interface IMappingHandler<TSource, TTarget> : IMappingHandler
{
    Task<TTarget> HandleAsync(TSource input, MappingExecutionContext context, CancellationToken cancellationToken);
}

public interface IMappingRegistry
{
    MappingRegistration Get(string mappingKey);

    IReadOnlyCollection<IMappingDefinition> GetAll();
}

public interface IFormatReader
{
    string Format { get; }

    Task<object> ReadAsync(string payload, CancellationToken cancellationToken);
}

public interface IFormatWriter
{
    string Format { get; }

    object? Write(object? value, Type declaredType);
}

public interface IMappingExecutionService
{
    Task<MappingExecutionOutcome> ExecuteAsync(
        MappingExecutionRequest request,
        RequestExecutionMetadata executionMetadata,
        CancellationToken cancellationToken);
}

public interface IResponseFactory
{
    MappingSuccessResponse CreateSuccess(
        MappingExecutionOutcome outcome,
        RequestExecutionMetadata executionMetadata);

    MappingErrorResponse CreateError(
        Exception exception,
        string correlationId,
        string traceId,
        bool includeExceptionDetails);
}

