using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuInboundRoutingTests : FlowExecutionServiceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_Route_OrderLineCancelled_To_MovuWmcato()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-inbound-route-orderline-cancelled.json";
        const string payload = """
            {
              "notification": {
                "notificationType": "OrderLineCancelled",
                "notificationId": "notif-cancelled-001",
                "timeStamp": "2026-04-30T08:33:48.4898046+00:00",
                "contextType": "Order",
                "payload": {
                  "id": "TO-4500098765",
                  "order": "I-order-001",
                  "handlingUnitId": "hu-001"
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
        var metadata = CreateMetadata("movu-inbound-routing-cancelled");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuInboundRouteNotifications,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuInboundRoutingFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.TotalNotificationCount.Should().Be(1);
        result.RoutedNotificationCount.Should().Be(1);
        result.SkippedNotificationCount.Should().Be(0);
        result.Dispatches.Should().ContainSingle();

        var dispatch = result.Dispatches[0];
        dispatch.NotificationType.Should().Be("OrderLineCancelled");
        dispatch.Domain.Should().Be("movuInbound");
        dispatch.Action.Should().Be("notificationTransformed");
        dispatch.Service.Should().Be("orderCancellationWebhookNotification");
        dispatch.Version.Should().Be("1.0");
        dispatch.PartnerKey.Should().Be("movu-wmcato");

        var routedBlob = blobStorageGateway.GetText(new AppInt.Common.FlowPlatform.Contracts.BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = dispatch.Content.BlobFilePath
        });

        using var jsonDocument = JsonDocument.Parse(routedBlob);
        var notification = jsonDocument.RootElement.GetProperty("notification");
        notification.GetProperty("notificationType").GetString().Should().Be("OrderLineCancelled");
        notification.TryGetProperty("notificationsType", out _).Should().BeFalse();
        notification.TryGetProperty("notificationsId", out _).Should().BeFalse();
        jsonDocument.RootElement.GetProperty("collectionName").GetString().Should().Be("notifications");
        jsonDocument.RootElement.GetProperty("versionId").GetString().Should().Be("1");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Route_Single_Cdm_Notification_From_Notification_Property()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-inbound-route-notification-single.json";
        const string payload = """
            {
              "notification": {
                "notificationType": "OrderLineProcessed",
                "notificationId": "notif-processed-001",
                "timeStamp": "2026-04-30T08:33:48.4898046+00:00",
                "contextType": "Order",
                "payload": {
                  "id": "orderline-001",
                  "order": "I-order-001",
                  "handlingUnitId": "hu-001"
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
        var metadata = CreateMetadata("movu-inbound-routing-single");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuInboundRouteNotifications,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuInboundRoutingFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.TotalNotificationCount.Should().Be(1);
        result.RoutedNotificationCount.Should().Be(1);
        result.SkippedNotificationCount.Should().Be(0);
        result.Dispatches.Should().ContainSingle();
        result.Dispatches[0].NotificationType.Should().Be("OrderLineProcessed");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuInboundRouteNotifications);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("notificationTypes");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("OrderLineProcessed");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("routedCount");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("1");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("skippedCount");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("0");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("notificationIds");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("notif-processed-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("contextTypes");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("Order");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6Type").WhoseValue.Should().Be("payloadIds");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("orderline-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId7Type").WhoseValue.Should().Be("orderIds");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId7").WhoseValue.Should().Be("I-order-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId8Type").WhoseValue.Should().Be("handlingUnitIds");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId8").WhoseValue.Should().Be("hu-001");

        var dispatchContent = result.Dispatches[0].Content;
        dispatchContent.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        dispatchContent.BlobFileName.Should().Contain("movu_notifications_to_cdm_");
        dispatchContent.BlobFileName.Should().EndWith(".json");

        var routedBlob = blobStorageGateway.GetText(new AppInt.Common.FlowPlatform.Contracts.BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = dispatchContent.BlobFilePath
        });

        using var jsonDocument = JsonDocument.Parse(routedBlob);
        var notification = jsonDocument.RootElement.GetProperty("notification");
        notification.GetProperty("notificationType").GetString().Should().Be("OrderLineProcessed");
        notification.GetProperty("notificationId").GetString().Should().Be("notif-processed-001");
        notification.TryGetProperty("notificationsType", out _).Should().BeFalse();
        notification.TryGetProperty("notificationsId", out _).Should().BeFalse();
        jsonDocument.RootElement.GetProperty("collectionName").GetString().Should().Be("notifications");
        jsonDocument.RootElement.GetProperty("versionId").GetString().Should().Be("1");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Track_Routed_Notification_Business_Identifiers_For_Bundles()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-inbound-route-notification-bundle.json";
        const string payload = """
            {
              "notifications": [
                {
                  "notificationType": "OrderLineProcessed",
                  "notificationId": "a0a258a6-654b-4851-b572-6518f7aac46f",
                  "timeStamp": "2026-05-19T11:27:10.778041+00:00",
                  "contextType": "Order",
                  "payload": {
                    "id": "TO-9902560904",
                    "order": "O-SH-4103106471",
                    "terminalId": "T-CARR-O",
                    "gateId": "O-1",
                    "handlingUnitId": "00154106876200001993"
                  }
                },
                {
                  "notificationType": "OrderLineFinished",
                  "notificationId": "a0af5b43-cd7b-4816-af4b-be1f03a5797c",
                  "timeStamp": "2026-05-19T11:27:10.8885643+00:00",
                  "contextType": "Order",
                  "payload": {
                    "id": "TO-9902560904",
                    "order": "O-SH-4103106471",
                    "handlingUnitId": "00154106876200001993"
                  }
                }
              ]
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
                FlowExecutionKeys.MovuInboundRouteNotifications,
                sourceFileName,
                sourceFileName,
                ClaimCheckStorageAccountName,
                IncomingWebhookContainerName,
                IncomingWebhookFolderPath),
            CreateMetadata("movu-inbound-routing-bundle"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuInboundRoutingFlowResult>().Subject;
        result.TotalNotificationCount.Should().Be(2);
        result.RoutedNotificationCount.Should().Be(2);
        result.SkippedNotificationCount.Should().Be(0);

        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("OrderLineProcessed,OrderLineFinished");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("2");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("0");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("a0a258a6-654b-4851-b572-6518f7aac46f,a0af5b43-cd7b-4816-af4b-be1f03a5797c");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("Order");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("TO-9902560904");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId7").WhoseValue.Should().Be("O-SH-4103106471");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId8").WhoseValue.Should().Be("00154106876200001993");
    }
}
