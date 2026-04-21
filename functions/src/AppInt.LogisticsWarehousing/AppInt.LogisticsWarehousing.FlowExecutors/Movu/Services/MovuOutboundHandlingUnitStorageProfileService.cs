using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Movu.Services;

public interface IMovuOutboundHandlingUnitStorageProfileService
{
    Task<MovuOutboundHandlingUnitStorageProfileResponse> PatchStorageProfileAsync(
        string handlingUnitId,
        string requestBody,
        CancellationToken cancellationToken);
}

public sealed record MovuOutboundHandlingUnitStorageProfileResponse(
    HttpStatusCode StatusCode,
    string? ReasonPhrase,
    string ResponseBody);

public sealed class MovuOutboundHandlingUnitStorageProfileService : IMovuOutboundHandlingUnitStorageProfileService
{
    private const string ApimSubscriptionHeaderName = "Ocp-Apim-Subscription-Key";
    private const string ApiName = "movu-outbound";
    private const string HandlingUnitsPath = "/api/v3/handlingunits";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public MovuOutboundHandlingUnitStorageProfileService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    public async Task<MovuOutboundHandlingUnitStorageProfileResponse> PatchStorageProfileAsync(
        string handlingUnitId,
        string requestBody,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(handlingUnitId))
        {
            throw new InvalidOperationException("Movu handling unit id is required.");
        }

        if (string.IsNullOrWhiteSpace(requestBody))
        {
            throw new InvalidOperationException("Movu storage profile payload is required.");
        }

        var patchUrl = BuildPatchUrl(handlingUnitId);
        var httpClient = _httpClientFactory.CreateClient(nameof(MovuOutboundHandlingUnitStorageProfileService));
        EnsureSubscriptionHeader(httpClient);

        using var request = new HttpRequestMessage(HttpMethod.Patch, patchUrl)
        {
            Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.ParseAdd("application/json");

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.StatusCode is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices)
        {
            return new MovuOutboundHandlingUnitStorageProfileResponse(response.StatusCode, response.ReasonPhrase, responseBody);
        }

        throw new HttpRequestException(
            $"Movu outbound PATCH {patchUrl} failed with status {(int)response.StatusCode} ({response.ReasonPhrase ?? "n/a"}). Response: {responseBody}");
    }

    private string BuildPatchUrl(string handlingUnitId)
    {
        var gatewayUrl = _configuration["MovuApimGatewayUrl"]
            ?? throw new InvalidOperationException("MovuApimGatewayUrl configuration is missing");

        return $"{gatewayUrl.TrimEnd('/')}/{ApiName}{HandlingUnitsPath}/{Uri.EscapeDataString(handlingUnitId)}/storageprofile";
    }

    private void EnsureSubscriptionHeader(HttpClient httpClient)
    {
        var subscriptionKey = _configuration["MovuApimSubscriptionKey"]
            ?? throw new InvalidOperationException("MovuApimSubscriptionKey configuration is missing");

        httpClient.DefaultRequestHeaders.Remove(ApimSubscriptionHeaderName);
        httpClient.DefaultRequestHeaders.Add(ApimSubscriptionHeaderName, subscriptionKey);
    }
}
