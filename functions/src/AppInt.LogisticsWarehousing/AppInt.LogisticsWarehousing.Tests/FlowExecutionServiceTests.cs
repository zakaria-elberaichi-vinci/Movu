using System.Net;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.FlowExecutors.Google;
using AppInt.LogisticsWarehousing.FlowExecutors.Puratos;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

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
