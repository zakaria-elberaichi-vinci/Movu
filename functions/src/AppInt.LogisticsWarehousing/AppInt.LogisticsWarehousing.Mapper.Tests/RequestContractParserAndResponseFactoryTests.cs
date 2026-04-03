using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppInt.LogisticsWarehousing.Mapper.Tests;

public sealed class RequestContractParserAndResponseFactoryTests
{
    [Fact]
    public async Task ParseAsync_Should_Reject_Malformed_Request_Json()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var parser = serviceProvider.GetRequiredService<IRequestContractParser>();

        var action = async () => await parser.ParseAsync("{\"mappingKey\":", CancellationToken.None);

        var exception = await action.Should().ThrowAsync<RequestValidationException>();
        exception.Which.ErrorCode.Should().Be("invalid_request");
    }

    [Fact]
    public async Task ParseAsync_Should_Deserialize_FullFilePath_References()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var parser = serviceProvider.GetRequiredService<IRequestContractParser>();

        var request = await parser.ParseAsync(
            $$"""
            {
              "mappingKey": "{{MappingKeys.JsonWebhookNotificationToWmtoco}}",
              "sourceFormat": "{{FormatNames.Json}}",
              "targetFormat": "{{FormatNames.Json}}",
              "input": {
                "fullFilePath": "mapper-input/incoming/webhooks/source.json"
              },
              "output": {
                "fullFilePath": "mapper-output/normalized/sap/wmtoco-outbound.xml"
              }
            }
            """,
            CancellationToken.None);

        request.Input!.FullFilePath.Should().Be("mapper-input/incoming/webhooks/source.json");
        request.Input.AccountName.Should().BeNull();
        request.Output!.FullFilePath.Should().Be("mapper-output/normalized/sap/wmtoco-outbound.xml");
        request.Output.Container.Should().BeNull();
    }

    [Fact]
    public void CreateError_Should_Return_Standardized_Error_Envelope()
    {
        using var serviceProvider = TestServiceProviderFactory.Create();
        var responseFactory = serviceProvider.GetRequiredService<IResponseFactory>();

        var response = responseFactory.CreateError(
            new MappingNotFoundException("missing-mapping"),
            "corr-error",
            "trace-error",
            includeExceptionDetails: false);

        response.Status.Should().Be(ResponseStatuses.Failed);
        response.Error.Code.Should().Be("mapping_not_found");
        response.Error.Message.Should().Contain("missing-mapping");
        response.CorrelationId.Should().Be("corr-error");
        response.TraceId.Should().Be("trace-error");
        response.Error.Details.Should().Contain(detail => detail.Target == "mappingKey");
    }

    [Fact]
    public void CreateError_Should_Include_Diagnostics_For_Unhandled_Exceptions_When_Requested()
    {
        using var serviceProvider = TestServiceProviderFactory.Create();
        var responseFactory = serviceProvider.GetRequiredService<IResponseFactory>();

        var response = responseFactory.CreateError(
            new InvalidOperationException("boom"),
            "corr-unhandled",
            "trace-unhandled",
            includeExceptionDetails: true);

        response.Status.Should().Be(ResponseStatuses.Failed);
        response.Error.Code.Should().Be("unhandled_error");
        response.Error.Details.Should().Contain(detail => detail.Target == "exception");
    }

    [Fact]
    public void CreateSuccess_Should_Return_Output_Reference_In_Response_Envelope()
    {
        using var serviceProvider = TestServiceProviderFactory.Create();
        var responseFactory = serviceProvider.GetRequiredService<IResponseFactory>();

        var response = responseFactory.CreateSuccess(
            new MappingExecutionOutcome(
                new MappingDefinition(
                    MappingKeys.JsonWebhookNotificationToWmtoco,
                    "Webhook notification payload to WMTCID03 SAP XML",
                    FormatNames.Json,
                    [FormatNames.Xml],
                    typeof(object),
                    typeof(object),
                    "1.0.0"),
                FormatNames.Xml,
                DateTimeOffset.UtcNow,
                3.14,
                [],
                new BlobStorageReference
                {
                    AccountName = "testaccount",
                    Container = "output",
                    FolderPath = "normalized/results",
                    FileName = "result.xml"
                }),
            new RequestExecutionMetadata("corr-success", "trace-success"));

        response.Status.Should().Be(ResponseStatuses.Succeeded);
        response.Output.AccountName.Should().Be("testaccount");
        response.Output.Container.Should().Be("output");
        response.Output.FolderPath.Should().Be("normalized/results");
        response.Output.FileName.Should().Be("result.xml");
        response.Output.FullFilePath.Should().Be("output/normalized/results/result.xml");
        response.Formats.Target.Should().Be(FormatNames.Xml);
    }
}
