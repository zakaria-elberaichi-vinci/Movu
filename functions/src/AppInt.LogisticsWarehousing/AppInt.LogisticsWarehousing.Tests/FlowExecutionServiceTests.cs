using System.Net;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.FlowExecutors.Google;
using AppInt.LogisticsWarehousing.FlowExecutors.Puratos;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Outbound;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceTests
{
    [Fact]
    public async Task ExecuteAsync_Should_Ping_Google_And_Return_All_Traces()
    {
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "OK"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.PingGoogle
            },
            new RequestExecutionMetadata("corr-flow", "trace-flow"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<PingGoogleFlowResult>().Subject;
        result.Url.Should().Be("https://www.google.com/");
        result.StatusCode.Should().Be((int)HttpStatusCode.OK);
        result.Succeeded.Should().BeTrue();

        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Sending HTTP request to Google."));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Received HTTP response from Google."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Ping_Puratos_And_Return_Null_Result()
    {
        // Arrange: Setup stub HTTP client that returns a successful response
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "OK"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        // Act: Execute the PingPuratos flow
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.PingPuratos
            },
            new RequestExecutionMetadata("corr-puratos", "trace-puratos"),
            CancellationToken.None);

        // Assert: Verify the outcome
        // IMPORTANT: PingPuratos returns NO result (null) because it inherits from FlowExecutionHandlerBase (non-generic)
        outcome.Result.Should().BeNull("because PingPuratosFlowExecutionHandler inherits from FlowExecutionHandlerBase without a generic type parameter");

        // Verify traces are still collected
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Sending HTTP request to Puratos."));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Received HTTP response from Puratos."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Sap_Idoc_To_Movu_Order()
    {
        // Arrange: Create a sample SAP IDOC XML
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

        // Act: Execute the Movu ID order lines flow
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new { idocXml })
            },
            new RequestExecutionMetadata("corr-movu", "trace-movu"),
            CancellationToken.None);

        // Assert: Verify the outcome
        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MovuOrderId.Should().Be("O-12345"); // BETYP-LZNUM
        result.OrderLineCount.Should().Be(1);
        result.RequestPayload.Should().NotBeNullOrWhiteSpace();

        // Verify the mapped JSON contains expected values
        result.RequestPayload.Should().Contain("\"id\": \"O-12345\"");
        result.RequestPayload.Should().Contain("\"type\": \"Out\"");
        result.RequestPayload.Should().Contain("\"terminal\": \"REF-001\"");
        result.RequestPayload.Should().Contain("\"sourceapp\": \"SAP\"");
        // Note: Storage profile is null for Out orders with VLENR, so no stockId in this case

        // Verify traces
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Parsing SAP IDOC input"));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Mapping SAP IDOC to Movu order format"));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Serialized Movu order to JSON"));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("API call placeholder executed"));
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
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public StubHttpClientFactory(HttpResponseMessage responseMessage)
        {
            _client = new HttpClient(new StubHttpMessageHandler(responseMessage), disposeHandler: true);
        }

        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _responseMessage;

        public StubHttpMessageHandler(HttpResponseMessage responseMessage)
        {
            _responseMessage = responseMessage;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_responseMessage);
        }
    }
}
