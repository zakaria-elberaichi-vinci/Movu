using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

public interface IMovuOutboundOrderUpsertService
{
    Task<MovuOutboundOrderUpsertResponse> UpsertOrderAsync(
        string? orderId,
        string requestBody,
        CancellationToken cancellationToken);
}

public sealed record MovuOutboundOrderUpsertResponse(
    HttpStatusCode StatusCode,
    string? ReasonPhrase,
    string ResponseBody,
    string UpsertAction);

public sealed class MovuOutboundOrderUpsertService : IMovuOutboundOrderUpsertService
{
    private const string ApimSubscriptionHeaderName = "Ocp-Apim-Subscription-Key";
    private const string ApiName = "movu-outbound";
    private const string OrdersPath = "/api/v3/orders";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MovuOutboundOrderUpsertService> _logger;

    public MovuOutboundOrderUpsertService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<MovuOutboundOrderUpsertService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<MovuOutboundOrderUpsertResponse> UpsertOrderAsync(
        string? orderId,
        string requestBody,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(orderId))
        {
            throw new InvalidOperationException("Movu order id is required for outbound upsert.");
        }

        var ordersBaseUrl = BuildOrdersBaseUrl();
        var orderByIdUrl = $"{ordersBaseUrl}/{orderId}";

        using var httpClient = _httpClientFactory.CreateClient(nameof(MovuOutboundOrderUpsertService));
        EnsureSubscriptionHeader(httpClient);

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
            {
                return postResponse.ToResult("post");
            }

            if (postResponse.StatusCode == HttpStatusCode.Conflict)
            {
                _logger.LogInformation(
                    "Movu POST for order {OrderId} returned 409, retrying with PATCH.",
                    orderId);
                return await PatchOrderAsync(httpClient, orderByIdUrl, requestBody, "patch-after-409", cancellationToken);
            }

            ThrowRequestFailure(HttpMethod.Post, ordersBaseUrl, postResponse);
        }

        ThrowRequestFailure(HttpMethod.Get, orderByIdUrl, getResponse);
        throw new InvalidOperationException("Unexpected flow in Movu outbound order upsert.");
    }

    private async Task<MovuOutboundOrderUpsertResponse> PatchOrderAsync(
        HttpClient httpClient,
        string orderByIdUrl,
        string requestBody,
        string upsertAction,
        CancellationToken cancellationToken)
    {
        var patchResponse = await SendAsync(httpClient, HttpMethod.Patch, orderByIdUrl, requestBody, cancellationToken);
        if (patchResponse.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
        {
            return patchResponse.ToResult(upsertAction);
        }

        ThrowRequestFailure(HttpMethod.Patch, orderByIdUrl, patchResponse);
        throw new InvalidOperationException("Unexpected flow in Movu outbound order patch.");
    }

    private async Task<MovuApiResponse> SendAsync(
        HttpClient httpClient,
        HttpMethod method,
        string url,
        string? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Accept.ParseAdd("application/json");

        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        return new MovuApiResponse(response.StatusCode, response.ReasonPhrase, responseBody);
    }

    private string BuildOrdersBaseUrl()
    {
        var gatewayUrl = _configuration["MovuApimGatewayUrl"]
            ?? throw new InvalidOperationException("MovuApimGatewayUrl configuration is missing");

        return $"{gatewayUrl.TrimEnd('/')}/{ApiName}{OrdersPath}";
    }

    private void EnsureSubscriptionHeader(HttpClient httpClient)
    {
        var subscriptionKey = _configuration["MovuApimSubscriptionKey"]
            ?? throw new InvalidOperationException("MovuApimSubscriptionKey configuration is missing");

        httpClient.DefaultRequestHeaders.Remove(ApimSubscriptionHeaderName);
        httpClient.DefaultRequestHeaders.Add(ApimSubscriptionHeaderName, subscriptionKey);
    }

    private static void ThrowRequestFailure(HttpMethod method, string url, MovuApiResponse response)
    {
        throw new HttpRequestException(
            $"Movu outbound {method.Method} {url} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {response.ResponseBody}");
    }

    private sealed record MovuApiResponse(
        HttpStatusCode StatusCode,
        string? ReasonPhrase,
        string ResponseBody)
    {
        public MovuOutboundOrderUpsertResponse ToResult(string upsertAction)
            => new(StatusCode, ReasonPhrase, ResponseBody, upsertAction);
    }
}
