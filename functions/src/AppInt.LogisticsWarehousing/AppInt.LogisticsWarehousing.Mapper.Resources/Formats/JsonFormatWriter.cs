using System.Text.Json;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Formats;

public sealed class JsonFormatWriter : IFormatWriter
{
    public string Format => FormatNames.Json;

    public object? Write(object? value, Type declaredType)
    {
        if (value is null)
        {
            return null;
        }

        if (value is JsonElement jsonElement)
        {
            return jsonElement.Clone();
        }

        var serialized = JsonSerializer.Serialize(value, declaredType, MapperJsonSerializer.Options);
        using var document = JsonDocument.Parse(serialized);
        return document.RootElement.Clone();
    }
}

