using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

public sealed record MovuApiRequestArtifact(
    [property: JsonPropertyName("sequence")] string Sequence,
    [property: JsonPropertyName("method")] string Method,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("body")] object? Body);

public sealed record MovuApiResponseArtifact(
    [property: JsonPropertyName("sequence")] string Sequence,
    [property: JsonPropertyName("statusCode")] int StatusCode,
    [property: JsonPropertyName("reasonPhrase")] string? ReasonPhrase,
    [property: JsonPropertyName("body")] object? Body);
