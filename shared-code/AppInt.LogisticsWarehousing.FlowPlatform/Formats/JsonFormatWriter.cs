using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowPlatform.Interfaces;
using AppInt.LogisticsWarehousing.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowPlatform.Serialization;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Formats;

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
