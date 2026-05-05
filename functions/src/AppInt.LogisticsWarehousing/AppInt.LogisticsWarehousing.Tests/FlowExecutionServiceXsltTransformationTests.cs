using AppInt.Common.FlowPlatform.Interfaces;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Example.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceXsltTransformationTests : FlowExecutionServiceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_Transform_Xml_Using_Embedded_Xslt()
    {
        var testXmlInput = FixtureResourceLoader.LoadText("Fixtures/Inputs/example_xslt/test-order-input.xml");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        var sourceFileName = "test-order-input.xml";

        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            testXmlInput,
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
        result.TransformedXml.Should().Contain("<TotalItems>2</TotalItems>");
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
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(ExampleFlowExecutionKeys.XsltTransformationTest);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("12345");
    }
}
