using System.Globalization;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class XmlToJsonBasicMappingHandler : MappingHandlerBase<XmlBasicInputDocument, XmlBasicResult>
{
    public override string MappingKey => MappingKeys.XmlToJsonBasic;

    public override Task<XmlBasicResult> HandleAsync(
        XmlBasicInputDocument input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var items = (input.Items ?? [])
            .Select(item => new XmlBasicItemResult(
                item.Sku.NormalizeWhitespace(),
                ParseQuantity(item.Quantity)))
            .ToList();

        return Task.FromResult(new XmlBasicResult(
            input.Name.NormalizeWhitespace(),
            input.Category.ToUpperSlug(),
            items.Count,
            items));
    }

    private static int ParseQuantity(string? rawQuantity)
    {
        return int.TryParse(rawQuantity.NormalizeWhitespace(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity)
            ? quantity
            : 0;
    }
}