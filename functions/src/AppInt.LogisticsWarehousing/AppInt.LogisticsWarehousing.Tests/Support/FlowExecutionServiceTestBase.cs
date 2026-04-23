using System.Net;
using System.Text;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using Microsoft.Extensions.DependencyInjection;

namespace AppInt.LogisticsWarehousing.Tests.Support;

public abstract class FlowExecutionServiceTestBase
{
    protected const string TestAccountName = "testaccount";
    protected const string TestContainerName = "input";
    protected const string TestFolderPath = "incoming/movu";

    protected const string MovuOrdersBaseUrl = "https://test-movu-apim.azure-api.net/movu-outbound/api/v3/orders";
    protected const string MovuHandlingUnitsBaseUrl = "https://test-movu-apim.azure-api.net/movu-outbound/api/v3/handlingunits";

    protected const string ClaimCheckStorageAccountName = "staappintegrationdev01";
    protected const string ClaimCheckContainerName = "movu-flow";
    protected const string IncomingWebhookContainerName = "incoming-webhooks";
    protected const string IncomingWebhookFolderPath = "movu/wmtoco/20260421";

    protected static HttpResponseMessage CreateJsonResponse(HttpStatusCode statusCode, string fixturePath, string reasonPhrase)
    {
        return new HttpResponseMessage(statusCode)
        {
            ReasonPhrase = reasonPhrase,
            Content = new StringContent(FixtureResourceLoader.LoadText(fixturePath), Encoding.UTF8, "application/json")
        };
    }

    protected static HttpResponseMessage CreateResponse(HttpStatusCode statusCode, string reasonPhrase)
    {
        return new HttpResponseMessage(statusCode)
        {
            ReasonPhrase = reasonPhrase
        };
    }

    protected static FlowExecutionRequest CreateClaimCheckRequest(
        string flowKey,
        string fileName,
        string? sourceFileName = null,
        string accountName = TestAccountName,
        string container = TestContainerName,
        string folderPath = TestFolderPath)
    {
        if (string.IsNullOrWhiteSpace(sourceFileName))
        {
            return new FlowExecutionRequest
            {
                FlowKey = flowKey,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName,
                    container,
                    folderPath,
                    fileName
                })
            };
        }

        return new FlowExecutionRequest
        {
            FlowKey = flowKey,
            Input = JsonSerializer.SerializeToElement(new
            {
                accountName,
                container,
                folderPath,
                fileName
            }),
            Metadata = new Dictionary<string, string>
            {
                ["sourceFileName"] = sourceFileName
            }
        };
    }

    protected static RequestExecutionMetadata CreateMetadata(string suffix)
    {
        return new RequestExecutionMetadata($"corr-{suffix}", $"trace-{suffix}");
    }

    protected static IFlowExecutionService ResolveExecutionService(ServiceProvider serviceProvider)
    {
        return serviceProvider.GetRequiredService<IFlowExecutionService>();
    }

    protected static void SeedInputBlob(
        InMemoryBlobStorageGateway blobStorageGateway,
        string fileName,
        string content,
        string accountName = TestAccountName,
        string container = TestContainerName,
        string folderPath = TestFolderPath)
    {
        blobStorageGateway.SeedText(accountName, container, folderPath, fileName, content);
    }

    protected static StubHttpClientFactory CreateHttpClientFactory(
        Action<HttpRequestMessage, string?>? onRequest = null,
        params HttpResponseMessage[] responses)
    {
        return responses.Length == 1
            ? new StubHttpClientFactory(responses[0], onRequest)
            : new StubHttpClientFactory(responses, onRequest);
    }
}
