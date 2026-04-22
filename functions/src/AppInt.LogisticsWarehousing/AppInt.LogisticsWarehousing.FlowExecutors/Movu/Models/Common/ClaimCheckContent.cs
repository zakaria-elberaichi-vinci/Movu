using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Common;

public sealed record ClaimCheckContent(
    [property: JsonPropertyName("blob-filePath")] string BlobFilePath,
    [property: JsonPropertyName("blob-fileName")] string BlobFileName,
    [property: JsonPropertyName("businessFlow")] string BusinessFlow);
