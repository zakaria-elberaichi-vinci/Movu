using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

public interface IMovuOutboundApiClient
{
    Task<MovuApiResponse> GetHandlingUnitsAsync(CancellationToken cancellationToken = default);
    Task<MovuApiResponse> GetHandlingUnitByIdAsync(string handlingUnitId, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> PatchHandlingUnitStorageProfileAsync(string handlingUnitId, string requestBody, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> CancelOrderLineAsync(string orderId, string orderLineId, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> UpsertOrderAsync(string orderId, string requestBody, CancellationToken cancellationToken = default);
}

public sealed record MovuApiResponse(HttpStatusCode StatusCode, string? ReasonPhrase, string ResponseBody, string? Action = null);

public sealed class MovuOutboundApiClient : IMovuOutboundApiClient
{
    private const string ApimSubscriptionHeaderName = "Ocp-Apim-Subscription-Key";
    private const string ApiName = "movu-outbound";
    private const string HandlingUnitsPath = "/api/v3/handlingunits";
    private const string OrdersPath = "/api/v3/orders";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MovuOutboundApiClient> _logger;

    public MovuOutboundApiClient(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<MovuOutboundApiClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<MovuApiResponse> GetHandlingUnitsAsync(CancellationToken cancellationToken = default)
    {
        var url = BuildHandlingUnitsUrl();
        var response = await SendAsync(HttpMethod.Get, url, body: null, cancellationToken);
        return EnsureSuccess(HttpMethod.Get, url, response);
    }

    public async Task<MovuApiResponse> GetHandlingUnitByIdAsync(string handlingUnitId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(handlingUnitId))
            throw new InvalidOperationException("Movu handling unit id is required.");

        var url = $"{BuildHandlingUnitsUrl()}/{Uri.EscapeDataString(handlingUnitId.Trim())}";
        var response = await SendAsync(HttpMethod.Get, url, body: null, cancellationToken);
        return EnsureSuccess(HttpMethod.Get, url, response);
    }

    public async Task<MovuApiResponse> PatchHandlingUnitStorageProfileAsync(string handlingUnitId, string requestBody, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(handlingUnitId))
            throw new InvalidOperationException("Movu handling unit id is required.");
        if (string.IsNullOrWhiteSpace(requestBody))
            throw new InvalidOperationException("Movu storage profile payload is required.");

        var url = $"{BuildHandlingUnitsUrl()}/{Uri.EscapeDataString(handlingUnitId)}/storageprofile";
        var response = await SendAsync(HttpMethod.Patch, url, requestBody, cancellationToken);
        return EnsureSuccess(HttpMethod.Patch, url, response);
    }

    public async Task<MovuApiResponse> CancelOrderLineAsync(string orderId, string orderLineId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId))
            throw new InvalidOperationException("Movu order id is required for outbound cancellation.");
        if (string.IsNullOrWhiteSpace(orderLineId))
            throw new InvalidOperationException("Movu order line id is required for outbound cancellation.");

        var url = $"{BuildOrdersBaseUrl()}/{Uri.EscapeDataString(orderId)}/orderlines/{Uri.EscapeDataString(orderLineId)}/cancel";
        var response = await SendAsync(HttpMethod.Post, url, body: null, cancellationToken);
        return EnsureSuccess(HttpMethod.Post, url, response);
    }

