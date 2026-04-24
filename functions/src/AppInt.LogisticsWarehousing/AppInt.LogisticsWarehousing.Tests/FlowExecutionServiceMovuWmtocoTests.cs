using System.Text.Json;
using System.Text.Json.Nodes;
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
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Contain(expectedNotificationType);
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
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("messageType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("WMTOCO");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("sourceSystem");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("movu");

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
    public async Task ExecuteAsync_Should_End_Gracefully_When_Movu_Wmtoco_Notification_Type_Is_Not_Supported()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-wmtoco-orderline-created-input.json";
        const string payload = """
            {
              "notificationsType": "OrderLineCreated",
              "notificationsId": "notif-created-001",
              "timeStamp": "2026-04-23T06:01:14Z",
              "contextType": "TransferOrder",
              "payload": {
                "id": "TO-4500098765",
                "order": "O-1234",
                "terminalId": "TERM-01",
                "gateId": "GATE-01",
                "handlingUnitId": "HU-20001"
              }
            }
            """;
        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            payload,
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-wmtoco-unsupported");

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
        result.ConfirmationCount.Should().Be(0);
        result.NotificationType.Should().Be("OrderLineCreated");
        result.IdocXml.Should().BeEmpty();
        result.Content.BlobFilePath.Should().BeEmpty();
        result.Content.BlobFileName.Should().BeEmpty();
        result.Content.BusinessFlow.Should().Be("bemovu1120");

        outcome.ServiceBusProperties.Should().BeNull();
        outcome.Traces.Select(trace => trace.Message).Should().Contain("No WMTOCO mappings were produced. Flow ended gracefully without blob upload or service bus dispatch.");
        outcome.Traces.Select(trace => trace.Message).Should().NotContain("Sending transformed WMTOCO IDOC to blob storage");
        outcome.Traces.Select(trace => trace.Message).Should().NotContain("Transformed WMTOCO IDOC written to blob storage");

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, metadata);
        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        jsonDocument.RootElement.TryGetProperty("serviceBusProperties", out _).Should().BeFalse();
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

    [Fact]
    public async Task ExecuteAsync_Should_Return_Base64_Response_When_Requested()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-wmtoco-orderline-processed-input.json";
        SeedInputBlob(
            blobStorageGateway,
            sourceFileName,
            FixtureResourceLoader.LoadText($"Fixtures/Inputs/movu_wmtoco/{sourceFileName}"),
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-wmtoco-base64");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath,
                responseFormat: FlowResponseFormat.Base64),
            metadata,
            CancellationToken.None);

        outcome.Result.Should().BeAssignableTo<JsonNode>();

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, metadata);
        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        var resultElement = jsonDocument.RootElement.GetProperty("result");

        resultElement.TryGetProperty("content", out var contentElement).Should().BeTrue();
        contentElement.TryGetProperty("base64Content", out var base64ContentElement).Should().BeTrue();
        contentElement.TryGetProperty("blob-filePath", out _).Should().BeFalse();
        contentElement.TryGetProperty("contentType", out var contentTypeElement).Should().BeTrue();
        contentTypeElement.GetString().Should().Be("application/xml");

        var base64Content = base64ContentElement.GetString()!;
        var decodedXml = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64Content));
        decodedXml.Should().Contain("<E2LCOHU000");

        resultElement.TryGetProperty("idocXml", out var idocXmlElement).Should().BeTrue();
        idocXmlElement.GetString().Should().Be(decodedXml);
    }
}
