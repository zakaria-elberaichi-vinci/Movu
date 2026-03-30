using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;

public sealed class LenientNullableInt32JsonConverter : JsonConverter<int?>
{
    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Null => null,
            JsonTokenType.Number when reader.TryGetInt32(out var numericValue) => numericValue,
            JsonTokenType.String when int.TryParse(reader.GetString(), out var stringValue) => stringValue,
            JsonTokenType.StartArray or JsonTokenType.StartObject => ConsumeComplexValue(ref reader),
            _ => null
        };
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value.HasValue)
        {
            writer.WriteNumberValue(value.Value);
            return;
        }

        writer.WriteNullValue();
    }

    private static int? ConsumeComplexValue(ref Utf8JsonReader reader)
    {
        using var _ = JsonDocument.ParseValue(ref reader);
        return null;
    }
}