    public async Task<MovuApiResponse> UpsertOrderAsync(string orderId, string requestBody, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId))
            throw new InvalidOperationException("Movu order id is required for outbound upsert.");

        var ordersBaseUrl = BuildOrdersBaseUrl();
        var orderByIdUrl = $"{ordersBaseUrl}/{orderId}";

        using var httpClient = CreateClient();

        var getResponse = await SendAsync(httpClient, HttpMethod.Get, orderByIdUrl, body: null, cancellationToken);
        if (getResponse.StatusCode == HttpStatusCode.OK)
        {
            _logger.LogInformation("Movu order {OrderId} exists, patching existing order.", orderId);
            return await PatchOrderAsync(httpClient, orderByIdUrl, requestBody, "patch", cancellationToken);
        }

        if (getResponse.StatusCode == HttpStatusCode.NotFound)
        {
            _logger.LogInformation("Movu order {OrderId} not found, creating new order.", orderId);
            var postResponse = await SendAsync(httpClient, HttpMethod.Post, ordersBaseUrl, requestBody, cancellationToken);
            if (postResponse.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
                return postResponse with { Action = "post" };

            if (postResponse.StatusCode == HttpStatusCode.Conflict)
            {
                _logger.LogInformation("Movu POST for order {OrderId} returned 409, retrying with PATCH.", orderId);
                return await PatchOrderAsync(httpClient, orderByIdUrl, requestBody, "patch-after-409", cancellationToken);
            }

            ThrowRequestFailure(HttpMethod.Post, ordersBaseUrl, postResponse);
        }

        ThrowRequestFailure(HttpMethod.Get, orderByIdUrl, getResponse);
        throw new InvalidOperationException("Unexpected flow in Movu outbound order upsert.");
    }

    private async Task<MovuApiResponse> PatchOrderAsync(HttpClient httpClient, string url, string requestBody, string action, CancellationToken cancellationToken)
    {
        var patchResponse = await SendAsync(httpClient, HttpMethod.Patch, url, requestBody, cancellationToken);
        if (patchResponse.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
            return patchResponse with { Action = action };

        ThrowRequestFailure(HttpMethod.Patch, url, patchResponse);
        throw new InvalidOperationException("Unexpected flow in Movu outbound order patch.");
    }

    private async Task<MovuApiResponse> SendAsync(HttpMethod method, string url, string? body, CancellationToken cancellationToken)
    {
        var httpClient = CreateClient();
        return await SendAsync(httpClient, method, url, body, cancellationToken);
    }

    private static async Task<MovuApiResponse> SendAsync(HttpClient httpClient, HttpMethod method, string url, string? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Accept.ParseAdd("application/json");

        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        return new MovuApiResponse(response.StatusCode, response.ReasonPhrase, responseBody);
    }

    private static MovuApiResponse EnsureSuccess(HttpMethod method, string url, MovuApiResponse response)
    {
        if (response.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
            return response;

        throw new HttpRequestException($"Movu outbound {method.Method} {url} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {response.ResponseBody}");
    }

    private HttpClient CreateClient()
    {
        var httpClient = _httpClientFactory.CreateClient(nameof(MovuOutboundApiClient));
        EnsureSubscriptionHeader(httpClient);
        return httpClient;
    }

    private string BuildHandlingUnitsUrl()
    {
        var gatewayUrl = _configuration["MovuApimGatewayUrl"] ?? throw new InvalidOperationException("MovuApimGatewayUrl configuration is missing");
        return $"{gatewayUrl.TrimEnd('/')}/{ApiName}{HandlingUnitsPath}";
    }

    private string BuildOrdersBaseUrl()
    {
        var gatewayUrl = _configuration["MovuApimGatewayUrl"] ?? throw new InvalidOperationException("MovuApimGatewayUrl configuration is missing");
        return $"{gatewayUrl.TrimEnd('/')}/{ApiName}{OrdersPath}";
    }

    private void EnsureSubscriptionHeader(HttpClient httpClient)
    {
        var subscriptionKey = _configuration["MovuApimSubscriptionKey"] ?? throw new InvalidOperationException("MovuApimSubscriptionKey configuration is missing");
        httpClient.DefaultRequestHeaders.Remove(ApimSubscriptionHeaderName);
        httpClient.DefaultRequestHeaders.Add(ApimSubscriptionHeaderName, subscriptionKey);
    }

    private static void ThrowRequestFailure(HttpMethod method, string url, MovuApiResponse response)
    {
        throw new HttpRequestException($"Movu outbound {method.Method} {url} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {response.ResponseBody}");
    }
}
