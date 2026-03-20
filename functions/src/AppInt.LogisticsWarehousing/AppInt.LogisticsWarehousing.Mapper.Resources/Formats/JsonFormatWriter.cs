using System.Text.Json;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Formats;

public sealed class JsonFormatWriter : IFormatWriter
{
    public string Format => FormatNames.Json;

    public string FileExtension => ".json";

    public string ContentType => "application/json";

    public string Write(object? value, Type declaredType)
    {
        if (value is null)
        {
            return "null";
        }

        if (value is JsonElement jsonElement)
        {
            return jsonElement.GetRawText();
        }

        return JsonSerializer.Serialize(value, declaredType, MapperJsonSerializer.Options);
    }
}
