using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Models.Movu.Outbound;


// Output result model
public sealed record MovuIdOrderLinesFlowResult(
    bool Success,
    string? MovuOrderId,
    int OrderLineCount,
    string RequestPayload,
    string? ResponsePayload,
    DateTimeOffset ExecutedAtUtc);

public sealed record MovuCancelOrderLineFlowResult(
    bool Success,
    string OrderId,
    string OrderLineId,
    string RequestPayload,
    string? ResponsePayload,
    DateTimeOffset ExecutedAtUtc);

public sealed record MovuUpdateHandlingUnitStorageProfileFlowResult(
    bool Success,
    int UpdatedHandlingUnitCount,
    string RequestPayload,
    string? ResponsePayload,
    DateTimeOffset ExecutedAtUtc);

// Movu Order Models (matching XSLT output structure)
public sealed class MovuOrder
{
    [JsonPropertyName("terminal")]
    public string? Terminal { get; set; }

    [JsonPropertyName("typeId")]
    public string? TypeId { get; set; }

    [JsonPropertyName("released")]
    public bool Released { get; set; }

    [JsonPropertyName("priority")]
    public int? Priority { get; set; }

    [JsonPropertyName("orderLineCount")]
    public int OrderLineCount { get; set; }

    [JsonPropertyName("open")]
    public bool Open { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("customProperties")]
    public Dictionary<string, string>? CustomProperties { get; set; }

    [JsonPropertyName("storageProfile")]
    public object? StorageProfile { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("due")]
    public string? Due { get; set; }

    [JsonPropertyName("orderDemands")]
    public object? OrderDemands { get; set; }

    [JsonPropertyName("orderLines")]
    public List<MovuOrderLine>? OrderLines { get; set; }
}

public sealed class MovuOrderLine
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("slot")]
    public string? Slot { get; set; }

    [JsonPropertyName("handlingUnitId")]
    public string? HandlingUnitId { get; set; }

    [JsonPropertyName("gate")]
    public string? Gate { get; set; }

    [JsonPropertyName("carrierId")]
    public string? CarrierId { get; set; }

    [JsonPropertyName("carriers")]
    public List<object>? Carriers { get; set; }

    [JsonPropertyName("barcodes")]
    public List<object>? Barcodes { get; set; }

    [JsonPropertyName("storageProfile")]
    public MovuStorageProfile? StorageProfile { get; set; }

    [JsonPropertyName("customProperties")]
    public Dictionary<string, string>? CustomProperties { get; set; }
}

public sealed class MovuStorageProfile
{
    [JsonPropertyName("stockId")]
    public string? StockId { get; set; }

    [JsonPropertyName("categories")]
    public List<string>? Categories { get; set; }

    [JsonPropertyName("quality")]
    public string? Quality { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("carrierType")]
    public string? CarrierType { get; set; }

    [JsonPropertyName("dimensions")]
    public MovuDimensions? Dimensions { get; set; }

    [JsonPropertyName("bestBefore")]
    public DateTimeOffset? BestBefore { get; set; }

    [JsonPropertyName("partial")]
    public bool Partial { get; set; }

    [JsonPropertyName("customProperties")]
    public Dictionary<string, string>? CustomProperties { get; set; }
}

public sealed class MovuDimensions
{
    [JsonPropertyName("length")]
    public double? Length { get; set; }

    [JsonPropertyName("width")]
    public double? Width { get; set; }

    [JsonPropertyName("height")]
    public double? Height { get; set; }

    [JsonPropertyName("weight")]
    public double? Weight { get; set; }
}
