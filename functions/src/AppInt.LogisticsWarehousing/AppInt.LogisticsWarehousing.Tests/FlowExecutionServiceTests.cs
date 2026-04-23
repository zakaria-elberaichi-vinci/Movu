using System.Net;
using System.Text;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Handlers;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Inbound;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceTests
{
    private const string MovuOrdersBaseUrl = "https://test-movu-apim.azure-api.net/movu-outbound/api/v3/orders";
    private const string MovuHandlingUnitsBaseUrl = "https://test-movu-apim.azure-api.net/movu-outbound/api/v3/handlingunits";
    private const string ClaimCheckStorageAccountName = "staappintegrationdev01";
    private const string ClaimCheckContainerName = "movu-flow";
    private const string IncomingWebhookContainerName = "incoming-webhooks";
    private const string IncomingWebhookFolderPath = "movu/wmtoco/20260421";

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Raw_XDocument_Input()
    {
        var idocXml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>O</BETYP>
      <LZNUM>12345</LZNUM>
      <TANUM>987654321</TANUM>
      <PLDAT>20250415</PLDAT>
      <PZEIT>143000</PZEIT>
      <REFNR>REF-001</REFNR>
      <TAPRI>5</TAPRI>
      <LGTOR>GATE-01</LGTOR>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
        <CHARG>BATCH001</CHARG>
        <VLENR>HU-OUT-001</VLENR>
        <Z1LTORI>
          <VSOLA>100</VSOLA>
          <ALTME>EA</ALTME>
          <BRGEW>150.5</BRGEW>
        </Z1LTORI>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_LENGTH_CM</ATNAM>
          <AUSP1>120</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_WIDTH_CM</ATNAM>
          <AUSP1>80</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_HEIGHT_CM</ATNAM>
          <AUSP1>100</AUSP1>
        </ZMATMAS_CLAF>
        <Z1MOVU_STCAT>
          <MOV_STCAT>CAT1</MOV_STCAT>
          <MOV_CRTYP>EURO</MOV_CRTYP>
          <MOV_CPROP>PROP1</MOV_CPROP>
        </Z1MOVU_STCAT>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new { idocXml })
            },
            new RequestExecutionMetadata("corr-movu", "trace-movu"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowRequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "input");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Read_XDocument_Input_From_ClaimsCheck_Reference()
    {
        var idocXml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>O</BETYP>
      <LZNUM>12345</LZNUM>
      <TANUM>987654321</TANUM>
      <REFNR>REF-001</REFNR>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-blob", "trace-movu-blob"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MovuOrderId.Should().Be("O-12345");
        result.OrderLineCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Extract_TrackedProperties_From_Movu_Idoc()
    {
        var idocXml = BuildMovuIdocWithControlRecord("0000000224041613", "I", "TO-0002242283");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Created, @"{""created"":true}", "Created")
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-tracked", "trace-movu-tracked"),
            CancellationToken.None);

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041613");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("messageType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMTORD");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("idocType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMTOID01");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("RCVPRN");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(
            outcome,
            new RequestExecutionMetadata("corr-movu-tracked", "trace-movu-tracked"));

        response.TrackedProperties.Should().BeEquivalentTo(outcome.TrackedProperties);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Transform_Movu_Wmtoco_Notifications_And_Return_TrackedProperties_And_SbProps()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-wmtoco-orderline-rejected-input.json";
        blobStorageGateway.SeedText(
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath,
            sourceFileName,
            FixtureResourceLoader.LoadText($"Fixtures/Inputs/movu_wmtoco/{sourceFileName}"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-wmtoco", "trace-movu-wmtoco");

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = ClaimCheckStorageAccountName,
                    container = IncomingWebhookContainerName,
                    folderPath = IncomingWebhookFolderPath,
                    fileName = sourceFileName
                }),
                Metadata = new Dictionary<string, string>
                {
                    ["sourceFileName"] = sourceFileName
                }
            },
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MessageType.Should().Be("WMTOCO");
        result.BasicType.Should().Be("WMTCID03");
        result.ConfirmationCount.Should().Be(1);
        result.NotificationType.Should().Contain("OrderLineRejected");
        result.IdocXml.Should().Contain("<E2LTCOX002");
        result.IdocXml.Should().Contain("<NLPLA>MOVUREJECT</NLPLA>");
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().EndWith(".xml");
        result.Content.BusinessFlow.Should().Be("bemovu1120");
        outcome.ServiceBusProperties.Should().BeEquivalentTo(new ServiceBusProperties("SAP", "Send", "IDocAsync", "1.0", "sbst-pubsub-app-integration-dev01", "WMTCID03"));

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });
        writtenBlob.Should().Be(result.IdocXml);

        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Contain("OrderLineRejected");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("messageType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("WMTOCO");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("sourceSystem");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("movu");
        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received Movu webhook notification input",
            "Transforming Movu webhook notifications to SAP WMTOCO confirmation IDOC",
            "Transformed Movu webhook notifications into SAP WMTOCO confirmation IDOC",
            "Sending transformed WMTOCO IDOC to blob storage",
            "Transformed WMTOCO IDOC written to blob storage");
        outcome.Traces.Should().NotContain(trace => trace.Level == "Warning");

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
    public async Task ExecuteAsync_Should_Transform_Movu_Wmtoco_Processed_Notification_Successfully()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "movu-wmtoco-orderline-processed-input.json";
        blobStorageGateway.SeedText(
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath,
            sourceFileName,
            FixtureResourceLoader.LoadText($"Fixtures/Inputs/movu_wmtoco/{sourceFileName}"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-wmtoco-processed", "trace-movu-wmtoco-processed");

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = ClaimCheckStorageAccountName,
                    container = IncomingWebhookContainerName,
                    folderPath = IncomingWebhookFolderPath,
                    fileName = sourceFileName
                }),
                Metadata = new Dictionary<string, string>
                {
                    ["sourceFileName"] = sourceFileName
                }
            },
            metadata,
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.ConfirmationCount.Should().Be(1);
        result.NotificationType.Should().Be("OrderLineProcessed");
        result.IdocXml.Should().Contain("<E2LCOHU000");
        result.IdocXml.Should().Contain("<E2LTCOH003");
        result.IdocXml.Should().Contain("<E2LTCOI004");
        result.IdocXml.Should().Contain("<ARCKEY xmlns=\"http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/\">PENDING_CORRELATION</ARCKEY>");
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().EndWith(".xml");
        result.Content.BusinessFlow.Should().Be("bemovu1120");
        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received Movu webhook notification input",
            "Transforming Movu webhook notifications to SAP WMTOCO confirmation IDOC",
            "Transformed Movu webhook notifications into SAP WMTOCO confirmation IDOC",
            "Sending transformed WMTOCO IDOC to blob storage",
            "Transformed WMTOCO IDOC written to blob storage");
        outcome.Traces.Should().NotContain(trace => trace.Level == "Warning");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("notificationType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("OrderLineProcessed");

        blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        }).Should().Be(result.IdocXml);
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
        blobStorageGateway.SeedText(
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath,
            sourceFileName,
            payload);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-wmtoco-unsupported", "trace-movu-wmtoco-unsupported");

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = ClaimCheckStorageAccountName,
                    container = IncomingWebhookContainerName,
                    folderPath = IncomingWebhookFolderPath,
                    fileName = sourceFileName
                }),
                Metadata = new Dictionary<string, string>
                {
                    ["sourceFileName"] = sourceFileName
                }
            },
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
        const string payload = """
            {
              "notificationsType": "OrderLineProcessed",
              "notificationsId": "notif-out-001",
              "timeStamp": "2026-03-31T11:00:00Z",
              "contextType": "TransferOrder",
              "payload": {
                "id": "TO-4500098765",
                "order": "O-1234",
                "terminalId": "TERM-02",
                "gateId": "GATE-03",
                "handlingUnitId": "HU-20002"
              }
            }
            """;
        blobStorageGateway.SeedText(
            ClaimCheckStorageAccountName,
            IncomingWebhookContainerName,
            IncomingWebhookFolderPath,
            sourceFileName,
            payload);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuWmtocoToSapWmtoco,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = ClaimCheckStorageAccountName,
                    container = IncomingWebhookContainerName,
                    folderPath = IncomingWebhookFolderPath,
                    fileName = sourceFileName
                }),
                Metadata = new Dictionary<string, string>
                {
                    ["sourceFileName"] = sourceFileName
                }
            },
            new RequestExecutionMetadata("corr-movu-wmtoco-to-prefix", "trace-movu-wmtoco-to-prefix"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuWmtocoToSapWmtocoFlowResult>().Subject;
        result.IdocXml.Should().Contain("<TANUM>4500098765</TANUM>");
        result.IdocXml.Should().NotContain("<TANUM>TO-4500098765</TANUM>");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Patch_When_Movu_Order_Already_Exists()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? SubscriptionKey)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.OK, @"{""id"":""I-TO-12345""}", "OK"),
                CreateResponse(HttpStatusCode.OK, @"{""patched"":true}", "OK")
            },
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-patch", "trace-movu-patch"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.ResponsePayload.Should().Contain(@"""patched"":true");
        requests.Select(r => r.Method).Should().Equal("GET", "PATCH");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            $"{MovuOrdersBaseUrl}/I-TO-12345");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Post_When_Movu_Order_Does_Not_Exist()
    {
        var idocXml = FixtureResourceLoader.LoadText(
            "Fixtures/Inputs/sap_wmtoid01_to_movu_order/sap-wmtoid01-order-success-input.xml");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Created, @"{""created"":true}", "Created")
            },
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-post", "trace-movu-post"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.ResponsePayload.Should().Contain(@"""created"":true");
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            MovuOrdersBaseUrl);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Patch_After_Post_Conflict_When_Order_Was_Created_In_Parallel()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Conflict, @"{""error"":""already_exists""}", "Conflict"),
                CreateResponse(HttpStatusCode.OK, @"{""patchedAfterConflict"":true}", "OK")
            },
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-patch-after-conflict", "trace-movu-patch-after-conflict"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.ResponsePayload.Should().Contain(@"""patchedAfterConflict"":true");
        requests.Select(r => r.Method).Should().Equal("GET", "POST", "PATCH");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            MovuOrdersBaseUrl,
            $"{MovuOrdersBaseUrl}/I-TO-12345");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Cancel_Movu_Order_Line_For_Wmcaid01()
    {
        var idocXml = FixtureResourceLoader.LoadText(
            "Fixtures/Inputs/sap_wmcaid01_to_movu_cancel_order_line/sap-wmcaid01-cancel-success-input.xml");

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "cancel-idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? SubscriptionKey)>();
        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.OK, @"{""cancelled"":true}", "OK"),
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuCancelOrderLine,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "cancel-idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-cancel", "trace-movu-cancel"),
            CancellationToken.None);

        using var expectedResultDocument = JsonDocument.Parse(
            FixtureResourceLoader.LoadText(
                "Fixtures/Outputs/sap_wmcaid01_to_movu_cancel_order_line/movu-cancel-order-line-flow-success.json"));
        var expectedResult = expectedResultDocument.RootElement;

        var result = outcome.Result.Should().BeOfType<MovuCancelOrderLineFlowResult>().Subject;
        result.Success.Should().Be(expectedResult.GetProperty("success").GetBoolean());
        result.OrderId.Should().Be(expectedResult.GetProperty("orderId").GetString());
        result.OrderLineId.Should().Be(expectedResult.GetProperty("orderLineId").GetString());
        result.RequestPayload.Should().Contain("<E1LTCAH>");
        result.RequestPayload.Should().Contain("<CNAME>I-TO-0002242283</CNAME>");
        result.RequestPayload.Should().Contain("<TANUM>4500098765</TANUM>");
        result.ResponsePayload.Should().Contain(@"""cancelled"":true");

        requests.Select(r => r.Method).Should().Equal("POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-0002242283/orderlines/TO-4500098765/cancel");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");
        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received SAP IDOC input",
            "Mapped SAP cancellation IDOC to Movu cancel request",
            "Serialized SAP cancellation IDOC to XML",
            "Sending cancellation request to Movu outbound API via APIM",
            "Movu cancellation API call successful");

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041614");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("idocType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMCAID01");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("RCVPRN");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("flowKey");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuCancelOrderLine);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType5").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("I-TO-0002242283");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType6").WhoseValue.Should().Be("orderLineId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("TO-4500098765");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_Cancel_Idoc_Is_Missing_OrderId()
    {
        var idocXml = BuildMovuCancellationIdoc(
            docNum: "0000000224041615",
            orderId: string.Empty,
            transferOrderNumber: "4500098765");

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "cancel-idoc-missing-order.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.OK, @"{""cancelled"":true}", "OK"));

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuCancelOrderLine,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "cancel-idoc-missing-order.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-cancel-missing-order", "trace-movu-cancel-missing-order"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        exception.Which.Message.Should().Contain("Could not map cancellation order id");
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Cancel_Failure()
    {
        var idocXml = BuildMovuCancellationIdoc(
            docNum: "0000000224041616",
            orderId: "I-TO-0002242283",
            transferOrderNumber: "4500098765");

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "cancel-idoc-fail.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.InternalServerError, @"{""error"":""cancel_failed""}", "Internal Server Error"));

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-cancel-fail", "trace-movu-cancel-fail");

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuCancelOrderLine,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "cancel-idoc-fail.xml"
                })
            },
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(
            exception.Which,
            metadata,
            includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041616");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMCAID01");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuCancelOrderLine);
        response.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("I-TO-0002242283");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("TO-4500098765");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Update_Movu_HandlingUnit_StorageProfile_For_Wmmbxy()
    {
        var idocXml = BuildMovuWmmbxyIdoc(
            docNum: "0000000224041617",
            includeMissingHandlingUnitSegment: true);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "wmmbxy-idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body, string? SubscriptionKey)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.OK, @"{""updated"":true}", "OK"),
                CreateResponse(HttpStatusCode.OK, @"{""updated"":true}", "OK"),
                CreateResponse(HttpStatusCode.OK, @"{""updated"":true}", "OK")
            },
            onRequest: (request, body) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    body,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "wmmbxy-idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-wmmbxy", "trace-movu-wmmbxy"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuUpdateHandlingUnitStorageProfileFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.UpdatedHandlingUnitCount.Should().Be(3);

        requests.Select(r => r.Method).Should().Equal("PATCH", "PATCH", "PATCH");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuHandlingUnitsBaseUrl}/HU-20001/storageprofile",
            $"{MovuHandlingUnitsBaseUrl}/HU-20002/storageprofile",
            $"{MovuHandlingUnitsBaseUrl}/HU-20003/storageprofile");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");

        using var firstPayload = JsonDocument.Parse(requests[0].Body!);
        firstPayload.RootElement.GetProperty("quality").GetString().Should().Be("A");
        firstPayload.RootElement.GetProperty("bestBefore").GetString().Should().Be("2026-05-01T00:00:00Z");

        using var secondPayload = JsonDocument.Parse(requests[1].Body!);
        secondPayload.RootElement.GetProperty("quality").GetString().Should().Be("Q");
        secondPayload.RootElement.TryGetProperty("bestBefore", out _).Should().BeFalse();

        using var thirdPayload = JsonDocument.Parse(requests[2].Body!);
        thirdPayload.RootElement.GetProperty("quality").GetString().Should().Be("S");

        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received SAP IDOC input",
            "Mapping SAP WMMBXY IDOC to Movu handling unit storage profile updates",
            "Mapped SAP WMMBXY IDOC to Movu handling unit storage profile updates");
        outcome.Traces.Should().Contain(trace => trace.Level == "Warning" && trace.Message.Contains("Skipped WMMBXY segment"));

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041617");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMMBXY");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMMBID02");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile);
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Wmmbxy_Update_Failure()
    {
        var idocXml = BuildMovuWmmbxyIdoc(
            docNum: "0000000224041618",
            includeMissingHandlingUnitSegment: false);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "wmmbxy-idoc-fail.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.InternalServerError, @"{""error"":""storage_profile_failed""}", "Internal Server Error"));

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-wmmbxy-fail", "trace-movu-wmmbxy-fail");

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "wmmbxy-idoc-fail.xml"
                })
            },
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(
            exception.Which,
            metadata,
            includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041618");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMMBXY");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMMBID02");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Full_HandlingUnits_Zsaldi_When_Exidv_Is_Empty()
    {
        var requestXml = BuildZsaldiRequestIdoc(
            docNum: "0000000224041619",
            exidv: string.Empty);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "zsaldi-full.xml", requestXml);

        var requests = new List<(string Method, string Url, string? SubscriptionKey)>();
        var responseBody = """
            [
              {
                "id": "HU-20001",
                "storageProfile": {
                  "stockId": "12345-EA-BATCH01",
                  "quality": "A",
                  "quantity": 10,
                  "bestBefore": "2026-06-01T00:00:00Z"
                }
              },
              {
                "id": "HU-20002",
                "storageProfile": {
                  "stockId": "77-KG-BATCH02",
                  "quality": "Q",
                  "quantity": 5
                }
              },
              {
                "id": "HU-20003",
                "storageProfile": {
                  "stockId": "88-PL-BATCH03",
                  "quality": "S",
                  "quantity": "2"
                }
              }
            ]
            """;

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.OK, responseBody, "OK"),
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuHandlingUnitsZsaldi,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "zsaldi-full.xml"
                }),
                Metadata = new Dictionary<string, string>
                {
                    ["sourceFileName"] = "zsaldi-full.xml"
                }
            },
            new RequestExecutionMetadata("corr-zsaldi-full", "trace-zsaldi-full"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuHandlingUnitsZsaldiFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MessageType.Should().Be("ZSALDI");
        result.RecordCount.Should().Be(3);
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().EndWith(".xml");
        outcome.ServiceBusProperties.Should().BeEquivalentTo(new ServiceBusProperties("SAP", "Send", "IDocAsync", "1.0", "sbst-pubsub-app-integration-dev01", "ZSALDI"));

        requests.Select(r => r.Method).Should().Equal("GET");
        requests.Select(r => r.Url).Should().Equal($"{MovuHandlingUnitsBaseUrl}");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });

        writtenBlob.Should().Contain("<ZSALDI>");
        writtenBlob.Should().Contain("<ZZSALDI01>");
        writtenBlob.Should().Contain("<EXIDV>HU-20001</EXIDV>");
        writtenBlob.Should().Contain("<MATNR>000000000000012345</MATNR>");
        writtenBlob.Should().Contain("<ALTME>EA</ALTME>");
        writtenBlob.Should().Contain("<CHARG>BATCH01</CHARG>");
        writtenBlob.Should().Contain("<CLABS>10</CLABS>");
        writtenBlob.Should().Contain("<CINSM>5</CINSM>");
        writtenBlob.Should().Contain("<SPEME>2</SPEME>");

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041619");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("messageType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("ZSALDI");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("idocType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("ZZSALDI01");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("RCVPRN");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("flowKey");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuHandlingUnitsZsaldi);
        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received SAP ZSALDI input",
            "Fetching handling units from Movu outbound API via APIM",
            "Received handling units from Movu outbound API",
            "Mapping Movu handling units to SAP ZSALDI XML",
            "Mapped Movu handling units to SAP ZSALDI XML",
            "Sending mapped ZSALDI XML to blob storage",
            "Mapped ZSALDI XML written to blob storage");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Single_HandlingUnit_Zsaldi_When_Exidv_Is_Set()
    {
        var requestXml = BuildZsaldiRequestIdoc(
            docNum: "0000000224041620",
            exidv: "HU-30001");

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "zsaldi-single.xml", requestXml);

        var requests = new List<(string Method, string Url)>();
        var responseBody = """
            {
              "id": "HU-30001",
              "storageProfile": {
                "stockId": "999-EA-BATCH99",
                "quality": "A",
                "quantity": 3,
                "bestBefore": "2026-07-15T00:00:00Z"
              }
            }
            """;

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.OK, responseBody, "OK"),
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuHandlingUnitsZsaldi,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "zsaldi-single.xml"
                }),
                Metadata = new Dictionary<string, string>
                {
                    ["sourceFileName"] = "zsaldi-single.xml"
                }
            },
            new RequestExecutionMetadata("corr-zsaldi-single", "trace-zsaldi-single"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuHandlingUnitsZsaldiFlowResult>().Subject;
        result.RecordCount.Should().Be(1);

        requests.Select(r => r.Method).Should().Equal("GET");
        requests.Select(r => r.Url).Should().Equal($"{MovuHandlingUnitsBaseUrl}/HU-30001");

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });

        writtenBlob.Should().Contain("<EXIDV>HU-30001</EXIDV>");
        writtenBlob.Should().Contain("<MATNR>000000000000000999</MATNR>");
        writtenBlob.Should().Contain("<CLABS>3</CLABS>");

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041620");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("idocType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("ZZSALDI01");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("RCVPRN");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("flowKey");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuHandlingUnitsZsaldi);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType5").WhoseValue.Should().Be("queryMode");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("single");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType6").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("HU-30001");
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Create_Standardized_Success_For_Order_Outbound_Flow()
    {
        var idocXml = FixtureResourceLoader.LoadText(
            "Fixtures/Inputs/sap_wmtoid01_to_movu_order/sap-wmtoid01-order-success-input.xml");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc-success.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Created, @"{""created"":true}", "Created")
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-order-success", "trace-movu-order-success");

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc-success.xml"
                })
            },
            metadata,
            CancellationToken.None);

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, metadata);

        using var expectedResultDocument = JsonDocument.Parse(
            FixtureResourceLoader.LoadText(
                "Fixtures/Outputs/sap_wmtoid01_to_movu_order/movu-order-flow-success.json"));
        var expectedResult = expectedResultDocument.RootElement;

        response.Status.Should().Be(expectedResult.GetProperty("status").GetString());
        response.Flow.Key.Should().Be(expectedResult.GetProperty("flowKey").GetString());

        var result = response.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.Success.Should().Be(expectedResult.GetProperty("success").GetBoolean());
        result.MovuOrderId.Should().Be(expectedResult.GetProperty("movuOrderId").GetString());
        result.OrderLineCount.Should().Be(expectedResult.GetProperty("orderLineCount").GetInt32());
    }

    [Fact]
    public async Task ExecuteAsync_Should_Serialize_Integer_Quantity_For_Movu_Order_Lines()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            },
            onRequest: (_, requestBody) => capturedRequestBody = requestBody);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-integer", "trace-movu-integer"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var quantity = payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("storageProfile")
            .GetProperty("quantity");

        quantity.ValueKind.Should().Be(JsonValueKind.Number);
        quantity.GetInt32().Should().Be(100);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Omit_Fractional_Quantity_For_Movu_Order_Lines()
    {
        var idocXml = BuildMovuIdocWithQuantity("0.100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            },
            onRequest: (_, requestBody) => capturedRequestBody = requestBody);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-fractional", "trace-movu-fractional"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var storageProfile = payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("storageProfile");

        storageProfile.TryGetProperty("quantity", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Omit_Priority_When_Due_Is_Missing()
    {
        var idocXml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>I</BETYP>
      <LZNUM>TO-12345</LZNUM>
      <TANUM>987654321</TANUM>
      <REFNR>REF-001</REFNR>
      <LGTOR>GATE-01</LGTOR>
      <PLDAT>00000000</PLDAT>
      <PZEIT>000000</PZEIT>
      <TAPRI>5</TAPRI>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
        <CHARG>BATCH001</CHARG>
        <BESTQ>A</BESTQ>
        <NLENR>HU-IN-001</NLENR>
        <Z1LTORI>
          <VSOLA>100</VSOLA>
          <ALTME>EA</ALTME>
          <BRGEW>150.5</BRGEW>
        </Z1LTORI>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_LENGTH_CM</ATNAM>
          <AUSP1>120</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_WIDTH_CM</ATNAM>
          <AUSP1>80</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_HEIGHT_CM</ATNAM>
          <AUSP1>100</AUSP1>
        </ZMATMAS_CLAF>
        <Z1MOVU_STCAT>
          <MOV_STCAT>CAT1</MOV_STCAT>
          <MOV_CRTYP>EURO</MOV_CRTYP>
        </Z1MOVU_STCAT>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            },
            onRequest: (_, requestBody) => capturedRequestBody = requestBody);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-priority", "trace-movu-priority"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var root = payloadDocument.RootElement;
        root.TryGetProperty("due", out _).Should().BeFalse();
        root.TryGetProperty("priority", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Invalid_ClaimsCheck_Input_For_XDocument_Flow()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create(new InMemoryBlobStorageGateway());
        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input"
                })
            },
            new RequestExecutionMetadata("corr-flow-invalid", "trace-flow-invalid"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowRequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "input.fileName");
    }

    [Fact]
    public void FlowResponseFactory_Should_Include_Traces_On_Error()
    {
        var factory = new FlowResponseFactory();
        var traces = new[]
        {
            new FlowTrace(DateTimeOffset.UtcNow, "Information", "trace message")
        };

        var response = factory.CreateError(
            new FlowExecutionException("ping-google", "boom", traces),
            new RequestExecutionMetadata("corr-error", "trace-error"),
            includeExceptionDetails: false);

        response.Traces.Should().BeEquivalentTo(traces);
        response.Error.Code.Should().Be("flow_execution_failed");
        response.TrackedProperties.Should().BeEmpty();
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Error_After_Handler_Failure()
    {
        var idocXml = BuildMovuIdocWithControlRecord("0000000224041613", "I", "TO-0002242283");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.InternalServerError, @"{""error"":""upstream_failed""}", "Internal Server Error"));

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-fail", "trace-movu-fail");

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(
            exception.Which,
            metadata,
            includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041613");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("messageType");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMTORD");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("idocType");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMTOID01");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("RCVPRN");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
    }

    [Fact]
    public void FlowResponseFactory_Should_Return_Empty_TrackedProperties_On_Early_Error_And_Serialize_Object()
    {
        var factory = new FlowResponseFactory();
        var response = factory.CreateError(
            new FlowRequestValidationException(
                "invalid",
                [new ErrorDetail("flowKey", "The flowKey field is required.")]),
            new RequestExecutionMetadata("corr-early", "trace-early"),
            includeExceptionDetails: false);

        response.TrackedProperties.Should().BeEmpty();

        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        jsonDocument.RootElement.TryGetProperty("trackedProperties", out var trackedProperties).Should().BeTrue();
        trackedProperties.ValueKind.Should().Be(JsonValueKind.Object);
        trackedProperties.EnumerateObject().Should().BeEmpty();
    }

    private static string BuildMovuIdocWithQuantity(string quantity) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>I</BETYP>
      <LZNUM>TO-12345</LZNUM>
      <TANUM>987654321</TANUM>
      <REFNR>REF-001</REFNR>
      <LGTOR>GATE-01</LGTOR>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
        <CHARG>BATCH001</CHARG>
        <BESTQ>A</BESTQ>
        <NLENR>HU-IN-001</NLENR>
        <Z1LTORI>
          <VSOLA>{quantity}</VSOLA>
          <ALTME>EA</ALTME>
          <BRGEW>150.5</BRGEW>
        </Z1LTORI>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_LENGTH_CM</ATNAM>
          <AUSP1>120</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_WIDTH_CM</ATNAM>
          <AUSP1>80</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_HEIGHT_CM</ATNAM>
          <AUSP1>100</AUSP1>
        </ZMATMAS_CLAF>
        <Z1MOVU_STCAT>
          <MOV_STCAT>CAT1</MOV_STCAT>
          <MOV_CRTYP>EURO</MOV_CRTYP>
        </Z1MOVU_STCAT>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

    private static string BuildMovuCancellationIdoc(string docNum, string orderId, string transferOrderNumber) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<WMCAID01>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>{docNum}</DOCNUM>
      <IDOCTYP>WMCAID01</IDOCTYP>
      <MESTYP>WMCATO</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <E1LTCAH>
      <CNAME>{orderId}</CNAME>
      <TANUM>{transferOrderNumber}</TANUM>
    </E1LTCAH>
  </IDOC>
</WMCAID01>";

    private static string BuildMovuWmmbxyIdoc(string docNum, bool includeMissingHandlingUnitSegment) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMMBID02>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>{docNum}</DOCNUM>
      <IDOCTYP>WMMBID02</IDOCTYP>
      <MESTYP>WMMBXY</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <E1MBXYH>
    <E1MBXYI>
      <SHKZG>H</SHKZG>
      <INSMK>A</INSMK>
      <VFDAT>20260430</VFDAT>
      <Z1MBXYI>
        <EXIDV>HU-IGNORE</EXIDV>
      </Z1MBXYI>
    </E1MBXYI>
    <E1MBXYI>
      <SHKZG>S</SHKZG>
      <INSMK></INSMK>
      <VFDAT>20260501</VFDAT>
      <Z1MBXYI>
        <EXIDV>HU-20001</EXIDV>
      </Z1MBXYI>
    </E1MBXYI>
    <E1MBXYI>
      <SHKZG>S</SHKZG>
      <INSMK>X</INSMK>
      <VFDAT>00000000</VFDAT>
      <Z1MBXYI>
        <EXIDV>HU-20002</EXIDV>
      </Z1MBXYI>
    </E1MBXYI>
    <E1MBXYI>
      <SHKZG>S</SHKZG>
      <INSMK>S</INSMK>
      <VFDAT>20261301</VFDAT>
      <Z1MBXYI>
        <EXIDV>HU-20003</EXIDV>
      </Z1MBXYI>
    </E1MBXYI>
    {(includeMissingHandlingUnitSegment ? @"
    <E1MBXYI>
      <SHKZG>S</SHKZG>
      <INSMK>X</INSMK>
      <VFDAT>20260615</VFDAT>
    </E1MBXYI>" : string.Empty)}
    </E1MBXYH>
  </IDOC>
</ZWMMBID02>";

    private static string BuildZsaldiRequestIdoc(string docNum, string exidv) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZSALDI01>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>{docNum}</DOCNUM>
      <IDOCTYP>ZZSALDI01</IDOCTYP>
      <MESTYP>ZSALDI</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <ZZSALDI01>
      <EXIDV>{exidv}</EXIDV>
    </ZZSALDI01>
  </IDOC>
</ZSALDI01>";

    private static string BuildMovuIdocWithControlRecord(string docNum, string betyp, string lznum) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>{docNum}</DOCNUM>
      <IDOCTYP>WMTOID01</IDOCTYP>
      <MESTYP>WMTORD</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <E1LTORH>
      <BETYP>{betyp}</BETYP>
      <LZNUM>{lznum}</LZNUM>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

    private static HttpResponseMessage CreateResponse(
        HttpStatusCode statusCode,
        string? body = null,
        string? reasonPhrase = null)
    {
        var response = new HttpResponseMessage(statusCode)
        {
            ReasonPhrase = reasonPhrase
        };

        if (body is not null)
        {
            response.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return response;
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public StubHttpClientFactory(
            HttpResponseMessage responseMessage,
            Action<HttpRequestMessage, string?>? onRequest = null)
        {
            _client = new HttpClient(new StubHttpMessageHandler(new[] { responseMessage }, onRequest), disposeHandler: true);
        }

        public StubHttpClientFactory(
            IReadOnlyList<HttpResponseMessage> responseMessages,
            Action<HttpRequestMessage, string?>? onRequest = null)
        {
            _client = new HttpClient(new StubHttpMessageHandler(responseMessages, onRequest), disposeHandler: true);
        }

        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly IReadOnlyList<ResponseTemplate> _responseTemplates;
        private readonly Action<HttpRequestMessage, string?>? _onRequest;
        private int _requestCount;

        public StubHttpMessageHandler(
            IReadOnlyList<HttpResponseMessage> responseMessages,
            Action<HttpRequestMessage, string?>? onRequest = null)
        {
            if (responseMessages.Count == 0)
            {
                throw new ArgumentException("At least one response template is required.", nameof(responseMessages));
            }

            _responseTemplates = responseMessages
                .Select(response => ResponseTemplate.From(response))
                .ToList();
            _onRequest = onRequest;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var requestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            _onRequest?.Invoke(request, requestBody);

            var templateIndex = Math.Min(_requestCount, _responseTemplates.Count - 1);
            _requestCount++;
            return _responseTemplates[templateIndex].ToHttpResponseMessage();
        }

        private sealed record ResponseTemplate(HttpStatusCode StatusCode, string? ReasonPhrase, string? Body)
        {
            public static ResponseTemplate From(HttpResponseMessage response)
            {
                var body = response.Content is null
                    ? null
                    : response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                return new ResponseTemplate(response.StatusCode, response.ReasonPhrase, body);
            }

            public HttpResponseMessage ToHttpResponseMessage()
            {
                var response = new HttpResponseMessage(StatusCode)
                {
                    ReasonPhrase = ReasonPhrase
                };

                if (Body is not null)
                {
                    response.Content = new StringContent(Body, Encoding.UTF8, "application/json");
                }

                return response;
            }
        }
    }
}
