using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Abstractions;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Puratos;

/// <summary>
/// Flow execution handler that pings https://www.puratos.com/ without returning a result.
/// Demonstrates the use of FlowExecutionHandlerBase without a generic return type.
/// </summary>
public sealed class PingPuratosFlowExecutionHandler : FlowExecutionHandlerBase
{
    // Required flow metadata for registration and discovery.
    public override string FlowKey => FlowExecutionKeys.PingPuratos;
    public override string DisplayName => "Ping Puratos";
    public override string Version => "1.0.0";

    private const string PuratosUrl = "https://www.puratos.com/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PingPuratosFlowExecutionHandler> _logger;

    public PingPuratosFlowExecutionHandler(
        IHttpClientFactory httpClientFactory,
        ILogger<PingPuratosFlowExecutionHandler> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public override async Task HandleAsync(
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        var client = _httpClientFactory.CreateClient(nameof(PingPuratosFlowExecutionHandler));

        _logger.LogInformation("Pinging Puratos from flow {FlowKey}", FlowKey);
        context.AddTrace(
            "Sending HTTP request to Puratos.",
            data: new Dictionary<string, string>
            {
                ["url"] = PuratosUrl
            });

        using var request = new HttpRequestMessage(HttpMethod.Get, PuratosUrl);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        context.AddTrace(
            "Received HTTP response from Puratos.",
            data: new Dictionary<string, string>
            {
                ["statusCode"] = ((int)response.StatusCode).ToString(),
                ["reasonPhrase"] = response.ReasonPhrase ?? string.Empty
            });

        _logger.LogInformation(
            "Successfully pinged Puratos. Status: {StatusCode}, Duration: {DurationMs}ms",
            (int)response.StatusCode,
            (DateTimeOffset.UtcNow - requestedAt).TotalMilliseconds);

        // No return statement needed - this handler doesn't return a result
    }
}
