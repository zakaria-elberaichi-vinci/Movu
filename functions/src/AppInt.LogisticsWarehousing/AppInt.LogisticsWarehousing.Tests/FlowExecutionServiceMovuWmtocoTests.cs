using System.Text.Json;
using System.Xml.Linq;
using AppInt.Common.FlowPlatform.Contracts;
using AppInt.Common.FlowPlatform.Models;
using AppInt.Common.FlowPlatform.Services;
using AppInt.Common.FlowPlatform.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuWmtocoTests : FlowExecutionServiceTestBase
{
    [Theory]
    [InlineData("movu-wmtoco-orderline-rejected-input.json", "OrderLineRejected", true, false, "corr-movu-wmtoco-rejected")]
    [InlineData("movu-wmtoco-orderline-processed-input.json", "OrderLineProcessed", false, true, "corr-movu-wmtoco-processed")]
    public async Task ExecuteAsync_Should_Transform_Movu_Wmtoco_Notification_Fixtures(
        string sourceFileName,
        string expectedNotificationType,
        bool expectInboundSegment,
        bool expectOutboundSegments,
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
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().Contain("cdm_in_ordernotification_to_sap_wmtoco_");
        result.Content.BlobFileName.Should().EndWith(".xml");
        result.Content.BusinessFlow.Should().Be("bemovu1120");

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });

        var xml = XDocument.Parse(writtenBlob);
        var sendNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send");
        var typesNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750");
        var idocData = xml.Root?.Element(sendNs + "idocData");
        idocData.Should().NotBeNull();

        if (expectInboundSegment)
        {
            idocData!.Element(typesNs + "E2LTCOX002").Should().NotBeNull();
            idocData.Element(typesNs + "E2LTCOX002")!.Element(typesNs + "NLPLA")?.Value.Should().Be("MOVUREJECT");
        }

        if (expectOutboundSegments)
        {
            idocData!.Element(typesNs + "E2LCOHU000").Should().NotBeNull();
            idocData.Element(typesNs + "E2LTCOH003").Should().NotBeNull();
        }

        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received Movu webhook notification input",
            "Transforming Movu webhook notifications to SAP WMTOCO confirmation IDOC",
            "Transformed Movu webhook notifications into SAP WMTOCO confirmation IDOC",
            "Sending transformed WMTOCO IDOC to blob storage",
            "Transformed WMTOCO IDOC written to blob storage");
        outcome.Traces.Should().NotContain(trace => trace.Level == "Warning");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Contain(expectedNotificationType);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("notificationId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().NotBeEmpty();
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("payloadId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().NotBeEmpty();
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().NotBeEmpty();
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().NotBeEmpty();
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuWmtocoToSapWmtoco);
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

        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("OrderLineRejected");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuWmtocoToSapWmtoco);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("notificationId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("notif-in-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("payloadId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("4500012345");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("I-7890");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("HU-10001");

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
              "notification": {
                "notificationType": "OrderLineCreated",
                "notificationId": "notif-created-001",
                "timeStamp": "2026-04-23T06:01:14Z",
                "contextType": "TransferOrder",
                "payload": {
                  "id": "TO-4500098765",
                  "order": "O-1234",
                  "terminalId": "TERM-01",
                  "gateId": "GATE-01",
                  "handlingUnitId": "HU-20001"
                }
              },
              "versionId": "1",
              "collectionName": "notifications"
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
        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });
        var xml = XDocument.Parse(writtenBlob);
        var sendNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send");
        var typesNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750");
        var tanums = xml.Root?
            .Element(sendNs + "idocData")?
            .Descendants(typesNs + "TANUM")
            .Select(element => element.Value)
            .ToList() ?? [];

        tanums.Should().Contain("4500098765");
        tanums.Should().NotContain("TO-4500098765");
    }

}
