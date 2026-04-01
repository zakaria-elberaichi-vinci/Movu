using System.Text.Json;
using System.Text.Json.Serialization;
using AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed class MovuInboundOrder
{
    public string? Terminal { get; init; }

    [JsonConverter(typeof(LenientNullableInt32JsonConverter))]
    public int? Priority { get; init; }

    public string? Barcode { get; init; }

    public string? Id { get; init; }

    public string? Type { get; init; }

    public string? State { get; init; }

    public DateTimeOffset? Due { get; init; }

    public IReadOnlyList<MovuInboundOrderLine>? OrderLines { get; init; }

    public Dictionary<string, JsonElement>? CustomProperties { get; init; }
}

public sealed class MovuInboundOrderLine
{
    public string? Id { get; init; }

    public string? HandlingUnitId { get; init; }

    public string? Gate { get; init; }

    public string? State { get; init; }

    public Dictionary<string, JsonElement>? CustomProperties { get; init; }

    public MovuInboundStorageProfile? StorageProfile { get; init; }
}

public sealed class MovuInboundStorageProfile
{
    public string? StockId { get; init; }

    public string? Quality { get; init; }

    [JsonConverter(typeof(LenientNullableDoubleJsonConverter))]
    public double? Quantity { get; init; }

    public string? CarrierType { get; init; }

    public MovuInboundDimensions? Dimensions { get; init; }

    public DateTimeOffset? BestBefore { get; init; }

    public IReadOnlyList<string>? StorageCategories { get; init; }

    public Dictionary<string, string>? CustomProperties { get; init; }
}

public sealed class MovuInboundDimensions
{
    [JsonConverter(typeof(LenientNullableDoubleJsonConverter))]
    public double? Length { get; init; }

    [JsonConverter(typeof(LenientNullableDoubleJsonConverter))]
    public double? Width { get; init; }

    [JsonConverter(typeof(LenientNullableDoubleJsonConverter))]
    public double? Height { get; init; }

    [JsonConverter(typeof(LenientNullableDoubleJsonConverter))]
    public double? Weight { get; init; }
}
