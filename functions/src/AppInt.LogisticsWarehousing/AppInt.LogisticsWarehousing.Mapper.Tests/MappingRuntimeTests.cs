using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Formats;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Mappings;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Services;
using AppInt.LogisticsWarehousing.Mapper.Tests.Support;
using FluentAssertions;
using System.Text.Json;
using System.Xml.Linq;
using System.Xml.XPath;

namespace AppInt.LogisticsWarehousing.Mapper.Tests;

public sealed class MappingRuntimeTests
{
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
    public async Task XmlFormatReader_Should_Deserialize_XDocument()
    {
        var reader = new XmlFormatReader();
        var payload = "<document><name>Example</name><category>priority item</category></document>";

        var result = await reader.ReadAsync(payload, typeof(XDocument), CancellationToken.None);

        var document = result.Should().BeOfType<XDocument>().Subject;
        document.Root!.Name.LocalName.Should().Be("document");
        document.Root.Element("name")!.Value.Should().Be("Example");
        document.Root.Element("category")!.Value.Should().Be("priority item");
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
                MappingKeys.JsonWebhookNotificationToWmtoco,
                "Webhook notification payload to WMTCID03 SAP XML",
                FormatNames.Json,
                [FormatNames.Xml],
                typeof(JsonElement),
                typeof(XDocument),
                "1.0.0")
        };

        var handlers = new IMappingHandler[]
        {
            new JsonWebhookNotificationToWmtocoMappingHandler()
        };

        var action = () => new MappingRegistry(definitions, handlers);

        action
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*JsonElement*WebhookNotificationEnvelope*");
    }
}
