using System.Text.Json;
using AppInt.LogisticsWarehousing.Mapper.Resources.Extensions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class JsonOrderToOrderLinesMappingHandler : MappingHandlerBase<JsonElement, Dictionary<string, object?>>
{
    public override string MappingKey => "json-order-to-order-lines";

    public override Task<Dictionary<string, object?>> HandleAsync(
        JsonElement input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var orderElement = ResolveOrderElement(input);
        var outputLines = new List<object>();

        if (orderElement.TryGetPropertyIgnoreCase("lines", out var linesElement) &&
            linesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var line in linesElement.EnumerateArray())
            {
                line.TryGetPropertyIgnoreCase("lineNumber", out var lineNumberElement);
                line.TryGetPropertyIgnoreCase("product", out var productElement);
                line.TryGetPropertyIgnoreCase("quantities", out var quantitiesElement);
                line.TryGetPropertyIgnoreCase("fulfillment", out var fulfillmentElement);

                productElement.TryGetPropertyIgnoreCase("sku", out var skuElement);
                productElement.TryGetPropertyIgnoreCase("description", out var descriptionElement);
                quantitiesElement.TryGetPropertyIgnoreCase("ordered", out var orderedQuantityElement);
                quantitiesElement.TryGetPropertyIgnoreCase("uom", out var unitOfMeasureElement);
                fulfillmentElement.TryGetPropertyIgnoreCase("warehouse", out var warehouseElement);
                fulfillmentElement.TryGetPropertyIgnoreCase("status", out var statusElement);

                outputLines.Add(new Dictionary<string, object?>
                {
                    ["lineNumber"] = ReadInt32(lineNumberElement),
                    ["sku"] = ReadString(skuElement).NormalizeWhitespace(),
                    ["description"] = ReadString(descriptionElement).NormalizeWhitespace(),
                    ["requestedQuantity"] = ReadInt32(orderedQuantityElement),
                    ["unitOfMeasure"] = ReadString(unitOfMeasureElement)?.ToUpperInvariant() ?? string.Empty,
                    ["warehouseCode"] = ReadString(warehouseElement).ToUpperSlug(),
                    ["statusCode"] = ReadString(statusElement).ToUpperSlug()
                });
            }
        }

        if (outputLines.Count == 0)
        {
            context.AddWarning("The order payload did not contain any order lines to project.");
        }

        return Task.FromResult(new Dictionary<string, object?>
        {
            ["orderLines"] = outputLines
        });
    }

    private static JsonElement ResolveOrderElement(JsonElement input)
    {
        if (input.ValueKind == JsonValueKind.Object &&
            input.TryGetPropertyIgnoreCase("order", out var orderElement) &&
            orderElement.ValueKind == JsonValueKind.Object)
        {
            return orderElement;
        }

        return input;
    }

    private static int ReadInt32(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number &&
            element.TryGetInt32(out var numericValue))
        {
            return numericValue;
        }

        if (element.ValueKind == JsonValueKind.String &&
            int.TryParse(element.GetString(), out var stringValue))
        {
            return stringValue;
        }

        return 0;
    }

    private static string? ReadString(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.ToString(),
            _ => null
        };
    }
}
