using System.Net;
using Microsoft.Extensions.Configuration;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

public interface IMovuOutboundOrderCancellationService
{
    Task<MovuOutboundOrderCancellationResponse> CancelOrderLineAsync(
        string orderId,
        string orderLineId,
        CancellationToken cancellationToken);
}

public sealed record MovuOutboundOrderCancellationResponse(
    HttpStatusCode StatusCode,
    string? ReasonPhrase,
    string ResponseBody);

public sealed class MovuOutboundOrderCancellationService : IMovuOutboundOrderCancellationService
{
    private const string ApimSubscriptionHeaderName = "Ocp-Apim-Subscription-Key";
    private const string ApiName = "movu-outbound";
    private const string OrdersPath = "/api/v3/orders";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public MovuOutboundOrderCancellationService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    public async Task<MovuOutboundOrderCancellationResponse> CancelOrderLineAsync(
        string orderId,
        string orderLineId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(orderId))
        {
            throw new InvalidOperationException("Movu order id is required for outbound cancellation.");
        }

        if (string.IsNullOrWhiteSpace(orderLineId))
        {
            throw new InvalidOperationException("Movu order line id is required for outbound cancellation.");
        }

        var cancelUrl = BuildCancelUrl(orderId, orderLineId);
        using var httpClient = _httpClientFactory.CreateClient(nameof(MovuOutboundOrderCancellationService));
        EnsureSubscriptionHeader(httpClient);

        using var request = new HttpRequestMessage(HttpMethod.Post, cancelUrl);
        request.Headers.Accept.ParseAdd("application/json");

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
        {
            return new MovuOutboundOrderCancellationResponse(response.StatusCode, response.ReasonPhrase, responseBody);
        }

        throw new HttpRequestException(
            $"Movu outbound POST {cancelUrl} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {responseBody}");
    }

    private string BuildCancelUrl(string orderId, string orderLineId)
    {
        var gatewayUrl = _configuration["MovuApimGatewayUrl"]
            ?? throw new InvalidOperationException("MovuApimGatewayUrl configuration is missing");

        return $"{gatewayUrl.TrimEnd('/')}/{ApiName}{OrdersPath}/{Uri.EscapeDataString(orderId)}/orderlines/{Uri.EscapeDataString(orderLineId)}/cancel";
    }

    private void EnsureSubscriptionHeader(HttpClient httpClient)
    {
        var subscriptionKey = _configuration["MovuApimSubscriptionKey"]
            ?? throw new InvalidOperationException("MovuApimSubscriptionKey configuration is missing");

        httpClient.DefaultRequestHeaders.Remove(ApimSubscriptionHeaderName);
        httpClient.DefaultRequestHeaders.Add(ApimSubscriptionHeaderName, subscriptionKey);
    }
}
