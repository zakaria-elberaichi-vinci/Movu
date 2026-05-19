using AppInt.Common.FlowPlatform.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuCdmNotificationTests : FlowExecutionServiceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_Track_OrderLineCancelled_Cdm_Notification_Identifiers()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "cdm-orderline-cancelled-notification.json";
        const string payload = """
            {
              "notification": {
                "notificationType": "OrderLineCancelled",
                "notificationId": "notif-cancelled-001",
                "timeStamp": "2026-05-19T11:27:10.8885643+00:00",
                "contextType": "Order",
                "payload": {
                  "id": "TO-9902560904",
                  "order": "O-SH-4103106471",
                  "handlingUnitId": "00154106876200001993"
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

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuOrderNotificationToSapWmcato,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            CreateMetadata("cdm-orderline-cancelled"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmcaToSapWmcaFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.NotificationType.Should().Be("OrderLineCancelled");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuOrderNotificationToSapWmcato);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("OrderLineCancelled");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("notificationId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("notif-cancelled-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("payloadId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("TO-9902560904");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("O-SH-4103106471");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("00154106876200001993");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Track_HandlingUnitDiscarded_Cdm_Notification_Identifiers()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "cdm-handlingunit-discarded-notification.json";
        const string payload = """
            {
              "notification": {
                "notificationType": "HandlingUnitDiscarded",
                "notificationId": "notif-discarded-001",
                "timeStamp": "2026-05-19T11:27:10.8885643+00:00",
                "contextType": "HandlingUnit",
                "payload": {
                  "id": "HU-9902560904",
                  "order": "I-PO-4103106471",
                  "handlingUnitId": "00154106876200001993"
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

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuHandlingUnitNotificationToSapWmtoco,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            CreateMetadata("cdm-handlingunit-discarded"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.NotificationType.Should().Be("HandlingUnitDiscarded");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuHandlingUnitNotificationToSapWmtoco);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("HandlingUnitDiscarded");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("notificationId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("notif-discarded-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("payloadId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("HU-9902560904");
    }
}
