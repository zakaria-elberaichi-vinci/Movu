namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed record XmlBasicResult(
    string? DisplayName,
    string? CategoryCode,
    int ItemCount,
    IReadOnlyList<XmlBasicItemResult> Items);

public sealed record XmlBasicItemResult(
    string? Sku,
    int Quantity);
