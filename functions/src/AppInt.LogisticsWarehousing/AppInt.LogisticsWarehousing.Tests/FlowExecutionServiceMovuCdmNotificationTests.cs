using AppInt.Common.FlowPlatform.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using System.Xml.Linq;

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
        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });
        var xml = XDocument.Parse(writtenBlob);
        var sendNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMCAID01//750/Send");
        var typesNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMCAID01//750");
        var commonNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/");
        var idocData = xml.Root?.Element(sendNs + "idocData");
        var controlRecord = idocData?.Element(typesNs + "EDI_DC40");
        var cancellationHeader = idocData?.Element(typesNs + "E2LTCAH001");
        var cancellationItem = cancellationHeader?.Element(typesNs + "E2LTCAI001");

        xml.Root?.Name.Should().Be(sendNs + "Send");
        controlRecord.Should().NotBeNull();
        controlRecord!.Element(commonNs + "IDOCTYP")?.Value.Should().Be("WMCAID01");
        controlRecord.Element(commonNs + "MESTYP")?.Value.Should().Be("WMCATO");
        cancellationHeader.Should().NotBeNull();
        cancellationHeader!.Element(typesNs + "LGNUM")?.Value.Should().Be("112");
        cancellationHeader.Element(typesNs + "TANUM")?.Value.Should().Be("9902560904");
        cancellationHeader.Element(typesNs + "CANCL")?.Value.Should().Be("X");
        cancellationItem.Should().NotBeNull();
        cancellationItem!.Element(typesNs + "TAPOS")?.Value.Should().Be("0001");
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
                "contextType": "Load",
                "payload": {
                  "id": "TO-hu-zodk2ac1pvxuytib3qfwo"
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
        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });
        var xml = XDocument.Parse(writtenBlob);
        var sendNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Idoc/3/WMTCID03//750/Send");
        var typesNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/WMTCID03//750");
        var inboundStorageUnit = xml.Root?
            .Element(sendNs + "idocData")?
            .Element(typesNs + "E2LTCOX002");

        inboundStorageUnit.Should().NotBeNull();
        inboundStorageUnit!.Element(typesNs + "LGNUM")?.Value.Should().Be("112");
        inboundStorageUnit.Element(typesNs + "LENUM")?.Value.Should().Be("hu-zodk2ac1pvxuytib3");
        inboundStorageUnit.Element(typesNs + "SQUIT")?.Value.Should().Be("X");
        inboundStorageUnit.Element(typesNs + "NLPLA")?.Value.Should().Be("MOVUDISCAR");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuHandlingUnitNotificationToSapWmtoco);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("HandlingUnitDiscarded");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("notificationId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("notif-discarded-001");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("payloadId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("TO-hu-zodk2ac1pvxuytib3qfwo");
    }
}
