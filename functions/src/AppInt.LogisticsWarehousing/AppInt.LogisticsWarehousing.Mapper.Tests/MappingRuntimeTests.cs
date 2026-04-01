using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Formats;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Services;
using AppInt.LogisticsWarehousing.Mapper.Tests.Support;
using FluentAssertions;
using System.Xml.Linq;
using System.Text.Json;

namespace AppInt.LogisticsWarehousing.Mapper.Tests;

public sealed class MappingRuntimeTests
{
    [Fact]
    public async Task JsonFormatReader_Should_Deserialize_Typed_Order_Model()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/json-order-to-order-lines/input.json");

        var result = await reader.ReadAsync(payload, typeof(IncomingOrderEnvelope), CancellationToken.None);

        var typedPayload = result.Should().BeOfType<IncomingOrderEnvelope>().Subject;
        typedPayload.Order.Should().NotBeNull();
        typedPayload.Order!.Lines.Should().HaveCount(2);
        typedPayload.Order.Lines![0].LineNumber.Should().Be(10);
        typedPayload.Order.Lines[1].Quantities!.Ordered.Should().Be(8);
    }

    [Fact]
    public async Task JsonOrderToOrderLinesMappingHandler_Should_Return_Typed_Output_And_Warning_For_Empty_Order()
    {
        var handler = new JsonOrderToOrderLinesMappingHandler();
        var context = new MappingExecutionContext(
            "corr-empty",
            "trace-empty",
            new Dictionary<string, string>(),
            new Dictionary<string, string>());

        var result = await handler.HandleAsync(
            new IncomingOrderEnvelope
            {
                Order = new IncomingOrder
                {
                    Lines = []
                }
            },
            context,
            CancellationToken.None);

        result.OrderLines.Should().BeEmpty();
        context.Warnings.Should().ContainSingle()
            .Which.Should().Be("The order payload did not contain any order lines to project.");
    }

    [Fact]
    public async Task JsonFormatReader_Should_Deserialize_Typed_Movu_Order_Model()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/movu-order-to-wmtord-order-data/input.json");

        var result = await reader.ReadAsync(payload, typeof(MovuInboundOrder), CancellationToken.None);

        var typedPayload = result.Should().BeOfType<MovuInboundOrder>().Subject;
        typedPayload.Id.Should().Be("I-0003763408");
        typedPayload.OrderLines.Should().HaveCount(10);
        typedPayload.OrderLines![2].StorageProfile!.StockId.Should().Be("STOCK-0001");
    }

    [Fact]
    public async Task MovuOrderToWmtordOrderDataMappingHandler_Should_Project_Sendable_Notifications_From_Order_Lines()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/movu-order-to-wmtord-order-data/input.json");
        var typedPayload = (MovuInboundOrder)await reader.ReadAsync(payload, typeof(MovuInboundOrder), CancellationToken.None);
        var handler = new MovuOrderToWmtordOrderDataMappingHandler();
        var context = new MappingExecutionContext(
            "corr-movu",
            "trace-movu",
            new Dictionary<string, string>(),
            new Dictionary<string, string>());

        var result = await handler.HandleAsync(typedPayload, context, CancellationToken.None);

        result.Notifications.Should().HaveCount(9);
        result.Notifications[0].Payload.Order.Should().Be("I-0003763408");
        result.Notifications[0].Payload.TerminalId.Should().Be("T-CARR-I");
        result.Notifications[0].Payload.HandlingUnitId.Should().Be("hu-fmi6nml8i979cnhpcz7v0");
        result.Notifications[2].Payload.GateId.Should().Be("GATE-A");
        result.Notifications[8].Payload.HandlingUnitId.Should().Be("0015410687254308276");
        context.Warnings.Should().ContainSingle();
    }

    [Fact]
    public async Task XmlFormatReader_Should_Deserialize_Typed_Xml_Model()
    {
        var reader = new XmlFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/xml-to-json-basic/input.xml");

        var result = await reader.ReadAsync(payload, typeof(XmlBasicInputDocument), CancellationToken.None);

        var typedPayload = result.Should().BeOfType<XmlBasicInputDocument>().Subject;
        typedPayload.Name.Should().Be("  Generic   Example  ");
        typedPayload.Category.Should().Be("priority item");
        typedPayload.Items.Should().HaveCount(2);
        typedPayload.Items![0].Sku.Should().Be("ABC-01");
        typedPayload.Items[1].Quantity.Should().Be("5");
    }

    [Fact]
    public async Task XmlToJsonBasicMappingHandler_Should_Return_Typed_Output()
    {
        var handler = new XmlToJsonBasicMappingHandler();
        var input = new XmlBasicInputDocument
        {
            Name = "  Generic   Example  ",
            Category = "priority item",
            Items =
            [
                new XmlBasicInputItem
                {
                    Sku = "ABC-01",
                    Quantity = "2"
                },
                new XmlBasicInputItem
                {
                    Sku = "XYZ-02",
                    Quantity = "5"
                }
            ]
        };
        var context = new MappingExecutionContext(
            "corr-xml-basic",
            "trace-xml-basic",
            new Dictionary<string, string>(),
            new Dictionary<string, string>());

        var result = await handler.HandleAsync(input, context, CancellationToken.None);

        result.DisplayName.Should().Be("Generic Example");
        result.CategoryCode.Should().Be("PRIORITY-ITEM");
        result.ItemCount.Should().Be(2);
        result.Items.Should().BeEquivalentTo(
            [
                new XmlBasicItemResult("ABC-01", 2),
                new XmlBasicItemResult("XYZ-02", 5)
            ]);
        context.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void XmlFormatWriter_Should_Write_XDocument_Without_Result_Wrapper()
    {
        var writer = new XmlFormatWriter();
        var document = new XDocument(new XElement("Root", new XElement("Value", "123")));

        var xml = writer.Write(document, typeof(XDocument));

        xml.Should().Be("<Root><Value>123</Value></Root>");
    }

    [Fact]
    public async Task WmtordOrderDataToSapXmlMappingHandler_Should_Project_Wmtoco_Idoc_From_Json()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/wmtord-order-data-to-sap-xml/input.json");
        var typedPayload = (JsonElement)await reader.ReadAsync(payload, typeof(JsonElement), CancellationToken.None);
        var handler = new WmtordOrderDataToSapXmlMappingHandler();
        var context = new MappingExecutionContext(
            "corr-wmtord",
            "trace-wmtord",
            new Dictionary<string, string>(),
            new Dictionary<string, string>());

        var result = await handler.HandleAsync(typedPayload, context, CancellationToken.None);

        result.Root!.Name.LocalName.Should().Be("Send");
        result.Descendants().Count(element => element.Name.LocalName == "EDI_DC40").Should().Be(3);
        result.Descendants().Count(element => element.Name.LocalName == "E2LTCOX002").Should().Be(2);
        result.Descendants().Count(element => element.Name.LocalName == "E2LTCOH003").Should().Be(1);
        result.Descendants().Count(element => element.Name.LocalName == "E2LTCOI004").Should().Be(1);
        result.Descendants().Count(element => element.Name.LocalName == "E2LCOHU000").Should().Be(1);
        result.Descendants().Single(element => element.Name.LocalName == "NLPLA").Value.Should().Be("MOVUREJECT");
        result.Descendants().Any(element => element.Name.LocalName == "ARCKEY").Should().BeTrue();
        context.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void MappingRegistry_Should_Reject_Source_Type_Mismatch()
    {
        var definitions = new[]
        {
            new MappingDefinition(
                MappingKeys.JsonToJsonBasic,
                "JSON document to normalized JSON payload",
                FormatNames.Json,
                [FormatNames.Json],
                typeof(IncomingOrderEnvelope),
                typeof(Dictionary<string, object?>),
                "1.0.0")
        };

        var handlers = new IMappingHandler[]
        {
            new JsonToJsonBasicMappingHandler()
        };

        var action = () => new MappingRegistry(definitions, handlers);

        action
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*IncomingOrderEnvelope*JsonElement*");
    }
}
