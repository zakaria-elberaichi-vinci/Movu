using AppInt.Common.FlowPlatform.Formats;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using System.Xml.Linq;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FormatRuntimeTests
{
    private const string XmlReaderInputFixture = "Fixtures/Inputs/format_runtime/xml-format-reader-input.xml";
    private const string XmlWriterOutputFixture = "Fixtures/Outputs/format_runtime/xml-format-writer-output.xml";

    [Fact]
    public async Task JsonFormatReader_Should_Deserialize_Typed_Webhook_Notification_Model()
    {
        var reader = new JsonFormatReader();
        var payload = FixtureResourceLoader.LoadText("Fixtures/Inputs/movu_wmtoco/movu-wmtoco-orderline-processed-input.json");

        var result = await reader.ReadAsync(payload, typeof(WebhookNotificationEnvelope), CancellationToken.None);

        var typedPayload = result.Should().BeOfType<WebhookNotificationEnvelope>().Subject;
        typedPayload.CollectionName.Should().Be("notifications");
        typedPayload.VersionId.Should().Be("1");
        typedPayload.Notifications.Should().BeNull();
        typedPayload.Notification.Should().NotBeNull();
        typedPayload.Notification!.NotificationType.Should().Be("OrderLineProcessed");
        typedPayload.Notification.Payload.Should().NotBeNull();
        typedPayload.Notification.Payload!.Id.Should().Be("4500098765");
        typedPayload.Notification.Payload.Order.Should().Be("O-1234");
        typedPayload.Notification.Payload.HandlingUnitId.Should().Be("HU-20002");
    }

    [Fact]
    public async Task XmlFormatReader_Should_Deserialize_XDocument()
    {
        var reader = new XmlFormatReader();
        var payload = FixtureResourceLoader.LoadText(XmlReaderInputFixture);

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
        var expectedXml = FixtureResourceLoader.LoadText(XmlWriterOutputFixture).Trim();

        var xml = writer.Write(document, typeof(XDocument));

        xml.Should().Be(expectedXml);
    }
}
