using System.Net;
using System.Text;
using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Interfaces;
using AppInt.LogisticsWarehousing.FlowExecutors.Movu;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.FlowExecutors.Google;
using AppInt.LogisticsWarehousing.FlowExecutors.Puratos;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using AppInt.LogisticsWarehousing.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using AppInt.LogisticsWarehousing.Resources.Models.Movu.Outbound;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowExecutionServiceTests
{
    private const string MovuOrdersBaseUrl = "https://test-movu-apim.azure-api.net/movu-outbound/api/v3/orders";

    [Fact]
    public async Task ExecuteAsync_Should_Ping_Google_And_Return_All_Traces()
    {
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "OK"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.PingGoogle
            },
            new RequestExecutionMetadata("corr-flow", "trace-flow"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<PingGoogleFlowResult>().Subject;
        result.Url.Should().Be("https://www.google.com/");
        result.StatusCode.Should().Be((int)HttpStatusCode.OK);
        result.Succeeded.Should().BeTrue();

        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Sending HTTP request to Google."));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Received HTTP response from Google."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Ping_Puratos_And_Return_Null_Result()
    {
        // Arrange: Setup stub HTTP client that returns a successful response
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "OK"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        // Act: Execute the PingPuratos flow
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.PingPuratos
            },
            new RequestExecutionMetadata("corr-puratos", "trace-puratos"),
            CancellationToken.None);

        // Assert: Verify the outcome
        // IMPORTANT: PingPuratos returns NO result (null) because it inherits from FlowExecutionHandlerBase (non-generic)
        outcome.Result.Should().BeNull("because PingPuratosFlowExecutionHandler inherits from FlowExecutionHandlerBase without a generic type parameter");

        // Verify traces are still collected
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Sending HTTP request to Puratos."));
        outcome.Traces.Should().Contain(trace => trace.Message.Contains("Received HTTP response from Puratos."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Raw_XDocument_Input()
    {
        var idocXml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>O</BETYP>
      <LZNUM>12345</LZNUM>
      <TANUM>987654321</TANUM>
      <PLDAT>20250415</PLDAT>
      <PZEIT>143000</PZEIT>
      <REFNR>REF-001</REFNR>
      <TAPRI>5</TAPRI>
      <LGTOR>GATE-01</LGTOR>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
        <CHARG>BATCH001</CHARG>
        <VLENR>HU-OUT-001</VLENR>
        <Z1LTORI>
          <VSOLA>100</VSOLA>
          <ALTME>EA</ALTME>
          <BRGEW>150.5</BRGEW>
        </Z1LTORI>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_LENGTH_CM</ATNAM>
          <AUSP1>120</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_WIDTH_CM</ATNAM>
          <AUSP1>80</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_HEIGHT_CM</ATNAM>
          <AUSP1>100</AUSP1>
        </ZMATMAS_CLAF>
        <Z1MOVU_STCAT>
          <MOV_STCAT>CAT1</MOV_STCAT>
          <MOV_CRTYP>EURO</MOV_CRTYP>
          <MOV_CPROP>PROP1</MOV_CPROP>
        </Z1MOVU_STCAT>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            new InMemoryBlobStorageGateway(),
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new { idocXml })
            },
            new RequestExecutionMetadata("corr-movu", "trace-movu"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowRequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "input");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Read_XDocument_Input_From_ClaimsCheck_Reference()
    {
        var idocXml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>O</BETYP>
      <LZNUM>12345</LZNUM>
      <TANUM>987654321</TANUM>
      <REFNR>REF-001</REFNR>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-blob", "trace-movu-blob"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.Success.Should().BeTrue();
        result.MovuOrderId.Should().Be("O-12345");
        result.OrderLineCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Extract_TrackedProperties_From_Movu_Idoc()
    {
        var idocXml = BuildMovuIdocWithControlRecord("0000000224041613", "I", "TO-0002242283");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Created, @"{""created"":true}", "Created")
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-tracked", "trace-movu-tracked"),
            CancellationToken.None);

        outcome.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041613");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("messageType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMTORD");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("receiverPort");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("AZ_VARIOUS");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("idocType");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("WMTOID01");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("RCVPRN");
        outcome.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("bemovu1120");

        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateSuccess(
            outcome,
            new RequestExecutionMetadata("corr-movu-tracked", "trace-movu-tracked"));

        response.TrackedProperties.Should().BeEquivalentTo(outcome.TrackedProperties);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Patch_When_Movu_Order_Already_Exists()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url, string? SubscriptionKey)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.OK, @"{""id"":""I-TO-12345""}", "OK"),
                CreateResponse(HttpStatusCode.OK, @"{""patched"":true}", "OK")
            },
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty,
                    request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var values) ? values.SingleOrDefault() : null));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-patch", "trace-movu-patch"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.ResponsePayload.Should().Contain(@"""patched"":true");
        requests.Select(r => r.Method).Should().Equal("GET", "PATCH");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            $"{MovuOrdersBaseUrl}/I-TO-12345");
        requests.Should().OnlyContain(r => r.SubscriptionKey == "test-subscription-key");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Post_When_Movu_Order_Does_Not_Exist()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Created, @"{""created"":true}", "Created")
            },
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-post", "trace-movu-post"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.ResponsePayload.Should().Contain(@"""created"":true");
        requests.Select(r => r.Method).Should().Equal("GET", "POST");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            MovuOrdersBaseUrl);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Patch_After_Post_Conflict_When_Order_Was_Created_In_Parallel()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var requests = new List<(string Method, string Url)>();
        var httpClientFactory = new StubHttpClientFactory(
            new[]
            {
                CreateResponse(HttpStatusCode.NotFound, @"{""error"":""not_found""}", "Not Found"),
                CreateResponse(HttpStatusCode.Conflict, @"{""error"":""already_exists""}", "Conflict"),
                CreateResponse(HttpStatusCode.OK, @"{""patchedAfterConflict"":true}", "OK")
            },
            onRequest: (request, _) =>
            {
                requests.Add((
                    request.Method.Method,
                    request.RequestUri?.ToString() ?? string.Empty));
            });

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-patch-after-conflict", "trace-movu-patch-after-conflict"),
            CancellationToken.None);

        var result = outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>().Subject;
        result.ResponsePayload.Should().Contain(@"""patchedAfterConflict"":true");
        requests.Select(r => r.Method).Should().Equal("GET", "POST", "PATCH");
        requests.Select(r => r.Url).Should().Equal(
            $"{MovuOrdersBaseUrl}/I-TO-12345",
            MovuOrdersBaseUrl,
            $"{MovuOrdersBaseUrl}/I-TO-12345");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Serialize_Integer_Quantity_For_Movu_Order_Lines()
    {
        var idocXml = BuildMovuIdocWithQuantity("100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            },
            onRequest: (_, requestBody) => capturedRequestBody = requestBody);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-integer", "trace-movu-integer"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var quantity = payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("storageProfile")
            .GetProperty("quantity");

        quantity.ValueKind.Should().Be(JsonValueKind.Number);
        quantity.GetInt32().Should().Be(100);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Omit_Fractional_Quantity_For_Movu_Order_Lines()
    {
        var idocXml = BuildMovuIdocWithQuantity("0.100");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            },
            onRequest: (_, requestBody) => capturedRequestBody = requestBody);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-fractional", "trace-movu-fractional"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var storageProfile = payloadDocument.RootElement
            .GetProperty("orderLines")[0]
            .GetProperty("storageProfile");

        storageProfile.TryGetProperty("quantity", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Omit_Priority_When_Due_Is_Missing()
    {
        var idocXml = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>I</BETYP>
      <LZNUM>TO-12345</LZNUM>
      <TANUM>987654321</TANUM>
      <REFNR>REF-001</REFNR>
      <LGTOR>GATE-01</LGTOR>
      <PLDAT>00000000</PLDAT>
      <PZEIT>000000</PZEIT>
      <TAPRI>5</TAPRI>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
        <CHARG>BATCH001</CHARG>
        <BESTQ>A</BESTQ>
        <NLENR>HU-IN-001</NLENR>
        <Z1LTORI>
          <VSOLA>100</VSOLA>
          <ALTME>EA</ALTME>
          <BRGEW>150.5</BRGEW>
        </Z1LTORI>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_LENGTH_CM</ATNAM>
          <AUSP1>120</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_WIDTH_CM</ATNAM>
          <AUSP1>80</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_HEIGHT_CM</ATNAM>
          <AUSP1>100</AUSP1>
        </ZMATMAS_CLAF>
        <Z1MOVU_STCAT>
          <MOV_STCAT>CAT1</MOV_STCAT>
          <MOV_CRTYP>EURO</MOV_CRTYP>
        </Z1MOVU_STCAT>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        string? capturedRequestBody = null;
        var httpClientFactory = new StubHttpClientFactory(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                ReasonPhrase = "Created"
            },
            onRequest: (_, requestBody) => capturedRequestBody = requestBody);

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            new RequestExecutionMetadata("corr-movu-priority", "trace-movu-priority"),
            CancellationToken.None);

        outcome.Result.Should().BeOfType<MovuIdOrderLinesFlowResult>();
        capturedRequestBody.Should().NotBeNullOrWhiteSpace();

        using var payloadDocument = JsonDocument.Parse(capturedRequestBody!);
        var root = payloadDocument.RootElement;
        root.TryGetProperty("due", out _).Should().BeFalse();
        root.TryGetProperty("priority", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Invalid_ClaimsCheck_Input_For_XDocument_Flow()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create(new InMemoryBlobStorageGateway());
        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input"
                })
            },
            new RequestExecutionMetadata("corr-flow-invalid", "trace-flow-invalid"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowRequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "input.fileName");
    }

    [Fact]
    public void FlowResponseFactory_Should_Include_Traces_On_Error()
    {
        var factory = new FlowResponseFactory();
        var traces = new[]
        {
            new FlowTrace(DateTimeOffset.UtcNow, "Information", "trace message")
        };

        var response = factory.CreateError(
            new FlowExecutionException("ping-google", "boom", traces),
            new RequestExecutionMetadata("corr-error", "trace-error"),
            includeExceptionDetails: false);

        response.Traces.Should().BeEquivalentTo(traces);
        response.Error.Code.Should().Be("flow_execution_failed");
        response.TrackedProperties.Should().BeEmpty();
    }

    [Fact]
    public async Task FlowResponseFactory_Should_Include_TrackedProperties_On_Error_After_Handler_Failure()
    {
        var idocXml = BuildMovuIdocWithControlRecord("0000000224041613", "I", "TO-0002242283");
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText("testaccount", "input", "incoming/movu", "idoc.xml", idocXml);

        var httpClientFactory = new StubHttpClientFactory(
            CreateResponse(HttpStatusCode.InternalServerError, @"{""error"":""upstream_failed""}", "Internal Server Error"));

        await using var serviceProvider = TestServiceProviderFactory.Create(
            blobStorageGateway,
            httpClientFactory: httpClientFactory);

        var executionService = serviceProvider.GetRequiredService<IFlowExecutionService>();
        var metadata = new RequestExecutionMetadata("corr-movu-fail", "trace-movu-fail");

        var action = async () => await executionService.ExecuteAsync(
            new FlowExecutionRequest
            {
                FlowKey = FlowExecutionKeys.MovuIdOrderLines,
                Input = JsonSerializer.SerializeToElement(new
                {
                    accountName = "testaccount",
                    container = "input",
                    folderPath = "incoming/movu",
                    fileName = "idoc.xml"
                })
            },
            metadata,
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<FlowExecutionException>();
        var responseFactory = new FlowResponseFactory();
        var response = responseFactory.CreateError(
            exception.Which,
            metadata,
            includeExceptionDetails: false);

        response.TrackedProperties.Should().ContainKey("idocNumber").WhoseValue.Should().Be("0000000224041613");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType1").WhoseValue.Should().Be("messageType");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId1").WhoseValue.Should().Be("WMTORD");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType2").WhoseValue.Should().Be("receiverPort");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId2").WhoseValue.Should().Be("AZ_VARIOUS");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType3").WhoseValue.Should().Be("idocType");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId3").WhoseValue.Should().Be("WMTOID01");
        response.TrackedProperties.Should().ContainKey("BusinessProcessIdType4").WhoseValue.Should().Be("RCVPRN");
        response.TrackedProperties.Should().ContainKey("BusinessProcessId4").WhoseValue.Should().Be("bemovu1120");
    }

    [Fact]
    public void FlowResponseFactory_Should_Return_Empty_TrackedProperties_On_Early_Error_And_Serialize_Object()
    {
        var factory = new FlowResponseFactory();
        var response = factory.CreateError(
            new FlowRequestValidationException(
                "invalid",
                [new ErrorDetail("flowKey", "The flowKey field is required.")]),
            new RequestExecutionMetadata("corr-early", "trace-early"),
            includeExceptionDetails: false);

        response.TrackedProperties.Should().BeEmpty();

        var serialized = JsonSerializer.Serialize(response, MapperJsonSerializer.Options);
        using var jsonDocument = JsonDocument.Parse(serialized);
        jsonDocument.RootElement.TryGetProperty("trackedProperties", out var trackedProperties).Should().BeTrue();
        trackedProperties.ValueKind.Should().Be(JsonValueKind.Object);
        trackedProperties.EnumerateObject().Should().BeEmpty();
    }

    private static string BuildMovuIdocWithQuantity(string quantity) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <E1LTORH>
      <BETYP>I</BETYP>
      <LZNUM>TO-12345</LZNUM>
      <TANUM>987654321</TANUM>
      <REFNR>REF-001</REFNR>
      <LGTOR>GATE-01</LGTOR>
      <E1LTORI>
        <MATNR>000000000012345678</MATNR>
        <CHARG>BATCH001</CHARG>
        <BESTQ>A</BESTQ>
        <NLENR>HU-IN-001</NLENR>
        <Z1LTORI>
          <VSOLA>{quantity}</VSOLA>
          <ALTME>EA</ALTME>
          <BRGEW>150.5</BRGEW>
        </Z1LTORI>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_LENGTH_CM</ATNAM>
          <AUSP1>120</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_WIDTH_CM</ATNAM>
          <AUSP1>80</AUSP1>
        </ZMATMAS_CLAF>
        <ZMATMAS_CLAF>
          <ATNAM>PALLET_HEIGHT_CM</ATNAM>
          <AUSP1>100</AUSP1>
        </ZMATMAS_CLAF>
        <Z1MOVU_STCAT>
          <MOV_STCAT>CAT1</MOV_STCAT>
          <MOV_CRTYP>EURO</MOV_CRTYP>
        </Z1MOVU_STCAT>
      </E1LTORI>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

    private static string BuildMovuIdocWithControlRecord(string docNum, string betyp, string lznum) =>
        $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<ZWMTOID01_EWMS>
  <IDOC>
    <EDI_DC40>
      <DOCNUM>{docNum}</DOCNUM>
      <IDOCTYP>WMTOID01</IDOCTYP>
      <MESTYP>WMTORD</MESTYP>
      <RCVPOR>AZ_VARIOUS</RCVPOR>
      <RCVPRN>BEMOVU1120</RCVPRN>
    </EDI_DC40>
    <E1LTORH>
      <BETYP>{betyp}</BETYP>
      <LZNUM>{lznum}</LZNUM>
    </E1LTORH>
  </IDOC>
</ZWMTOID01_EWMS>";

    private static HttpResponseMessage CreateResponse(
        HttpStatusCode statusCode,
        string? body = null,
        string? reasonPhrase = null)
    {
        var response = new HttpResponseMessage(statusCode)
        {
            ReasonPhrase = reasonPhrase
        };

        if (body is not null)
        {
            response.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return response;
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public StubHttpClientFactory(
            HttpResponseMessage responseMessage,
            Action<HttpRequestMessage, string?>? onRequest = null)
        {
            _client = new HttpClient(new StubHttpMessageHandler(new[] { responseMessage }, onRequest), disposeHandler: true);
        }

        public StubHttpClientFactory(
            IReadOnlyList<HttpResponseMessage> responseMessages,
            Action<HttpRequestMessage, string?>? onRequest = null)
        {
            _client = new HttpClient(new StubHttpMessageHandler(responseMessages, onRequest), disposeHandler: true);
        }

        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly IReadOnlyList<ResponseTemplate> _responseTemplates;
        private readonly Action<HttpRequestMessage, string?>? _onRequest;
        private int _requestCount;

        public StubHttpMessageHandler(
            IReadOnlyList<HttpResponseMessage> responseMessages,
            Action<HttpRequestMessage, string?>? onRequest = null)
        {
            if (responseMessages.Count == 0)
            {
                throw new ArgumentException("At least one response template is required.", nameof(responseMessages));
            }

            _responseTemplates = responseMessages
                .Select(response => ResponseTemplate.From(response))
                .ToList();
            _onRequest = onRequest;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var requestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            _onRequest?.Invoke(request, requestBody);

            var templateIndex = Math.Min(_requestCount, _responseTemplates.Count - 1);
            _requestCount++;
            return _responseTemplates[templateIndex].ToHttpResponseMessage();
        }

        private sealed record ResponseTemplate(HttpStatusCode StatusCode, string? ReasonPhrase, string? Body)
        {
            public static ResponseTemplate From(HttpResponseMessage response)
            {
                var body = response.Content is null
                    ? null
                    : response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                return new ResponseTemplate(response.StatusCode, response.ReasonPhrase, body);
            }

            public HttpResponseMessage ToHttpResponseMessage()
            {
                var response = new HttpResponseMessage(StatusCode)
                {
                    ReasonPhrase = ReasonPhrase
                };

                if (Body is not null)
                {
                    response.Content = new StringContent(Body, Encoding.UTF8, "application/json");
                }

                return response;
            }
        }
    }
}
