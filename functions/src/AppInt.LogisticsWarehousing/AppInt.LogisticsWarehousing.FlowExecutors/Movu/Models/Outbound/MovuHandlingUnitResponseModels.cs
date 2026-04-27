using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Outbound;

public sealed class MovuHandlingUnitResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("storageProfile")]
    public MovuHandlingUnitStorageProfileResponse? StorageProfile { get; set; }
}

public sealed class MovuHandlingUnitStorageProfileResponse
{
    [JsonPropertyName("stockId")]
    public string? StockId { get; set; }

    [JsonPropertyName("quality")]
    public string? Quality { get; set; }

    [JsonPropertyName("quantity")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public decimal? Quantity { get; set; }

    [JsonPropertyName("bestBefore")]
    public string? BestBefore { get; set; }
}
