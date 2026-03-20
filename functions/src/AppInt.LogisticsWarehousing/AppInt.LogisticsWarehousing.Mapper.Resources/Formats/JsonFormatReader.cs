using System.Text.Json;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Formats;

public sealed class JsonFormatReader : IFormatReader
{
    public string Format => FormatNames.Json;

    public Task<object> ReadAsync(string payload, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            return Task.FromResult<object>(document.RootElement.Clone());
        }
        catch (JsonException exception)
        {
            throw new PayloadParsingException(FormatNames.Json, "The payload is not valid JSON.", exception);
        }
    }
}

