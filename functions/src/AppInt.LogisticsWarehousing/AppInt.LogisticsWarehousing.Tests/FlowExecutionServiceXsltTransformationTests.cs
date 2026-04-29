using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceXsltTransformationTests : FlowExecutionServiceTestBase
{
    private const string TestXmlInput = """"
<?xml version="1.0" encoding="utf-8"?>
<Order xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <Id>12345</Id>
  <Customer>
    <Name>Test Customer</Name>
  </Customer>
  <Items>
    <Item>
      <Sku>SKU-001</Sku>
      <Quantity>5</Quantity>
      <UnitPrice>10.00</UnitPrice>
    </Item>
    <Item>
      <Sku>SKU-002</Sku>
      <Quantity>3</Quantity>
      <UnitPrice>25.50</UnitPrice>
    </Item>
  </Items>
</Order>
"""";

    [Fact]
    public async Task ExecuteAsync_Should_Transform_Xml_Using_Embedded_Xslt()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        var sourceFileName = "test-order-input.xml";

        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            TestXmlInput,
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("xslt-test");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                ExampleFlowExecutionKeys.XsltTransformationTest,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<XsltTransformationTestFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.TransformedXml.Should().Contain("OrderSummary");
        result.TransformedXml.Should().Contain("OrderId");
        result.TransformedXml.Should().Contain("12345");
        result.TransformedXml.Should().Contain("Test Customer");
        result.TransformedXml.Should().Contain("TotalItems");
        result.TransformedXml.Should().Contain("2");
        result.TransformedXml.Should().Contain("TotalQuantity");
        result.TransformedXml.Should().Contain("8");
        result.TransformedXml.Should().Contain("SKU-001");
        result.TransformedXml.Should().Contain("SKU-002");

        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received XML input for XSLT transformation test",
            "Loaded embedded XSLT stylesheet",
            "XSLT transformation completed successfully");

        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("flowKey");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be(ExampleFlowExecutionKeys.XsltTransformationTest);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("12345");
    }
}
