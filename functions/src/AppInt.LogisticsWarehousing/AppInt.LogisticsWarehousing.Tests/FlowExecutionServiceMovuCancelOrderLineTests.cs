using System.Net;
using System.Text.Json;
using AppInt.Common.FlowPlatform.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.Common.FlowPlatform.Services;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuCancelOrderLineTests : FlowExecutionServiceTestBase
{
    private const string CancelTemplateFixture = "Fixtures/Inputs/flow_execution/movu_cancel_order_line/cancel-idoc-template.xml";

    [Fact]
    public async Task ExecuteAsync_Should_Cancel_Movu_Order_Line_For_Wmcaid01()
    {
        var idocXml = FixtureResourceLoader.LoadText(
            "Fixtures/Inputs/sap_wmcaid01_to_movu_cancel_order_line/sap-wmcaid01-cancel-success-input.xml");

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "cancel-idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? SubscriptionKey)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            },
            responses:
            [CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/cancel-success.json", "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);
        var executionService = ResolveExecutionService(serviceProvider);

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuCancelOrderLine, "cancel-idoc.xml"),
            CreateMetadata("movu-cancel"),
            CancellationToken.None);

        using var expectedResultDocument = JsonDocument.Parse(
            FixtureResourceLoader.LoadText(
                "Fixtures/Outputs/sap_wmcaid01_to_movu_cancel_order_line/movu-cancel-order-line-flow-success.json"));
        var expectedResult = expectedResultDocument.RootElement;

        var result = outcome.Result.Should().BeOfType<MovuCancelOrderLineFlowResult>().Subject;
        result.Success.Should().Be(expectedResult.GetProperty("success").GetBoolean());
        result.OrderId.Should().Be(expectedResult.GetProperty("orderId").GetString());
        result.OrderLineId.Should().Be(expectedResult.GetProperty("orderLineId").GetString());
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, CreateMetadata("movu-cancel-success-response"));
        response.ArtifactUrls.Should().ContainKey("mappedCancelOrderLineXml");
        response.ArtifactUrls.Should().ContainKey("movuCancelOrderLineResponse");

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
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuCancelOrderLine);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("I-TO-0002242283");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("transferOrderNumber");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("4500098765");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("orderLineId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("TO-4500098765");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("cancellationMode");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("CancelOrderLine");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("warehouseNumber");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_Cancel_Idoc_Is_Missing_OrderId()
    {
        var idocXml = FixtureTemplateRenderer.Render(
            CancelTemplateFixture,
            ("DOCNUM", "0000000224041615"),
            ("ORDER_ID_CNAME", "TO-2242283"),
            ("ORDER_ID_SOLEX", string.Empty),
            ("TRANSFER_ORDER_NUMBER", "4500098765"));

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "cancel-idoc-missing-order.xml", idocXml);

        var httpClientFactory = CreateHttpClientFactory(responses: [CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/cancel-success.json", "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-cancel-missing-order");
        var action = async () => await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuCancelOrderLine, "cancel-idoc-missing-order.xml"),
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        exception.Which.Message.Should().Contain("Could not map cancellation order id");
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(exception.Which, metadata, includeExceptionDetails: false);
        response.Traces.Select(trace => trace.Message).Should().Contain("Received SAP IDOC input");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_Cancel_Idoc_Has_Invalid_Order_Identifiers()
    {
        var idocXml = FixtureTemplateRenderer.Render(
            CancelTemplateFixture,
            ("DOCNUM", "0000000273198708"),
            ("ORDER_ID_CNAME", string.Empty),
            ("ORDER_ID_SOLEX", "I-"),
            ("TRANSFER_ORDER_NUMBER", "0000000000"));

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "cancel-idoc-invalid-identifiers.xml", idocXml);

        var requests = new List<string>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, _) => requests.Add(request.RequestUri?.ToString() ?? string.Empty),
            responses: [CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/cancel-success.json", "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);
        var executionService = ResolveExecutionService(serviceProvider);

        var action = async () => await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuCancelOrderLine, "cancel-idoc-invalid-identifiers.xml"),
            CreateMetadata("movu-cancel-invalid-identifiers"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        exception.Which.Message.Should().Contain("Could not map cancellation order id from E1LTCAH/SOLEX.");
        requests.Should().BeEmpty("invalid cancellation identifiers must fail before calling Movu API");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Close_Movu_Order_When_Tanum_Is_Close()
    {
        const string idocXml = """
<?xml version="1.0" encoding="UTF-8"?>
<WMCAID01>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>0000000273198710</DOCNUM>
      <IDOCTYP>WMCAID01</IDOCTYP>
      <MESTYP>WMCATO</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <E1LTCAH>
      <BETYP>I</BETYP>
      <LZNUM>TO-0002242283</LZNUM>
      <TANUM>CLOSE</TANUM>
      <CANRQ>X</CANRQ>
      <SOLEX>I-TO-0002242283</SOLEX>
    </E1LTCAH>
  </IDOC>
</WMCAID01>
""";

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "cancel-idoc-close-order.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            },
            responses: [CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/cancel-success.json", "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);
        var executionService = ResolveExecutionService(serviceProvider);

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuCancelOrderLine, "cancel-idoc-close-order.xml"),
            CreateMetadata("movu-cancel-close-order"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuCancelOrderLineFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.OrderId.Should().Be("I-TO-0002242283");
        result.OrderLineId.Should().BeEmpty();

        requests.Select(r => r.Method).Should().Equal("POST");
        requests.Select(r => r.Url).Should().Equal($"{MovuOrdersBaseUrl}/I-TO-0002242283/close");

        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("orderId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("I-TO-0002242283");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("transferOrderNumber");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("CLOSE");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("orderLineId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().BeEmpty();
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("cancellationMode");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("CloseOrder");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Close_Movu_Order_When_Tanum_Is_Close_And_Only_Solex_Is_Provided()
    {
        const string idocXml = """
<?xml version="1.0" encoding="UTF-8"?>
<WMCAID01>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>0000000273198725</DOCNUM>
      <IDOCTYP>WMCAID01</IDOCTYP>
      <MESTYP>WMCATO</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <E1LTCAH>
      <TANUM>CLOSE</TANUM>
      <CANRQ>X</CANRQ>
      <SOLEX>I-PO-0009562139</SOLEX>
      <E1LTCAI>
        <TAPOS>0000</TAPOS>
      </E1LTCAI>
    </E1LTCAH>
  </IDOC>
</WMCAID01>
""";

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "cancel-idoc-close-order-solex.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            },
            responses: [CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/cancel-success.json", "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);
        var executionService = ResolveExecutionService(serviceProvider);

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuCancelOrderLine, "cancel-idoc-close-order-solex.xml"),
            CreateMetadata("movu-cancel-close-order-solex"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuCancelOrderLineFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.OrderId.Should().Be("I-PO-0009562139");
        result.OrderLineId.Should().BeEmpty();

        requests.Select(r => r.Method).Should().Equal("POST");
        requests.Select(r => r.Url).Should().Equal($"{MovuOrdersBaseUrl}/I-PO-0009562139/close");
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Cancel_Failure()
    {
        var idocXml = FixtureTemplateRenderer.Render(
            CancelTemplateFixture,
            ("DOCNUM", "0000000224041616"),
            ("ORDER_ID_CNAME", "TO-2242283"),
            ("ORDER_ID_SOLEX", "I-TO-0002242283"),
            ("TRANSFER_ORDER_NUMBER", "4500098765"));

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "cancel-idoc-fail.xml", idocXml);

        var httpClientFactory = CreateHttpClientFactory(
            responses:
            [CreateJsonResponse(HttpStatusCode.InternalServerError, "Fixtures/Outputs/http/movu/cancel-failed.json", "Internal Server Error")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-cancel-fail");
        var action = async () => await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuCancelOrderLine, "cancel-idoc-fail.xml"),
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(exception.Which, metadata, includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041616");
        response.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuCancelOrderLine);
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("orderId");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("I-TO-0002242283");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("transferOrderNumber");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("4500098765");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("orderLineId");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("TO-4500098765");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("cancellationMode");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("CancelOrderLine");
    }
}
