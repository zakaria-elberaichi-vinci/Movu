using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu;

public static class MovuJsonSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
}
