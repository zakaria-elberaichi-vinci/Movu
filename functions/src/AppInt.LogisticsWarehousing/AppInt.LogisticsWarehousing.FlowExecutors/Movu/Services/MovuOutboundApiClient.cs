using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Helpers;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Outbound;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

public interface IMovuOutboundApiClient
{
    Task<MovuApiResponse> GetHandlingUnitsAsync(CancellationToken cancellationToken = default);
    Task<MovuApiResponse> GetHandlingUnitByIdAsync(string handlingUnitId, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> PatchHandlingUnitStorageProfileAsync(string handlingUnitId, string requestBody, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> CloseOrderAsync(string orderId, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> CancelOrderLineAsync(string orderId, string orderLineId, CancellationToken cancellationToken = default);
    Task<MovuApiResponse> UpsertOrderAsync(string orderId, string requestBody, CancellationToken cancellationToken = default);
}

public sealed record MovuApiExchange(string Method, string Url, string? RequestBody, int StatusCode, string? ReasonPhrase, string ResponseBody);

public sealed record MovuApiResponse(
    HttpStatusCode StatusCode,
    string? ReasonPhrase,
    string ResponseBody,
    string? Action = null,
    IReadOnlyList<MovuApiExchange>? Exchanges = null);

public sealed class MovuApiRequestException : HttpRequestException
{
    public MovuApiRequestException(string message, MovuApiResponse response)
        : base(message)
    {
        Response = response;
    }

    public MovuApiResponse Response { get; }
}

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

    public async Task<MovuApiResponse> CloseOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId))
            throw new InvalidOperationException("Movu order id is required for outbound close.");

