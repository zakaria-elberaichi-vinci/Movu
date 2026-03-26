using System.Text.Json.Serialization;
using AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed class IncomingOrderEnvelope
{
    public IncomingOrder? Order { get; init; }
}

public sealed class IncomingOrder
{
    public IReadOnlyList<IncomingOrderLine>? Lines { get; init; }
}

public sealed class IncomingOrderLine
{
    [JsonConverter(typeof(LenientNullableInt32JsonConverter))]
    public int? LineNumber { get; init; }

    public IncomingOrderProduct? Product { get; init; }

    public IncomingOrderQuantities? Quantities { get; init; }

    public IncomingOrderFulfillment? Fulfillment { get; init; }
}

public sealed class IncomingOrderProduct
{
    public string? Sku { get; init; }

    public string? Description { get; init; }
}

public sealed class IncomingOrderQuantities
{
    [JsonConverter(typeof(LenientNullableInt32JsonConverter))]
    public int? Ordered { get; init; }

    [JsonPropertyName("uom")]
    public string? UnitOfMeasure { get; init; }
}

public sealed class IncomingOrderFulfillment
{
    public string? Warehouse { get; init; }

    public string? Status { get; init; }
}
