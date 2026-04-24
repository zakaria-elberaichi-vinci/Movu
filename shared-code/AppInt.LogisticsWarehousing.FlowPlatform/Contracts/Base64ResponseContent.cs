using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Contracts;

public sealed class Base64ResponseContent
{
    [JsonPropertyName("base64Content")]
    public required string Base64Content { get; init; }

    [JsonPropertyName("contentType")]
    public required string ContentType { get; init; }
}
