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
        jsonDocument.RootElement.GetProperty("notification").GetProperty("notificationType").GetString().Should().Be("OrderLineCancelled");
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
        jsonDocument.RootElement.GetProperty("notification").GetProperty("notificationType").GetString().Should().Be("OrderLineProcessed");
        jsonDocument.RootElement.GetProperty("collectionName").GetString().Should().Be("notifications");
        jsonDocument.RootElement.GetProperty("versionId").GetString().Should().Be("1");
    }
}
