using System.Text.Json;
using AppInt.LogisticsWarehousing.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;

namespace AppInt.LogisticsWarehousing.Resources.Formats;

public sealed class JsonFormatReader : IFormatReader
{
    public string Format => FormatNames.Json;

    public Task<object> ReadAsync(string payload, Type declaredType, CancellationToken cancellationToken)
    {
        try
        {
            if (declaredType == typeof(JsonElement) || declaredType == typeof(object))
            {
                using var document = JsonDocument.Parse(payload);
                return Task.FromResult<object>(document.RootElement.Clone());
            }

            var typedPayload = JsonSerializer.Deserialize(payload, declaredType, MapperJsonSerializer.Options);
            if (typedPayload is null)
            {
                throw new PayloadParsingException(FormatNames.Json, $"The payload could not be deserialized as '{declaredType.Name}'.");
            }

            return Task.FromResult(typedPayload);
        }
        catch (PayloadParsingException)
        {
            throw;
        }
        catch (NotSupportedException exception)
        {
            throw new PayloadParsingException(
                FormatNames.Json,
                $"The payload could not be deserialized as '{declaredType.Name}'.",
                exception);
        }
        catch (JsonException exception)
        {
            throw new PayloadParsingException(
                FormatNames.Json,
                $"The payload is not valid JSON for '{declaredType.Name}'.",
                exception);
        }
    }
}
