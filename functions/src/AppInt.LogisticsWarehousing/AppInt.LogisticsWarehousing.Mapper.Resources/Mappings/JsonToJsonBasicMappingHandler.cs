using System.Text.Json;
using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Extensions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class JsonToJsonBasicMappingHandler : MappingHandlerBase<JsonElement, Dictionary<string, object?>>
{
    public override string MappingKey => MappingKeys.JsonToJsonBasic;

    public override Task<Dictionary<string, object?>> HandleAsync(
        JsonElement input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        input.TryGetPropertyIgnoreCase("sourceName", out var sourceNameElement);
        input.TryGetPropertyIgnoreCase("status", out var statusElement);
        input.TryGetPropertyIgnoreCase("lines", out var linesElement);

        var outputLines = new List<object>();
        var totalQuantity = 0;

        if (linesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var line in linesElement.EnumerateArray())
            {
                line.TryGetPropertyIgnoreCase("sku", out var skuElement);
                line.TryGetPropertyIgnoreCase("quantity", out var quantityElement);

                var quantity = quantityElement.ValueKind == JsonValueKind.Number
                    ? quantityElement.GetInt32()
                    : 0;

                totalQuantity += quantity;

                outputLines.Add(new Dictionary<string, object?>
                {
                    ["sku"] = skuElement.GetString().NormalizeWhitespace(),
                    ["quantity"] = quantity
                });
            }
        }

        var result = new Dictionary<string, object?>
        {
            ["displayName"] = sourceNameElement.GetString().NormalizeWhitespace(),
            ["statusCode"] = statusElement.GetString().ToUpperSlug(),
            ["lineCount"] = outputLines.Count,
            ["totalQuantity"] = totalQuantity,
            ["lines"] = outputLines
        };

        return Task.FromResult(result);
    }
}

