using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using System.Xml.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowPlatform.Models;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Abstractions;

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

/// <summary>
/// Base class for flow execution handlers that accept an input of type <typeparamref name="TInput"/>
/// and don't return a result.
/// </summary>
public abstract class FlowInputHandlerBase<TInput> : IFlowExecutionHandler<TInput, object?>
{
    public abstract string FlowKey { get; }

    public abstract string DisplayName { get; }

    public virtual string Version => MapperPlatformMetadata.ContractVersion;

    public Type ResultType => typeof(void);

    public Type InputType => typeof(TInput);

    public abstract Task HandleAsync(TInput input, FlowExecutionContext context, CancellationToken cancellationToken);

    async Task<object?> IFlowExecutionHandler<TInput, object?>.HandleAsync(
        TInput input,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        await HandleAsync(input, context, cancellationToken);
        return null;
    }

    async Task<object?> IFlowExecutionHandler.HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var input = DeserializeInput(context.Input, context.Traces);
        await HandleAsync(input, context, cancellationToken);
        return null;
    }

    async Task<object?> IFlowExecutionHandler<object?>.HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var input = DeserializeInput(context.Input, context.Traces);
        await HandleAsync(input, context, cancellationToken);
        return null;
    }

    private TInput DeserializeInput(JsonElement? input, IReadOnlyList<FlowTrace> traces)
    {
        if (input is null)
        {
            throw new FlowExecutionException(
                FlowKey,
                "The flow execution handler expected an input but received null.",
                traces);
        }

        var result = DeserializeFromJsonElement(input.Value);
        if (result is null)
        {
            throw new FlowExecutionException(
                FlowKey,
                $"Failed to deserialize input to type '{typeof(TInput).Name}'.",
                traces);
        }

        return result;
    }

    private static TInput DeserializeFromJsonElement(JsonElement input)
    {
        // Special handling for XDocument - parse XML from string
        if (typeof(TInput) == typeof(XDocument))
        {
            string? xmlString = null;

            if (input.ValueKind == JsonValueKind.String)
            {
                // Input is the XML string directly
                xmlString = input.GetString();
            }
            else if (input.ValueKind == JsonValueKind.Object)
            {
                // Input is a JSON object, try to get idocXml property
                if (input.TryGetProperty("idocXml", out var idocXmlElement))
                {
                    xmlString = idocXmlElement.GetString();
                }
            }

            if (string.IsNullOrWhiteSpace(xmlString))
            {
                return default!;
            }

            return (TInput)(object)XDocument.Parse(xmlString);
        }

        // Special handling for types with XML serialization attributes
        if (HasXmlAttributes(typeof(TInput)))
        {
            string? xmlString = null;

            if (input.ValueKind == JsonValueKind.String)
            {
                xmlString = input.GetString();
            }
            else if (input.ValueKind == JsonValueKind.Object)
            {
                if (input.TryGetProperty("idocXml", out var idocXmlElement))
                {
                    xmlString = idocXmlElement.GetString();
                }
            }

            if (!string.IsNullOrWhiteSpace(xmlString))
            {
                using var reader = new StringReader(xmlString);
                var serializer = new XmlSerializer(typeof(TInput));
                var result = serializer.Deserialize(reader);
                if (result is not null)
                {
                    return (TInput)result;
                }
            }

            return default!;
        }

        // Default JSON deserialization for other types
        return input.Deserialize<TInput>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static bool HasXmlAttributes(Type type)
    {
        return type.GetCustomAttributes(typeof(XmlRootAttribute), inherit: false).Length > 0
            || type.GetCustomAttributes(typeof(XmlTypeAttribute), inherit: false).Length > 0;
    }
}

/// <summary>
/// Base class for flow execution handlers that accept an input of type <typeparamref name="TInput"/>
/// and return a result of type <typeparamref name="TOutput"/>.
/// </summary>
public abstract class FlowInputHandlerBase<TInput, TOutput> : IFlowExecutionHandler<TInput, TOutput>
{
    public abstract string FlowKey { get; }

    public abstract string DisplayName { get; }

    public virtual string Version => MapperPlatformMetadata.ContractVersion;

    public Type ResultType => typeof(TOutput);

    public Type InputType => typeof(TInput);

    public abstract Task<TOutput> HandleAsync(TInput input, FlowExecutionContext context, CancellationToken cancellationToken);

    async Task<TOutput> IFlowExecutionHandler<TInput, TOutput>.HandleAsync(
        TInput input,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        return await HandleAsync(input, context, cancellationToken);
    }

    async Task<object?> IFlowExecutionHandler.HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var input = DeserializeInput(context.Input, context.Traces);
        return await HandleAsync(input, context, cancellationToken);
    }

    async Task<TOutput> IFlowExecutionHandler<TOutput>.HandleAsync(FlowExecutionContext context, CancellationToken cancellationToken)
    {
        var input = DeserializeInput(context.Input, context.Traces);
        return await HandleAsync(input, context, cancellationToken);
    }

    private TInput DeserializeInput(JsonElement? input, IReadOnlyList<FlowTrace> traces)
    {
        if (input is null)
        {
            throw new FlowExecutionException(
                FlowKey,
                "The flow execution handler expected an input but received null.",
                traces);
        }

        var result = DeserializeFromJsonElement(input.Value);
        if (result is null)
        {
            throw new FlowExecutionException(
                FlowKey,
                $"Failed to deserialize input to type '{typeof(TInput).Name}'.",
                traces);
        }

        return result;
    }

    private static TInput DeserializeFromJsonElement(JsonElement input)
    {
        // Special handling for XDocument - parse XML from string
        if (typeof(TInput) == typeof(XDocument))
        {
            string? xmlString = null;

            if (input.ValueKind == JsonValueKind.String)
            {
                // Input is the XML string directly
                xmlString = input.GetString();
            }
            else if (input.ValueKind == JsonValueKind.Object)
            {
                // Input is a JSON object, try to get idocXml property
                if (input.TryGetProperty("idocXml", out var idocXmlElement))
                {
                    xmlString = idocXmlElement.GetString();
                }
            }

            if (string.IsNullOrWhiteSpace(xmlString))
            {
                return default!;
            }

            return (TInput)(object)XDocument.Parse(xmlString);
        }

        // Special handling for types with XML serialization attributes
        if (HasXmlAttributes(typeof(TInput)))
        {
            string? xmlString = null;

            if (input.ValueKind == JsonValueKind.String)
            {
                xmlString = input.GetString();
            }
            else if (input.ValueKind == JsonValueKind.Object)
            {
                if (input.TryGetProperty("idocXml", out var idocXmlElement))
                {
                    xmlString = idocXmlElement.GetString();
                }
            }

            if (!string.IsNullOrWhiteSpace(xmlString))
            {
                using var reader = new StringReader(xmlString);
                var serializer = new XmlSerializer(typeof(TInput));
                var result = serializer.Deserialize(reader);
                if (result is not null)
                {
                    return (TInput)result;
                }
            }

            return default!;
        }

        // Default JSON deserialization for other types
        return input.Deserialize<TInput>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static bool HasXmlAttributes(Type type)
    {
        return type.GetCustomAttributes(typeof(XmlRootAttribute), inherit: false).Length > 0
            || type.GetCustomAttributes(typeof(XmlTypeAttribute), inherit: false).Length > 0;
    }
}
