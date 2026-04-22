using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuWmtocoTests : FlowExecutionServiceTestBase
{
    [Theory]
    [InlineData("movu-wmtoco-orderline-rejected-input.json", "OrderLineRejected", "<E2LTCOX002", "<NLPLA>MOVUREJECT</NLPLA>", "corr-movu-wmtoco-rejected")]
    [InlineData("movu-wmtoco-orderline-processed-input.json", "OrderLineProcessed", "<E2LCOHU000", "<E2LTCOH003", "corr-movu-wmtoco-processed")]
    public async Task ExecuteAsync_Should_Transform_Movu_Wmtoco_Notification_Fixtures(
        string sourceFileName,
        string expectedNotificationType,
        string expectedXmlFragment1,
        string expectedXmlFragment2,
        string correlationId)
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            FixtureResourceLoader.LoadText($"Fixtures/Inputs/movu_wmtoco/{sourceFileName}"),
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = new RequestExecutionMetadata(correlationId, $"trace-{correlationId}");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.ConfirmationCount.Should().Be(1);
        result.NotificationType.Should().Contain(expectedNotificationType);
        result.IdocXml.Should().Contain(expectedXmlFragment1);
        result.IdocXml.Should().Contain(expectedXmlFragment2);
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().EndWith(".xml");
        result.Content.BusinessFlow.Should().Be("bemovu1120");

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });
        writtenBlob.Should().Be(result.IdocXml);

        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received Movu webhook notification input",
            "Transforming Movu webhook notifications to SAP WMTOCO confirmation IDOC",
            "Transformed Movu webhook notifications into SAP WMTOCO confirmation IDOC",
            "Sending transformed WMTOCO IDOC to blob storage",
            "Transformed WMTOCO IDOC written to blob storage");
        outcome.Traces.Should().NotContain(trace => trace.Level == "Warning");
        outcome.TrackedProperties.Should().ContainKey("notificationType").WhoseValue.Should().Contain(expectedNotificationType);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Expose_ServiceBus_Properties_And_Response_TrackedProperties_For_Rejected_Notification()
    {
        const string sourceFileName = "movu-wmtoco-orderline-rejected-input.json";
        var blobStorageGateway = new InMemoryBlobStorageGateway();

        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            FixtureResourceLoader.LoadText($"Fixtures/Inputs/movu_wmtoco/{sourceFileName}"),
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-wmtoco");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.MessageType.Should().Be("WMTOCO");
        result.BasicType.Should().Be("WMTCID03");

        outcome.ServiceBusProperties.Should().BeEquivalentTo(new ServiceBusProperties(
            "SAP",
            "Send",
            "IDocAsync",
            "1.0",
            "sbst-pubsub-app-integration-dev01",
            "WMTCID03"));

        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1");
        outcome.TrackedProperties.Should().ContainKey("messageType").WhoseValue.Should().Be("WMTOCO");
        outcome.TrackedProperties.Should().ContainKey("sourceSystem").WhoseValue.Should().Be("movu");

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, metadata);
        response.TrackedProperties.Should().BeEquivalentTo(outcome.TrackedProperties);

        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        var sbProps = jsonDocument.RootElement.GetProperty("serviceBusProperties");
        sbProps.GetProperty("domain").GetString().Should().Be("SAP");
        sbProps.GetProperty("topicName").GetString().Should().Be("sbst-pubsub-app-integration-dev01");
        sbProps.GetProperty("messageType").GetString().Should().Be("WMTCID03");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Remove_To_Prefix_From_Tanum_For_Outbound_Wmtoco()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-wmtoco-orderline-processed-to-prefix-input.json";
        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            FixtureResourceLoader.LoadText($"Fixtures/Inputs/movu_wmtoco/{sourceFileName}"),
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = ResolveExecutionService(serviceProvider);

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            CreateMetadata("movu-wmtoco-to-prefix"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.IdocXml.Should().Contain("<TANUM>4500098765</TANUM>");
        result.IdocXml.Should().NotContain("<TANUM>TO-4500098765</TANUM>");
    }
}
