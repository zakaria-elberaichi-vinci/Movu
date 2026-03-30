namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed record OrderLinesResult(
    IReadOnlyList<OrderLineResult> OrderLines);

public sealed record OrderLineResult(
    int LineNumber,
    string? Sku,
    string? Description,
    int RequestedQuantity,
    string UnitOfMeasure,
    string? WarehouseCode,
    string? StatusCode);
