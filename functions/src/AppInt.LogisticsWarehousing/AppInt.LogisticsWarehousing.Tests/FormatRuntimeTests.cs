using AppInt.LogisticsWarehousing.Resources.Formats;
using AppInt.LogisticsWarehousing.Resources.Services;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Models.Movu.Inbound;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FormatRuntimeTests
{
    [Fact]
    public async Task JsonFormatReader_Should_Deserialize_Typed_Webhook_Notification_Model()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/movu_wmtoco/movu-wmtoco-orderline-processed-input.json");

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
}
