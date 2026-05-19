using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using AppInt.Common.FlowPlatform.Contracts;
using AppInt.Common.FlowPlatform.Exceptions;
using AppInt.Common.FlowPlatform.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu.Models.Results;
using AppInt.Common.FlowPlatform.Services;
using AppInt.Common.FlowPlatform.Serialization;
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
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("segmentCount");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("5");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("eligibleUpdateCount");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("3");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("uniqueHandlingUnitCount");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("3");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("handlingUnitIds");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("HU-20001,HU-20002,HU-20003");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("stockCategories");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("A,Q,S");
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
        response.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuUpdateHandlingUnitStorageProfile);
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("segmentCount");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("4");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("eligibleUpdateCount");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("3");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3Type").WhoseValue.Should().Be("uniqueHandlingUnitCount");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("3");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4Type").WhoseValue.Should().Be("handlingUnitIds");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("HU-20001,HU-20002,HU-20003");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId5Type").WhoseValue.Should().Be("stockCategories");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId5").WhoseValue.Should().Be("A,Q,S");
    }

    [Theory]
    [InlineData("0000000224041619", "", "zsaldi-full.xml", "Fixtures/Outputs/http/zsaldi/full-response.json", "", "full", "", 3, "HU-20001", "10")]
    [InlineData("0000000224041620", "HU-30001", "zsaldi-single.xml", "Fixtures/Outputs/http/zsaldi/single-response.json", "/HU-30001", "single", "HU-30001", 1, "HU-30001", "3")]
    public async Task ExecuteAsync_Should_Map_Zsaldi_From_Template_Input(
        string docNum,
        string exidv,
        string sourceFileName,
        string responseFixturePath,
        string expectedEndpointSuffix,
        string expectedQueryMode,
        string expectedHandlingUnitId,
        int expectedRecordCount,
        string expectedFirstExidv,
        string expectedFirstClabs)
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
        result.MessageType.Should().Be("ZSALDI01");
        result.RecordCount.Should().Be(expectedRecordCount);
        result.Content.BlobFilePath.Should().StartWith($"/{ClaimCheckContainerName}/{result.ExecutedAtUtc:yyyyMMdd}/");
        result.Content.BlobFileName.Should().Contain("movu_handlingunits_zsaldi_");
        result.Content.BlobFileName.Should().EndWith(".xml");

        outcome.ServiceBusProperties.Should().BeEquivalentTo(new ServiceBusProperties(
            "SAP",
            "Send",
            "IDocAsync",
            "1.0",
            "sbst-pubsub-app-integration-dev01",
            "ZSALDI01"));

        requests.Select(r => r.Method).Should().Equal("GET");
        requests.Select(r => r.Url).Should().Equal($"{MovuHandlingUnitsBaseUrl}{expectedEndpointSuffix}");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");

        var writtenBlob = blobStorageGateway.GetText(new BlobStorageReference
        {
            AccountName = ClaimCheckStorageAccountName,
            FullFilePath = result.Content.BlobFilePath
        });

        var sendNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Idoc/3/ZSALDI01//750/Send");
        var typesNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/3/ZSALDI01//750");
        var commonNs = XNamespace.Get("http://Microsoft.LobServices.Sap/2007/03/Types/Idoc/Common/");
        var xmlDocument = XDocument.Parse(writtenBlob);

        var root = xmlDocument.Root;
        root.Should().NotBeNull();
        root!.Name.Should().Be(sendNs + "Send");

        var idocData = root.Element(sendNs + "idocData");
        idocData.Should().NotBeNull();

        var controlRecord = idocData!.Element(typesNs + "EDI_DC40");
        controlRecord.Should().NotBeNull();
        var controlRecordElement = controlRecord!;
        controlRecordElement.Element(commonNs + "TABNAM")?.Value.Should().Be("EDI_DC40");
        controlRecordElement.Element(commonNs + "DOCNUM")?.Value.Should().Be(docNum);
        controlRecordElement.Element(commonNs + "STDMES")?.Value.Should().Be("ZSALDI");

        var zsaldiSegments = idocData.Elements(typesNs + "ZZSALDI01000").ToList();
        zsaldiSegments.Should().HaveCount(expectedRecordCount);
        zsaldiSegments[0].Element(typesNs + "DATAHEADERCOLUMN_DOCNUM")?.Value.Should().Be(docNum);
        zsaldiSegments[0].Element(typesNs + "EXIDV")?.Value.Should().Be(expectedFirstExidv);
        zsaldiSegments[0].Element(typesNs + "CLABS")?.Value.Should().Be(expectedFirstClabs);
        outcome.Traces.Select(trace => trace.Message).Should().Contain("Received handling units from Movu outbound API");
        var responseFactory = new FlowResponseFactory();
        var successResponse = responseFactory.CreateSuccess(outcome, CreateMetadata($"zsaldi-{expectedQueryMode}-response"));
        var serializedSuccessResponse = JsonSerializer.Serialize(successResponse, MapperJsonSerializer.Options);
        serializedSuccessResponse.Should().Contain("\"message\":\"Received handling units from Movu outbound API\"");
        successResponse.ArtifactUrls.Should().ContainKey("movuApiResponse");
        successResponse.ArtifactUrls.Should().ContainKey("mappedZsaldiXml");

        if (expectedQueryMode == "full")
        {
            zsaldiSegments.Single(segment => segment.Element(typesNs + "EXIDV")?.Value == "HU-20001")
                .Element(typesNs + "ALTME")?.Value.Should().Be("EA");
            zsaldiSegments.Single(segment => segment.Element(typesNs + "EXIDV")?.Value == "HU-20001")
                .Element(typesNs + "CLABS")?.Value.Should().Be("10");
            zsaldiSegments.Single(segment => segment.Element(typesNs + "EXIDV")?.Value == "HU-20002")
                .Element(typesNs + "ALTME")?.Value.Should().Be("KG");
            zsaldiSegments.Single(segment => segment.Element(typesNs + "EXIDV")?.Value == "HU-20002")
                .Element(typesNs + "CINSM")?.Value.Should().Be("5");
            zsaldiSegments.Single(segment => segment.Element(typesNs + "EXIDV")?.Value == "HU-20003")
                .Element(typesNs + "ALTME")?.Value.Should().Be("PL");
            zsaldiSegments.Single(segment => segment.Element(typesNs + "EXIDV")?.Value == "HU-20003")
                .Element(typesNs + "CSPEM")?.Value.Should().Be("2");
        }
        else
        {
            var onlySegment = zsaldiSegments.Single();
            onlySegment.Element(typesNs + "EXIDV")?.Value.Should().Be("HU-30001");
            onlySegment.Element(typesNs + "ALTME")?.Value.Should().Be("EA");
            onlySegment.Element(typesNs + "CLABS")?.Value.Should().Be("3");
        }

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be(docNum);
        outcome.TrackedProperties.Should().ContainKey("flowKey").WhoseValue.Should().Be(FlowExecutionKeys.MovuHandlingUnitsZsaldi);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1Type").WhoseValue.Should().Be("queryMode");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be(expectedQueryMode);
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2Type").WhoseValue.Should().Be("handlingUnitId");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be(expectedHandlingUnitId);
        outcome.TrackedProperties.Should().NotContainKey("BusinessProcessId3Type");
        outcome.TrackedProperties.Should().NotContainKey("BusinessProcessId3");
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_Zsaldi_Fetch_Failure_Trace()
    {
        var requestXml = FixtureTemplateRenderer.Render(
            ZsaldiRequestTemplateFixture,
            ("DOCNUM", "0000000224041621"),
            ("EXIDV", "HU-50001"));

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        SeedInputBlob(blobStorageGateway, "zsaldi-fail.xml", requestXml);

        var httpClientFactory = CreateHttpClientFactory(
            responses:
            [CreateJsonResponse(HttpStatusCode.InternalServerError, "Fixtures/Outputs/http/movu/upstream-failed.json", "Internal Server Error")]);

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, httpClientFactory: httpClientFactory);

        var executionService = ResolveExecutionService(serviceProvider);
        var metadata = CreateMetadata("zsaldi-failure");
        var action = async () => await executionService.ExecuteAsync(
            CreateClaimCheckRequest(FlowExecutionKeys.MovuHandlingUnitsZsaldi, "zsaldi-fail.xml", "zsaldi-fail.xml"),
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(exception.Which, metadata, includeExceptionDetails: false);

        response.Traces.Select(trace => trace.Message).Should().Contain("Failed to fetch handling units from Movu outbound API");
    }

}
