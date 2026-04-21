using System.Net;
using Microsoft.Extensions.Configuration;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

public interface IMovuOutboundHandlingUnitsQueryService
{
    Task<MovuOutboundHandlingUnitsQueryResponse> GetHandlingUnitsAsync(CancellationToken cancellationToken);

    Task<MovuOutboundHandlingUnitsQueryResponse> GetHandlingUnitByIdAsync(
        string handlingUnitId,
        CancellationToken cancellationToken);
}

public sealed record MovuOutboundHandlingUnitsQueryResponse(
    HttpStatusCode StatusCode,
    string? ReasonPhrase,
    string ResponseBody);

public sealed class MovuOutboundHandlingUnitsQueryService : IMovuOutboundHandlingUnitsQueryService
{
    private const string ApimSubscriptionHeaderName = "Ocp-Apim-Subscription-Key";
    private const string ApiName = "movu-outbound";
    private const string HandlingUnitsPath = "/api/v3/handlingunits";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public MovuOutboundHandlingUnitsQueryService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    public Task<MovuOutboundHandlingUnitsQueryResponse> GetHandlingUnitsAsync(CancellationToken cancellationToken)
    {
        return SendGetAsync(BuildHandlingUnitsUrl(), cancellationToken);
    }

    public Task<MovuOutboundHandlingUnitsQueryResponse> GetHandlingUnitByIdAsync(
        string handlingUnitId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(handlingUnitId))
        {
            throw new InvalidOperationException("Movu handling unit id is required.");
        }

        return SendGetAsync(
            $"{BuildHandlingUnitsUrl()}/{Uri.EscapeDataString(handlingUnitId.Trim())}",
            cancellationToken);
    }

    private async Task<MovuOutboundHandlingUnitsQueryResponse> SendGetAsync(string url, CancellationToken cancellationToken)
    {
        var httpClient = _httpClientFactory.CreateClient(nameof(MovuOutboundHandlingUnitsQueryService));
        EnsureSubscriptionHeader(httpClient);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/json");

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
        {
            return new MovuOutboundHandlingUnitsQueryResponse(response.StatusCode, response.ReasonPhrase, responseBody);
        }

        throw new HttpRequestException(
            $"Movu outbound GET {url} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {responseBody}");
    }

    private string BuildHandlingUnitsUrl()
    {
        var gatewayUrl = _configuration["MovuApimGatewayUrl"]
            ?? throw new InvalidOperationException("MovuApimGatewayUrl configuration is missing");

        return $"{gatewayUrl.TrimEnd('/')}/{ApiName}{HandlingUnitsPath}";
    }

    private void EnsureSubscriptionHeader(HttpClient httpClient)
    {
        var subscriptionKey = _configuration["MovuApimSubscriptionKey"]
            ?? throw new InvalidOperationException("MovuApimSubscriptionKey configuration is missing");

        httpClient.DefaultRequestHeaders.Remove(ApimSubscriptionHeaderName);
        httpClient.DefaultRequestHeaders.Add(ApimSubscriptionHeaderName, subscriptionKey);
    }
}
