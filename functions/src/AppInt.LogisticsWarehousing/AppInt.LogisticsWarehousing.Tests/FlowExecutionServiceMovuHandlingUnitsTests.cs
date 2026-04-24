using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceMovuHandlingUnitsTests : FlowExecutionServiceTestBase
{
    private const string ZsaldiRequestTemplateFixture = "Fixtures/Inputs/flow_execution/movu_zsaldi/request-template.xml";

    [Fact]
    public async Task ExecuteAsync_Should_Update_Movu_HandlingUnit_StorageProfile_For_Wmmbxy()
    {
        var idocXml = FixtureResourceLoader.LoadText("Fixtures/Inputs/flow_execution/movu_wmmbxy/update-with-missing-segment.xml");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "wmmbxy-idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? Body, string? SubscriptionKey)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, body) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    body,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            },
            responses:
            [
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/storage-profile-updated.json", "OK"),
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/storage-profile-updated.json", "OK"),
                CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/movu/storage-profile-updated.json", "OK")
            ]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile, "wmmbxy-idoc.xml"),
            CreateMetadata("movu-wmmbxy"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuUpdateHandlingUnitStorageProfileFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.UpdatedHandlingUnitCount.Should().Be(3);

        requests.Select(r => r.Method).Should().Equal("PATCH", "PATCH", "PATCH");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuHandlingUnitsBaseUrl}/HU-20001/storageprofile",
            $"{MovuHandlingUnitsBaseUrl}/HU-20002/storageprofile",
            $"{MovuHandlingUnitsBaseUrl}/HU-20003/storageprofile");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");

        using var firstPayload = JsonDocument.Parse(requests[0].Body!);
        firstPayload.RootElement.GetProperty("quality").GetString().Should().Be("A");
        firstPayload.RootElement.GetProperty("bestBefore").GetString().Should().Be("2026-05-01T00:00:00Z");

        using var secondPayload = JsonDocument.Parse(requests[1].Body!);
        secondPayload.RootElement.GetProperty("quality").GetString().Should().Be("Q");
        secondPayload.RootElement.TryGetProperty("bestBefore", out _).Should().BeFalse();

        using var thirdPayload = JsonDocument.Parse(requests[2].Body!);
        thirdPayload.RootElement.GetProperty("quality").GetString().Should().Be("S");

        outcome.Traces.Select(trace => trace.Message).Should().ContainInOrder(
            "Received SAP IDOC input",
            "Mapping SAP WMMBXY IDOC to Movu handling unit storage profile updates",
            "Mapped SAP WMMBXY IDOC to Movu handling unit storage profile updates");
        outcome.Traces.Should().Contain(trace => trace.Level == "Warning" && trace.Message.Contains("Skipped WMMBXY segment"));

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041617");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMMBXY");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMMBID02");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile);
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Wmmbxy_Update_Failure()
    {
        var idocXml = FixtureResourceLoader.LoadText("Fixtures/Inputs/flow_execution/movu_wmmbxy/update-without-missing-segment.xml");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "wmmbxy-idoc-fail.xml", idocXml);

        var httpClientFactory = CreateHttpClientFactory(
            responses:
            [CreateJsonResponse(HttpStatusCode.InternalServerError, "Fixtures/Outputs/http/movu/storage-profile-failed.json", "Internal Server Error")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("movu-wmmbxy-fail");

        var action = async () => await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile, "wmmbxy-idoc-fail.xml"),
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(exception.Which, metadata, includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041618");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMMBXY");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("WMMBID02");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile);
    }

    [Theory]
    [InlineData("0000000224041619", "", "zsaldi-full.xml", "Fixtures/Outputs/http/zsaldi/full-response.json", "", "full", "", 3, "<EXIDV>HU-20001</EXIDV>", "<CLABS>10</CLABS>")]
    [InlineData("0000000224041620", "HU-30001", "zsaldi-single.xml", "Fixtures/Outputs/http/zsaldi/single-response.json", "/HU-30001", "single", "HU-30001", 1, "<EXIDV>HU-30001</EXIDV>", "<CLABS>3</CLABS>")]
    public async Task ExecuteAsync_Should_Map_Zsaldi_From_Template_Input(
        string docNum,
        string exidv,
        string sourceFileName,
        string responseFixturePath,
        string expectedEndpointSuffix,
        string expectedQueryMode,
        string expectedHandlingUnitId,
        int expectedRecordCount,
        string expectedXmlFragment1,
        string expectedXmlFragment2)
    {
        var requestXml = FixtureTemplateRenderer.Render(
            ZsaldiRequestTemplateFixture,
            ("DOCNUM", docNum),
            ("EXIDV", exidv));

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, sourceFileName, requestXml);

        var requests = new List<(string Method, string Url, string? SubscriptionKey)>();
        var httpClientFactory = CreateHttpClientFactory(
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            },
            responses: [CreateJsonResponse(HttpStatusCode.OK, responseFixturePath, "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuHandlingUnitsZsaldi, sourceFileName, sourceFileName),
            CreateMetadata($"zsaldi-{expectedQueryMode}"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuHandlingUnitsZsaldiFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MessageType.Should().Be("ZSALDI");
        result.RecordCount.Should().Be(expectedRecordCount);
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().EndWith(".xml");

        outcome.ServiceBusProperties.Should().BeEquivalentTo(new ServiceBusProperties(
            "SAP",
            "Send",
            "IDocAsync",
            "1.0",
            "sbst-pubsub-app-integration-dev01",
            "ZSALDI"));

        requests.Select(r => r.Method).Should().Equal("GET");
        requests.Select(r => r.Url).Should().Equal($"{MovuHandlingUnitsBaseUrl}{expectedEndpointSuffix}");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });

        writtenBlob.Should().Contain("<ZSALDI>");
        writtenBlob.Should().Contain("<ZZSALDI01>");
        writtenBlob.Should().Contain(expectedXmlFragment1);
        writtenBlob.Should().Contain(expectedXmlFragment2);

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be(docNum);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("messageType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("ZSALDI");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("idocType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("ZZSALDI01");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("RCVPRN");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("bemovu1120");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("flowKey");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be(FlowExecutionKeys.MovuHandlingUnitsZsaldi);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType5").WhoseValue.Should().Be("queryMode");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be(expectedQueryMode);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType6").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId6").WhoseValue.Should().Be(expectedHandlingUnitId);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Return_Base64_Response_When_Requested_For_Zsaldi()
    {
        var requestXml = FixtureTemplateRenderer.Render(
            ZsaldiRequestTemplateFixture,
            ("DOCNUM", "0000000224041619"),
            ("EXIDV", ""));

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        const string sourceFileName = "zsaldi-full.xml";
        SeedInputBlob(blobStorageGateway, sourceFileName, requestXml);

        var httpClientFactory = CreateHttpClientFactory(
            responses: [CreateJsonResponse(HttpStatusCode.OK, "Fixtures/Outputs/http/zsaldi/full-response.json", "OK")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("zsaldi-base64");

        var outcome = await executionService.ExecuteAsync(
            CreateClaimCheckRequest(
                FlowExecutionKeys.MovuHandlingUnitsZsaldi,
                sourceFileName,
                sourceFileName,
                responseFormat: FlowResponseFormat.Base64),
            metadata,
            CancellationToken.None);

        outcome.Result.Should().BeAssignableTo<JsonNode>();

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(outcome, metadata);
        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        var resultElement = jsonDocument.RootElement.GetProperty("result");

        resultElement.TryGetProperty("content", out var contentElement).Should().BeTrue();
        contentElement.TryGetProperty("base64Content", out var base64ContentElement).Should().BeTrue();
        contentElement.TryGetProperty("blob-filePath", out _).Should().BeFalse();
        contentElement.TryGetProperty("contentType", out var contentTypeElement).Should().BeTrue();
        contentTypeElement.GetString().Should().Be("application/xml");

        var base64Content = base64ContentElement.GetString()!;
        var decodedXml = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64Content));
        decodedXml.Should().Contain("<ZSALDI>");
        decodedXml.Should().Contain("<EXIDV>HU-20001</EXIDV>");

        resultElement.TryGetProperty("idocXml", out var idocXmlElement).Should().BeTrue();
        idocXmlElement.GetString().Should().Be(decodedXml);
    }
}