        var url = $"{BuildOrdersBaseUrl()}/{Uri.EscapeDataString(orderId)}/close";
        var response = await SendAsync(HttpMethod.Post, url, body: null, cancellationToken);
        return EnsureSuccess(HttpMethod.Post, url, response);
    }

    public async Task<MovuApiResponse> UpsertOrderAsync(string orderId, string requestBody, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId))
            throw new InvalidOperationException("Movu order id is required for outbound upsert.");
        if (string.IsNullOrWhiteSpace(requestBody))
            throw new InvalidOperationException("Movu order payload is required for outbound upsert.");

        var ordersBaseUrl = BuildOrdersBaseUrl();
        var orderByIdUrl = $"{ordersBaseUrl}/{Uri.EscapeDataString(orderId)}";

        using var httpClient = CreateClient();

        var getResponse = await SendAsync(httpClient, HttpMethod.Get, orderByIdUrl, body: null, cancellationToken);
        if (getResponse.StatusCode == HttpStatusCode.OK)
        {
            _logger.LogInformation("Movu order {OrderId} exists, creating/updating order lines through POST /orders/{{id}}/orderlines.", orderId);
            var postOrderLinesResponse = await PostOrderLinesAsync(httpClient, orderId, requestBody, cancellationToken);
            var exchanges = MergeExchanges(getResponse.Exchanges, postOrderLinesResponse.Exchanges);
            return postOrderLinesResponse with { Exchanges = exchanges };
        }

        if (getResponse.StatusCode == HttpStatusCode.NotFound)
        {
            _logger.LogInformation("Movu order {OrderId} not found, creating order with mapped order lines.", orderId);

            // IMPORTANT: Tests and current Movu contract expect POST /orders (not PUT /orders/{id})
            var postResponse = await SendAsync(httpClient, HttpMethod.Post, ordersBaseUrl, requestBody, cancellationToken);
            if (postResponse.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
            {
                var exchanges = MergeExchanges(getResponse.Exchanges, postResponse.Exchanges);
                return postResponse with { Action = "post-order", Exchanges = exchanges };
            }

            ThrowRequestFailure(HttpMethod.Post, ordersBaseUrl, postResponse);
        }

        ThrowRequestFailure(HttpMethod.Get, orderByIdUrl, getResponse);
        throw new InvalidOperationException("Unexpected flow in Movu outbound order upsert.");
    }

    private async Task<MovuApiResponse> PostOrderLinesAsync(HttpClient httpClient, string orderId, string requestBody, CancellationToken cancellationToken)
    {
        var order = DeserializeOrderPayload(requestBody);
        var orderLines = order.OrderLines ?? [];
        if (orderLines.Count == 0)
        {
            _logger.LogInformation("No mapped order lines were present for existing order {OrderId}; skipping POST /orders/{{id}}/orderlines.", orderId);
            return new MovuApiResponse(HttpStatusCode.OK, "OK", "{}", "post-orderlines-skipped", Array.Empty<MovuApiExchange>());
        }

        var orderLinesUrl = $"{BuildOrdersBaseUrl()}/{Uri.EscapeDataString(orderId)}/orderlines";
        var responses = new List<MovuApiResponse>(orderLines.Count);

        foreach (var orderLine in orderLines)
        {
            // Existing order: Movu expects one order-line request object (without order header fields) per call.
            var orderLinePayload = MovuJsonSerializer.Serialize(MapOrderLineRequest(orderLine));
            var postOrderLineResponse = await SendAsync(httpClient, HttpMethod.Post, orderLinesUrl, orderLinePayload, cancellationToken);
            if (postOrderLineResponse.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
            {
                responses.Add(postOrderLineResponse);
                continue;
            }

            ThrowRequestFailure(HttpMethod.Post, orderLinesUrl, postOrderLineResponse);
            throw new InvalidOperationException("Unexpected flow in Movu outbound orderline post.");
        }

        var combinedResponseBody = JsonSerializer.Serialize(
            responses.Select(response => new
            {
                statusCode = (int)response.StatusCode,
                responseBody = TryParseJsonOrReturnString(response.ResponseBody)
            }));

        var exchanges = responses
            .SelectMany(response => response.Exchanges ?? Array.Empty<MovuApiExchange>())
            .ToList();

        return new MovuApiResponse(HttpStatusCode.OK, "OK", combinedResponseBody, "post-orderlines", exchanges);
    }

    private static PostOrderLineRequest MapOrderLineRequest(MovuOrderLine orderLine) =>
        new(
            Id: orderLine.Id,
            Slot: orderLine.Slot,
            HandlingUnitId: orderLine.HandlingUnitId,
            Gate: orderLine.Gate,
            Carriers: orderLine.Carriers ?? [],
            Barcodes: orderLine.Barcodes ?? [],
            StorageProfile: orderLine.StorageProfile);

    private static object TryParseJsonOrReturnString(string value)
    {
        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return value;
        }
    }

    private static MovuOrder DeserializeOrderPayload(string requestBody)
    {
        try
        {
            return JsonSerializer.Deserialize<MovuOrder>(requestBody) ?? throw new InvalidOperationException("Movu outbound order payload could not be deserialized.");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Movu outbound order payload is not valid JSON.", exception);
        }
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

        var exchange = new MovuApiExchange(method.Method, url, body, (int)response.StatusCode, response.ReasonPhrase, responseBody);
        return new MovuApiResponse(
            response.StatusCode,
            response.ReasonPhrase,
            responseBody,
            Exchanges: new List<MovuApiExchange> { exchange });
    }

    private static IReadOnlyList<MovuApiExchange> MergeExchanges(IReadOnlyList<MovuApiExchange>? first, IReadOnlyList<MovuApiExchange>? second)
    {
        var merged = new List<MovuApiExchange>();
        if (first is { Count: > 0 })
        {
            merged.AddRange(first);
        }

        if (second is { Count: > 0 })
        {
            merged.AddRange(second);
        }

        return merged;
    }

    private static MovuApiResponse EnsureSuccess(HttpMethod method, string url, MovuApiResponse response)
    {
        if (response.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
            return response;

        throw new MovuApiRequestException($"Movu outbound {method.Method} {url} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {response.ResponseBody}", response);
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
        throw new MovuApiRequestException($"Movu outbound {method.Method} {url} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {response.ResponseBody}", response);
    }

    private sealed record PostOrderLineRequest(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("slot"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Slot,
        [property: JsonPropertyName("handlingUnitId")] string? HandlingUnitId,
        [property: JsonPropertyName("gate")] string? Gate,
        [property: JsonPropertyName("carriers")] List<object> Carriers,
        [property: JsonPropertyName("barcodes")] List<object> Barcodes,
        [property: JsonPropertyName("storageProfile")] MovuStorageProfile? StorageProfile);
}