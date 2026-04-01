using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Formats;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Services;
using AppInt.LogisticsWarehousing.Mapper.Tests.Support;
using FluentAssertions;
using System.Xml.Linq;
using System.Xml.XPath;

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
    public async Task JsonFormatReader_Should_Deserialize_Typed_Webhook_Notification_Model()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/json-webhook-notification-to-wmtoco/outbound_processed_input.json");

        var result = await reader.ReadAsync(payload, typeof(WebhookNotificationEnvelope), CancellationToken.None);

        var typedPayload = result.Should().BeOfType<WebhookNotificationEnvelope>().Subject;
        typedPayload.Notifications.Should().BeNull();
        typedPayload.NotificationsType.Should().Be("OrderLineProcessed");
        typedPayload.Payload.Should().NotBeNull();
        typedPayload.Payload!.Id.Should().Be("4500098765");
        typedPayload.Payload.Order.Should().Be("O-1234");
        typedPayload.Payload.HandlingUnitId.Should().Be("HU-20002");
    }

    [Fact]
    public async Task JsonWebhookNotificationToWmtocoMappingHandler_Should_Filter_Unsupported_Notifications_And_Map_Inbound_And_Outbound()
    {
        var handler = new JsonWebhookNotificationToWmtocoMappingHandler();
        var context = new MappingExecutionContext(
            "corr-webhook",
            "trace-webhook",
            new Dictionary<string, string>(),
            new Dictionary<string, string>());
        var result = await handler.HandleAsync(
            new WebhookNotificationEnvelope
            {
                Notifications =
                [
                    new WebhookNotification
                    {
                        NotificationsType = "OrderLineRejected",
                        Payload = new WebhookNotificationPayload
                        {
                            Id = "4500012345",
                            Order = "I-7890",
                            HandlingUnitId = "HU-10001"
                        }
                    },
                    new WebhookNotification
                    {
                        NotificationsType = "OrderLineProcessed",
                        Payload = new WebhookNotificationPayload
                        {
                            Id = "4500098765",
                            Order = "O-1234",
                            HandlingUnitId = "HU-20002"
                        }
                    },
                    new WebhookNotification
                    {
                        NotificationsType = "OrderCreated",
                        Payload = new WebhookNotificationPayload
                        {
                            Id = "4500011111",
                            Order = "I-1111",
                            HandlingUnitId = "HU-99999"
                        }
                    }
                ]
            },
            context,
            CancellationToken.None);

        result.Root!.Name.LocalName.Should().Be("Send");
        result.Root.Elements().Should().HaveCount(2);
        result.XPathSelectElements("/*[local-name()='Send']/*[local-name()='idocData']").Should().HaveCount(2);
        result.XPathSelectElement("/*[local-name()='Send']/*[local-name()='idocData'][1]/*[local-name()='E1LTCOX']/*[local-name()='LENUM']")
            ?.Value.Should().Be("HU-10001");
        result.XPathSelectElement("/*[local-name()='Send']/*[local-name()='idocData'][1]/*[local-name()='E1LTCOX']/*[local-name()='NLPLA']")
            ?.Value.Should().Be("MOVUREJECT");
        result.XPathSelectElement("/*[local-name()='Send']/*[local-name()='idocData'][2]/*[local-name()='E1LCOHU']/*[local-name()='TANUM']")
            ?.Value.Should().Be("4500098765");
        result.XPathSelectElement("/*[local-name()='Send']/*[local-name()='idocData'][2]/*[local-name()='E1LTCOH']/*[local-name()='LGNUM']")
            ?.Value.Should().Be("112");
        result.XPathSelectElement("/*[local-name()='Send']/*[local-name()='idocData'][2]/*[local-name()='E1LTCOI']/*[local-name()='LENUM']")
            ?.Value.Should().Be("HU-20002");

        context.Warnings.Should().ContainSingle()
            .Which.Should().Be("Skipped webhook notification with unsupported type 'OrderCreated'.");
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
