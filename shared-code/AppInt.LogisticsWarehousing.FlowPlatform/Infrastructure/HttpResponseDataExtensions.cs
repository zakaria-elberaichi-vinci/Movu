using System.Net;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowPlatform.Serialization;
using Microsoft.Azure.Functions.Worker.Http;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Infrastructure;

internal static class HttpResponseDataExtensions
{
    public static async Task WriteJsonAsync(this HttpResponseData response, object payload)
    {
        await response.WriteStringAsync(JsonSerializer.Serialize(payload, MapperJsonSerializer.Options));
    }

    public static HttpResponseData CreateJsonResponse(this HttpRequestData request, HttpStatusCode statusCode)
    {
        var response = request.CreateResponse(statusCode);
        response.Headers.Add("Content-Type", "application/json; charset=utf-8");
        return response;
    }
}
