using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Transformations;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;

public sealed class JsonOrderToOrderLinesMappingHandler : MappingHandlerBase<IncomingOrderEnvelope, OrderLinesResult>
{
    public override string MappingKey => MappingKeys.JsonOrderToOrderLines;

    public override Task<OrderLinesResult> HandleAsync(
        IncomingOrderEnvelope input,
        MappingExecutionContext context,
        CancellationToken cancellationToken)
    {
        var orderLines = input.Order?.Lines?
            .Select(MapOrderLine)
            .ToList()
            ?? [];

        if (orderLines.Count == 0)
        {
            context.AddWarning("The order payload did not contain any order lines to project.");
        }

        return Task.FromResult(new OrderLinesResult(orderLines));
    }

    private static OrderLineResult MapOrderLine(IncomingOrderLine line)
    {
        return new OrderLineResult(
            line.LineNumber ?? 0,
            line.Product?.Sku.NormalizeWhitespace(),
            line.Product?.Description.NormalizeWhitespace(),
            line.Quantities?.Ordered ?? 0,
            line.Quantities?.UnitOfMeasure?.ToUpperInvariant() ?? string.Empty,
            line.Fulfillment?.Warehouse.ToUpperSlug(),
            line.Fulfillment?.Status.ToUpperSlug());
    }
}
