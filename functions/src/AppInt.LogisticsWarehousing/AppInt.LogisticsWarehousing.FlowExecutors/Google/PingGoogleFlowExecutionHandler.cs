using AppInt.LogisticsWarehousing.FlowExecutors.Abstractions;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Google;

public sealed class PingGoogleFlowExecutionHandler : FlowExecutionHandlerBase<PingGoogleFlowResult>
{
    // Required flow metadata for registration and discovery.
    public override string FlowKey => FlowExecutionKeys.PingGoogle;
    public override string DisplayName => "Ping Google";
    public override string Version => "1.0.0";

    private const string GoogleUrl = "https://www.google.com/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PingGoogleFlowExecutionHandler> _logger;

    public PingGoogleFlowExecutionHandler(
        IHttpClientFactory httpClientFactory,
        ILogger<PingGoogleFlowExecutionHandler> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public override async Task<PingGoogleFlowResult> HandleAsync(
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        var client = _httpClientFactory.CreateClient(nameof(PingGoogleFlowExecutionHandler));

        _logger.LogInformation("Pinging Google from flow {FlowKey}", FlowKey);
        context.AddTrace(
            "Sending HTTP request to Google.",
            data: new Dictionary<string, string>
            {
                ["url"] = GoogleUrl
            });

        using var request = new HttpRequestMessage(HttpMethod.Get, GoogleUrl);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        context.AddTrace(
            "Received HTTP response from Google.",
            data: new Dictionary<string, string>
            {
                ["statusCode"] = ((int)response.StatusCode).ToString(),
                ["reasonPhrase"] = response.ReasonPhrase ?? string.Empty
            });

        return new PingGoogleFlowResult(
            GoogleUrl,
            (int)response.StatusCode,
            response.IsSuccessStatusCode,
            response.ReasonPhrase,
            requestedAt);
    }
}

public sealed record PingGoogleFlowResult(
    string Url,
    int StatusCode,
    bool Succeeded,
    string? ReasonPhrase,
    DateTimeOffset RequestedAtUtc);
