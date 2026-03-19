using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public sealed class MappingRegistry : IMappingRegistry
{
    private readonly IReadOnlyDictionary<string, MappingRegistration> _registrations;

    public MappingRegistry(IEnumerable<IMappingDefinition> definitions, IEnumerable<IMappingHandler> handlers)
    {
        var definitionLookup = definitions.ToDictionary(
            definition => definition.MappingKey,
            StringComparer.OrdinalIgnoreCase);

        var handlerLookup = handlers.ToDictionary(
            handler => handler.MappingKey,
            StringComparer.OrdinalIgnoreCase);

        _registrations = definitionLookup.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                if (!handlerLookup.TryGetValue(pair.Key, out var handler))
                {
                    throw new InvalidOperationException($"No handler was registered for mapping '{pair.Key}'.");
                }

                return new MappingRegistration(pair.Value, handler);
            },
            StringComparer.OrdinalIgnoreCase);
    }

    public MappingRegistration Get(string mappingKey)
    {
        if (_registrations.TryGetValue(mappingKey, out var registration))
        {
            return registration;
        }

        throw new MappingNotFoundException(mappingKey);
    }

    public IReadOnlyCollection<IMappingDefinition> GetAll()
    {
        return _registrations.Values.Select(registration => registration.Definition).ToList();
    }
}

