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
        outcome.Traces.Select(trace => trace.Message).Should().Contain("Mapped cancellation payload written to blob storage");

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041614");
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuCancelOrderLine);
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
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMCAID01");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuCancelOrderLine);
        response.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("I-TO-0002242283");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be("TO-4500098765");
        response.Traces.Select(trace => trace.Message).Should().Contain("Mapped cancellation payload written to blob storage");
        response.Traces.Select(trace => trace.Message).Should().Contain("Mapped payload claim-check is available for troubleshooting");
    }
}
