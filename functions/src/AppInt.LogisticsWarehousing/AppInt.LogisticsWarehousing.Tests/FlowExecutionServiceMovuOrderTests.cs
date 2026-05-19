using System.Net;
using System.Text.Json;
using AppInt.Common.FlowPlatform.Contracts;
using AppInt.Common.FlowPlatform.Exceptions;
using AppInt.Common.FlowPlatform.Services;
using AppInt.Common.FlowPlatform.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuOrderTests : FlowExecutionServiceTestBase
{
    private const string OrderSuccessInputFixture = "Fixtures/Inputs/sap_wmtoid01_to_movu_order/sap-wmtoid01-order-success-input.xml";
    private const string ClaimsCheckMinimalInputFixture = "Fixtures/Inputs/flow_execution/movu_id_order_lines/claimscheck-minimal-input.xml";
    private const string ControlRecordTemplateFixture = "Fixtures/Inputs/flow_execution/movu_id_order_lines/control-record-template.xml";
    private const string QuantityTemplateFixture = "Fixtures/Inputs/flow_execution/movu_id_order_lines/quantity-template.xml";
    private const string NoDuePriorityFixture = "Fixtures/Inputs/flow_execution/movu_id_order_lines/no-due-priority-input.xml";
    private const string OrderFlowSuccessOutputFixture = "Fixtures/Outputs/sap_wmtoid01_to_movu_order/movu-order-flow-success.json";

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Raw_XDocument_Input()
    {
        var idocXml = FixtureResourceLoader.LoadText(OrderSuccessInputFixture);
        var httpClientFactory = CreateHttpClientFactory(responses: [CreateResponse(HttpStatusCode.OK, "Created")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuSapOrderToMovuOrder,
                Input = JsonSerializer.SerializeToElement(new { idocXml })
            },
            CreateMetadata("movu"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowRequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "input");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Read_XDocument_Input_From_ClaimsCheck_Reference()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(
            blobStorageGateway,
            "idoc.xml",
            FixtureResourceLoader.LoadText(ClaimsCheckMinimalInputFixture));

        var httpClientFactory = CreateHttpClientFactory(responses: [CreateResponse(HttpStatusCode.OK, "Created")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            CreateMetadata("movu-blob"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MovuOrderId.Should().Be("O-12345");
        result.OrderLineCount.Should().Be(1);
        outcome.Traces.Select(trace => trace.Message).Should().Contain("Serialized Movu order to JSON");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Extract_TrackedProperties_From_Movu_Idoc()
    {
        var idocXml = FixtureTemplateRenderer.Render(
            ControlRecordTemplateFixture,
            ("DOCNUM", "0000000224041613"),
            ("BETYP", "I"),
            ("LZNUM", "PO-0009580431"))
            .Replace("</LZNUM>", """
</LZNUM>
      <TANUM>0002560902</TANUM>
      <E1LTORI>
        <MATNR>000000000004000671</MATNR>
        <CHARG>0020134712</CHARG>
        <NLENR>00154106876200002006</NLENR>
      </E1LTORI>
""", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc.xml", idocXml);

        var httpClientFactory = CreateHttpClientFactory(
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            CreateMetadata("movu-tracked"),
            CancellationToken.None);

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041613");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuSapOrderToMovuOrder);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("I-PO-0009580431");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("orderReference");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("PO-0009580431");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("orderType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("In");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("materialNumber");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("000000000004000671");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("transferOrderNumber");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("0002560902");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6Type").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("00154106876200002006");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId7Type").WhoseValue.Should().Be("batch");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId7").WhoseValue.Should().Be("0020134712");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId8Type").WhoseValue.Should().Be("receiverPartner");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId8").WhoseValue.Should().Be("bemovu1120");

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, CreateMetadata("movu-tracked"));
        response.TrackedProperties.Should().BeEquivalentTo(outcome.TrackedProperties);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Post_OrderLines_When_Movu_Order_Already_Exists()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"));
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body, string? SubscriptionKey)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    requestBody,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/order-exists.json", "OK"),
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/orderlines-created.json", "OK")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            CreateMetadata("movu-post-orderlines"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>().Subject;
        result.Success.Should().BeTrue();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, CreateMetadata("movu-post-orderlines-response"));
        response.ArtifactUrls.Should().ContainKey("mappedMovuOrderPayload");
        response.ArtifactUrls.Should().ContainKey("movuApiDispatchedRequestPayload");
        response.ArtifactUrls.Should().ContainKey("movuApiResponse");
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            $"{MovuOrdersBaseUrl}/I-TO-12345/orderlines");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");

        using var orderLinesPayload = JsonDocument.Parse(requests[1].Body!);
        orderLinesPayload.RootElement.ValueKind.Should().Be(JsonValueKind.Object);
        orderLinesPayload.RootElement.TryGetProperty("terminal", out _).Should().BeFalse();
        orderLinesPayload.RootElement.TryGetProperty("type", out _).Should().BeFalse();
        orderLinesPayload.RootElement.TryGetProperty("orderLineCount", out _).Should().BeFalse();
        orderLinesPayload.RootElement.GetProperty("barcodes").ValueKind.Should().Be(JsonValueKind.Array);
        orderLinesPayload.RootElement.GetProperty("barcodes")[0].GetString().Should().Be("HU-IN-001");
        var customProperties = orderLinesPayload.RootElement.GetProperty("storageProfile").GetProperty("customProperties");
        customProperties.GetProperty("Slaving").GetBoolean().Should().BeTrue();
        customProperties.GetProperty("MaxLevel").GetString().Should().Be("3");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_First_NonEmpty_MovCrtyp_As_CarrierType()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"))
            .Replace("<MOV_STCAT>CAT1</MOV_STCAT>\r\n          <MOV_CRTYP>EURO</MOV_CRTYP>", "<MOV_STCAT>Allergens</MOV_STCAT>\r\n          <MOV_CPROP>Allergen:coconut</MOV_CPROP>", StringComparison.Ordinal)
            .Replace("<MOV_CPROP>Slaving:true</MOV_CPROP>", "<MOV_STCAT>Liquids</MOV_STCAT>\r\n          <MOV_CPROP>Slaving:true;MaxLevel:3</MOV_CPROP>\r\n          <MOV_CRTYP>C4</MOV_CRTYP>", StringComparison.Ordinal)
            .Replace("<MOV_CPROP>MaxLevel:3</MOV_CPROP>", "<MOV_STCAT>Ambient</MOV_STCAT>\r\n          <MOV_CPROP>Priority:High</MOV_CPROP>", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-crtyp-second-stcat.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (_, requestBody) => capturedRequestBody = requestBody,
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-crtyp-second-stcat.xml"),
            CreateMetadata("movu-crtyp-second-stcat"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var storageProfile = payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("storageProfile");

        storageProfile.GetProperty("carrierType").GetString().Should().Be("C4");
        storageProfile.GetProperty("categories").EnumerateArray().Select(category => category.GetString()).Should().Equal("Allergens", "Liquids", "Ambient");
        var customProperties = storageProfile.GetProperty("customProperties");
        customProperties.GetProperty("Allergen").GetString().Should().Be("coconut");
        customProperties.GetProperty("Slaving").GetBoolean().Should().BeTrue();
        customProperties.GetProperty("MaxLevel").GetString().Should().Be("3");
        customProperties.GetProperty("Priority").GetString().Should().Be("High");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Use_Ablad_As_Barcode_When_SourceStorageType_Is_Mop_For_Inbound_Order()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"))
            .Replace("<NLENR>HU-IN-001</NLENR>", """
        <NLENR>HU-IN-001</NLENR>
        <VLPLA>MOVU-PAL</VLPLA>
        <ABLAD>MOP-ABLOAD-BIN</ABLAD>
        <VLTYP>MOP</VLTYP>
        """, StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-mop-ablad.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, requestBody));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/order-exists.json", "OK"),
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/orderlines-created.json", "OK")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-mop-ablad.xml"),
            CreateMetadata("movu-mop-ablad"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        var orderLinesRequestBody = requests.Single(request => request.Method == "POST").Body;
        orderLinesRequestBody.Should().NotBeNullOrWhiteSpace();

        using var orderLinesPayload = JsonDocument.Parse(orderLinesRequestBody!);
        orderLinesPayload.RootElement.GetProperty("barcodes")[0].GetString().Should().Be("MOP-ABLOAD-BIN");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Include_Slot_In_OrderLines_Post_When_Movu_Order_Already_Exists()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"))
            .Replace("<BETYP>I</BETYP>", "<BETYP>O</BETYP>", StringComparison.Ordinal)
            .Replace("<LGTOR>GATE-01</LGTOR>", "<LGTOR>GATE-01</LGTOR>\n      <QUEUE>MOVU_REL10</QUEUE>", StringComparison.Ordinal)
            .Replace("<NLENR>HU-IN-001</NLENR>", "<VLENR>HU-OUT-001</VLENR>\n        <NLENR>HU-IN-001</NLENR>", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-slot-existing-order.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, requestBody));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/order-exists.json", "OK"),
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/orderlines-created.json", "OK")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-slot-existing-order.xml"),
            CreateMetadata("movu-post-orderlines-slot"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/O-TO-12345",
            $"{MovuOrdersBaseUrl}/O-TO-12345/orderlines");

        var orderLinesRequestBody = requests.Single(request => request.Method == "POST").Body;
        orderLinesRequestBody.Should().NotBeNullOrWhiteSpace();

        using var orderLinesPayload = JsonDocument.Parse(orderLinesRequestBody!);
        orderLinesPayload.RootElement.GetProperty("slot").GetInt32().Should().Be(10);
        orderLinesPayload.RootElement.TryGetProperty("terminal", out _).Should().BeFalse();
        orderLinesPayload.RootElement.TryGetProperty("type", out _).Should().BeFalse();
        orderLinesPayload.RootElement.TryGetProperty("orderLineCount", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Post_When_Movu_Order_Does_Not_Exist()
    {
        var idocXml = FixtureResourceLoader.LoadText(OrderSuccessInputFixture);
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, _) => requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty)),
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            CreateMetadata("movu-post"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>().Subject;
        result.Success.Should().BeTrue();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, CreateMetadata("movu-post-response"));
        response.ArtifactUrls.Should().ContainKey("movuApiResponse");
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            MovuOrdersBaseUrl);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Slot_From_Header_Queue_Positions_9_10_For_Outbound_Order()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"))
            .Replace("<BETYP>I</BETYP>", "<BETYP>O</BETYP>", StringComparison.Ordinal)
            .Replace("<LGTOR>GATE-01</LGTOR>", "<LGTOR>GATE-01</LGTOR>\n      <QUEUE>MOVU_REL09</QUEUE>", StringComparison.Ordinal)
            .Replace("<NLENR>HU-IN-001</NLENR>", "<VLENR>HU-OUT-001</VLENR>\n        <NLENR>HU-IN-001</NLENR>", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-slot-out.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, requestBody));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-slot-out.xml"),
            CreateMetadata("movu-slot-out"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/O-TO-12345",
            MovuOrdersBaseUrl);

        var postRequestBody = requests.Single(request => request.Method == "POST").Body;
        postRequestBody.Should().NotBeNullOrWhiteSpace();

        using var requestPayload = JsonDocument.Parse(postRequestBody!);
        requestPayload.RootElement.GetProperty("orderLines")[0].GetProperty("slot").GetInt32().Should().Be(9);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Slot_As_Two_Digit_Integer_For_Outbound_Order()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"))
            .Replace("<BETYP>I</BETYP>", "<BETYP>O</BETYP>", StringComparison.Ordinal)
            .Replace("<LGTOR>GATE-01</LGTOR>", "<LGTOR>GATE-01</LGTOR>\n      <QUEUE>MOVU_REL10</QUEUE>", StringComparison.Ordinal)
            .Replace("<NLENR>HU-IN-001</NLENR>", "<VLENR>HU-OUT-001</VLENR>\n        <NLENR>HU-IN-001</NLENR>", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-slot-out-second-zero.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, requestBody));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-slot-out-second-zero.xml"),
            CreateMetadata("movu-slot-out-ten"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/O-TO-12345",
            MovuOrdersBaseUrl);

        var postRequestBody = requests.Single(request => request.Method == "POST").Body;
        postRequestBody.Should().NotBeNullOrWhiteSpace();

        using var requestPayload = JsonDocument.Parse(postRequestBody!);
        requestPayload.RootElement.GetProperty("orderLines")[0].GetProperty("slot").GetInt32().Should().Be(10);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Not_Map_Slot_When_Queue_Positions_9_10_Are_00_For_Outbound_Order()
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"))
            .Replace("<BETYP>I</BETYP>", "<BETYP>O</BETYP>", StringComparison.Ordinal)
            .Replace("<LGTOR>GATE-01</LGTOR>", "<LGTOR>GATE-01</LGTOR>\n      <QUEUE>MOVU_REL00</QUEUE>", StringComparison.Ordinal)
            .Replace("<NLENR>HU-IN-001</NLENR>", "<VLENR>HU-OUT-001</VLENR>\n        <NLENR>HU-IN-001</NLENR>", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-slot-out-zero-zero.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, requestBody));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-slot-out-zero-zero.xml"),
            CreateMetadata("movu-slot-out-zero-zero"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/O-TO-12345",
            MovuOrdersBaseUrl);

        var postRequestBody = requests.Single(request => request.Method == "POST").Body;
        postRequestBody.Should().NotBeNullOrWhiteSpace();

        using var requestPayload = JsonDocument.Parse(postRequestBody!);
        requestPayload.RootElement.GetProperty("orderLines")[0].TryGetProperty("slot", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Real_Outbound_Payload_With_Queue_Rel10_To_Slot_10_On_OrderLines_Post()
    {
        const string idocXml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <ZWMTOID01_EWMS>
              <IDOC BEGIN="1">
                <EDI_DC40 SEGMENT="1">
                  <TABNAM>EDI_DC40</TABNAM>
                  <MANDT>100</MANDT>
                  <DOCNUM>0000000272261827</DOCNUM>
                  <DOCREL>750</DOCREL>
                  <STATUS>30</STATUS>
                  <DIRECT>1</DIRECT>
                  <OUTMOD>2</OUTMOD>
                  <IDOCTYP>WMTOID01</IDOCTYP>
                  <CIMTYP>ZWMTOID01_EWMS</CIMTYP>
                  <MESTYP>WMTORD</MESTYP>
                  <SNDPOR>SAPQPA</SNDPOR>
                  <SNDPRT>LS</SNDPRT>
                  <SNDPRN>QPACLNT100</SNDPRN>
                  <RCVPOR>AZ_VARIOUS</RCVPOR>
                  <RCVPRT>LS</RCVPRT>
                  <RCVPRN>BEMOVU1120</RCVPRN>
                  <CREDAT>20260429</CREDAT>
                  <CRETIM>105609</CRETIM>
                  <SERIAL>20260429105609</SERIAL>
                </EDI_DC40>
                <E1LTORH SEGMENT="1">
                  <LGNUM>112</LGNUM>
                  <TANUM>0002560662</TANUM>
                  <BWLVS>641</BWLVS>
                  <TRART>A</TRART>
                  <REFNR>T-CARR-O</REFNR>
                  <BETYP>O</BETYP>
                  <BENUM>8201232464</BENUM>
                  <LZNUM>SH-4103106405</LZNUM>
                  <LGTOR>O-1</LGTOR>
                  <QUEUE>MOVU_REL10</QUEUE>
                  <TAPRI>20</TAPRI>
                  <E1LTORI SEGMENT="1">
                    <TAPOS>0001</TAPOS>
                    <MATNR>000000000004020923</MATNR>
                    <CHARG>0020134704</CHARG>
                    <NLENR>00154106872276202517</NLENR>
                    <VFDAT>20261022</VFDAT>
                    <NLPLA>POORT 3</NLPLA>
                    <Z1LTORI SEGMENT="1">
                      <VSOLA>120.000</VSOLA>
                      <ALTME>BUC</ALTME>
                      <BRGEW>620.400</BRGEW>
                      <PAL_COUNT>0</PAL_COUNT>
                    </Z1LTORI>
                    <Z1MOVU_STCAT SEGMENT="1">
                      <MOV_CRTYP>EU</MOV_CRTYP>
                    </Z1MOVU_STCAT>
                    <Z1MOVU_STCAT SEGMENT="1">
                      <MOV_STCAT>Non-allergen</MOV_STCAT>
                    </Z1MOVU_STCAT>
                    <Z1MOVU_STCAT SEGMENT="1">
                      <MOV_STCAT>Potten</MOV_STCAT>
                      <MOV_CPROP>MaxLevel:10</MOV_CPROP>
                    </Z1MOVU_STCAT>
                  </E1LTORI>
                </E1LTORH>
              </IDOC>
            </ZWMTOID01_EWMS>
            """;

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-real-slot.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, requestBody) =>
            {
                requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, requestBody));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/order-exists.json", "OK"),
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/orderlines-created.json", "OK")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-real-slot.xml"),
            CreateMetadata("movu-real-slot"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/O-SH-4103106405",
            $"{MovuOrdersBaseUrl}/O-SH-4103106405/orderlines");

        var orderLinesRequestBody = requests.Single(request => request.Method == "POST").Body;
        orderLinesRequestBody.Should().NotBeNullOrWhiteSpace();

        using var orderLinesPayload = JsonDocument.Parse(orderLinesRequestBody!);
        orderLinesPayload.RootElement.GetProperty("slot").GetInt32().Should().Be(10);
    }

    [Fact]
  public async Task ExecuteAsync_Should_Fail_When_Create_Order_Returns_Conflict()
{
    var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", "100"));
    var blobStorageGateway = new InMemoryBlobStorageGateway();
    SeedInputBlob(blobStorageGateway, "idoc.xml", idocXml);

    var requests = new List<(string Method, string Url)>();
    var httpClientFactory = CreateHttpClientFactory(
        onRequest: (request, _) => requests.Add((request.Method.Method, request.RequestUri?.ToString() ?? string.Empty)),
        responses:
        [
            CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
            CreateJsonResponse(HttpStatusCode.Conflict, "Fixtures/Outputs/http/movu/already-exists.json", "Conflict")
        ]);

    await using var serviceProvider = TestServiceProviderFactory.Create(
        blobStorageGateway,
        httpClientFactory: httpClientFactory);

    var executionService = ResolveExecutionService(serviceProvider);
    var action = async () => await executionService.ExecuteAsync(
        CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
        CreateMetadata("movu-create-conflict"),
        CancellationToken.None);

    var exception = await action.Should().ThrowAsync<FlowExecutionException>();
    exception.Which.Message.Should().Contain("409");

    requests.Select(r => r.Method).Should().Equal("GET", "POST");
    requests.Select(r => r.Url).Should().Equal(
        $"{MovuOrdersBaseUrl}/I-TO-12345",
        MovuOrdersBaseUrl);
}

    [Theory]
    [InlineData("100", true, 100)]
    [InlineData("0.100", false, 0)]
    public async Task ExecuteAsync_Should_Apply_Quantity_Serialization_Rules_For_Movu_Order_Lines(
        string quantity,
        bool expectQuantity,
        int expectedQuantity)
    {
        var idocXml = FixtureTemplateRenderer.Render(QuantityTemplateFixture, ("QUANTITY", quantity));
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (_, requestBody) => capturedRequestBody = requestBody,
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateResponse(HttpStatusCode.Created, "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            CreateMetadata($"movu-quantity-{quantity}"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var storageProfile = payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("storageProfile");
        payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("barcodes")[0]
            .GetString()
            .Should().Be("HU-IN-001");

        if (expectQuantity)
        {
            storageProfile.GetProperty("quantity").GetInt32().Should().Be(expectedQuantity);
        }
        else
        {
            storageProfile.TryGetProperty("quantity", out _).Should().BeFalse();
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_Omit_Priority_When_Due_Is_Missing()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc.xml", FixtureResourceLoader.LoadText(NoDuePriorityFixture));

        string? capturedRequestBody = null;
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (_, requestBody) => capturedRequestBody = requestBody,
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateResponse(HttpStatusCode.Created, "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            CreateMetadata("movu-priority"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var root = payloadDocument.RootElement;
        root.TryGetProperty("due", out _).Should().BeFalse();
        root.TryGetProperty("priority", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(FlowExecutionKeys.MovuSapOrderToMovuOrder)]
    [InlineData(FlowExecutionKeys.MovuCancelOrderLine)]
    [InlineData(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile)]
    [InlineData(FlowExecutionKeys.MovuHandlingUnitsZsaldi)]
    public async Task ExecuteAsync_Should_Reject_Invalid_ClaimsCheck_Input_For_XDocument_Flows(string flowKey)
    {
        await using var serviceProvider = TestServiceProviderFactory.Create(new InMemoryBlobStorageGateway());
        var executionService = ResolveExecutionService(serviceProvider);

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = flowKey,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = TestAccountName,
                    container = TestContainerName
                })
            },
            CreateMetadata("flow-invalid"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowRequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "input.fileName");
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Create_Standardized_Success_For_Order_Outbound_Flow()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc-success.xml", FixtureResourceLoader.LoadText(OrderSuccessInputFixture));

        var httpClientFactory = CreateHttpClientFactory(
            responses:
            [
                CreateJsonResponse(HttpStatusCode.NotFound, "Fixtures/Outputs/http/movu/not-found.json", "Not Found"),
                CreateJsonResponse(HttpStatusCode.Created, "Fixtures/Outputs/http/movu/created.json", "Created")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-order-success");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc-success.xml"),
            metadata,
            CancellationToken.None);

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, metadata);

        using var expectedResultDocument = JsonDocument.Parse(FixtureResourceLoader.LoadText(OrderFlowSuccessOutputFixture));
        var expectedResult = expectedResultDocument.RootElement;

        response.Status.Should().Be(expectedResult.GetProperty("status").GetString());
        response.Flow.Key.Should().Be(expectedResult.GetProperty("flowKey").GetString());

        var result = response.Result.Should().BeOfType<SapOutWmtoid01ToMovuOrderFlowResult>().Subject;
        result.Success.Should().Be(expectedResult.GetProperty("success").GetBoolean());
        result.MovuOrderId.Should().Be(expectedResult.GetProperty("movuOrderId").GetString());
        result.OrderLineCount.Should().Be(expectedResult.GetProperty("orderLineCount").GetInt32());
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Error_After_Handler_Failure()
    {
        var idocXml = FixtureTemplateRenderer.Render(
            ControlRecordTemplateFixture,
            ("DOCNUM", "0000000224041613"),
            ("BETYP", "I"),
            ("LZNUM", "PO-0009580431"))
            .Replace("</LZNUM>", """
</LZNUM>
      <TANUM>0002560902</TANUM>
      <E1LTORI>
        <MATNR>000000000004000671</MATNR>
        <CHARG>0020134712</CHARG>
        <NLENR>00154106876200002006</NLENR>
      </E1LTORI>
""", StringComparison.Ordinal);

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "idoc.xml", idocXml);

        var httpClientFactory = CreateHttpClientFactory(
            responses:
            [CreateJsonResponse(HttpStatusCode.InternalServerError, "Fixtures/Outputs/http/movu/upstream-failed.json", "Internal Server Error")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-fail");

        var action = async () => await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuSapOrderToMovuOrder, "idoc.xml"),
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(exception.Which, metadata, includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041613");
        response.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuSapOrderToMovuOrder);
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("orderId");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("I-PO-0009580431");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("orderReference");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("PO-0009580431");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("orderType");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("In");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("materialNumber");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("000000000004000671");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("transferOrderNumber");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("0002560902");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId6Type").WhoseValue.Should().Be("handlingUnitId");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("00154106876200002006");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId7Type").WhoseValue.Should().Be("batch");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId7").WhoseValue.Should().Be("0020134712");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId8Type").WhoseValue.Should().Be("receiverPartner");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId8").WhoseValue.Should().Be("bemovu1120");
        response.Traces.Select(trace => trace.Message).Should().Contain("Serialized Movu order to JSON");

        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        jsonDocument.RootElement.GetProperty("trackedProperties").ValueKind.Should().Be(JsonValueKind.Object);
    }
}
