using AppInt.LogisticsWarehousing.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Models;

namespace AppInt.LogisticsWarehousing.Resources.Services;

public sealed class MappingRegistry : IMappingRegistry
{
    private readonly IReadOnlyDictionary<string, MappingRegistration> _registrations;

    public MappingRegistry(IEnumerable<IMappingHandler> handlers)
    {
        _registrations = handlers.ToDictionary(
            handler => handler.MappingKey,
            handler =>
            {
                var definition = new MappingDefinition(
                    handler.MappingKey,
                    handler.DisplayName,
                    handler.SourceFormat,
                    handler.SupportedTargetFormats,
                    handler.SourceType,
                    handler.TargetType,
                    handler.Version);

                return new MappingRegistration(definition, handler);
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
