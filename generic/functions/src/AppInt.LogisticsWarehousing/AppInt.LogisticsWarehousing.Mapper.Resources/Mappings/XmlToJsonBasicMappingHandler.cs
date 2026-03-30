using System.Globalization;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class XmlToJsonBasicMappingHandler : MappingHandlerBase<XDocument, Dictionary<string, object?>>
{
    public override string MappingKey => "xml-to-json-basic";

    public override Task<Dictionary<string, object?>> HandleAsync(
        XDocument input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var root = input.Root ?? new XElement("document");
        var itemElements = root.Element("items")?.Elements("item").ToList() ?? [];

        var items = itemElements
            .Select(item => new Dictionary<string, object?>
            {
                ["sku"] = item.Attribute("sku")?.Value.NormalizeWhitespace(),
                ["quantity"] = ParseQuantity(item.Value)
            })
            .ToList<object>();

        var result = new Dictionary<string, object?>
        {
            ["displayName"] = root.Element("name")?.Value.NormalizeWhitespace(),
            ["categoryCode"] = root.Element("category")?.Value.ToUpperSlug(),
            ["itemCount"] = itemElements.Count,
            ["items"] = items
        };

        return Task.FromResult(result);
    }

    private static int ParseQuantity(string rawQuantity)
    {
        return int.TryParse(rawQuantity.NormalizeWhitespace(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity)
            ? quantity
            : 0;
    }
}

