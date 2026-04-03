using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppInt.LogisticsWarehousing.Mapper.Tests;

public sealed class MappingExecutionServiceTests
{
    [Theory]
    [InlineData(MappingKeys.JsonWebhookNotificationToWmtoco, FormatNames.Json, FormatNames.Xml, "Fixtures/Inputs/json-webhook-notification-to-wmtoco/inbound_rejected_input.json", "Fixtures/Outputs/json-webhook-notification-to-wmtoco/inbound_rejected_expected.xml", "incoming/webhooks", "inbound-rejected.json", "normalized/sap", "wmtoco-inbound")]
    [InlineData(MappingKeys.JsonWebhookNotificationToWmtoco, FormatNames.Json, FormatNames.Xml, "Fixtures/Inputs/json-webhook-notification-to-wmtoco/outbound_processed_input.json", "Fixtures/Outputs/json-webhook-notification-to-wmtoco/outbound_processed_expected.xml", "incoming/webhooks", "outbound-processed.json", "normalized/sap", "wmtoco-outbound")]
    public async Task ExecuteAsync_Should_Map_And_Write_Output_Blob(
        string mappingKey,
        string sourceFormat,
        string targetFormat,
        string inputFixturePath,
        string expectedOutputPath,
        string? inputFolderPath,
        string inputFileName,
        string? outputFolderPath,
        string outputFileName)
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            inputFolderPath,
            inputFileName,
            FixtureResourceLoader.LoadText(inputFixturePath));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var request = CreateRequest(
            mappingKey,
            sourceFormat,
            targetFormat,
            inputFolderPath,
            inputFileName,
            outputFolderPath,
            outputFileName);

        var metadata = new RequestExecutionMetadata($"corr-{mappingKey}", $"trace-{mappingKey}");

        var outcome = await executionService.ExecuteAsync(request, metadata, CancellationToken.None);

        outcome.Output.AccountName.Should().Be("testaccount");
        outcome.Output.Container.Should().Be("output");
        outcome.Output.FolderPath.Should().Be(outputFolderPath);
        outcome.Output.FileName.Should().Be($"{outputFileName}.{targetFormat}");

        var actual = blobStorageGateway.GetText(outcome.Output);
        var expected = FixtureResourceLoader.LoadText(expectedOutputPath);
        AssertContentEquivalent(targetFormat, expected, actual);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Normalize_TargetFileName_When_No_Extension_Is_Present()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/webhooks",
            "outbound-processed.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-webhook-notification-to-wmtoco/outbound_processed_input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateRequest(
                MappingKeys.JsonWebhookNotificationToWmtoco,
                FormatNames.Json,
                FormatNames.Xml,
                "incoming/webhooks",
                "outbound-processed.json",
                null,
                "bare-name"),
            new RequestExecutionMetadata("corr-name", "trace-name"),
            CancellationToken.None);

        outcome.Output.FolderPath.Should().BeNull();
        outcome.Output.FileName.Should().Be("bare-name.xml");
        outcome.Output.FullFilePath.Should().Be("output/bare-name.xml");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Invalid_Request_Before_Mapping()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create(new InMemoryBlobStorageGateway());
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new MappingExecutionRequest
            {
                SourceFormat = FormatNames.Json,
                TargetFormat = FormatNames.Json
            },
            new RequestExecutionMetadata("corr-invalid", "trace-invalid"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<RequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "MappingKey");
        exception.Which.Details.Should().Contain(detail => detail.Target == "Input");
        exception.Which.Details.Should().Contain(detail => detail.Target == "Output");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Return_NotFound_For_Unknown_Mapping()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/webhooks",
            "inbound-rejected.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-webhook-notification-to-wmtoco/inbound_rejected_input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            CreateRequest(
                "missing-mapping",
                FormatNames.Json,
                FormatNames.Xml,
                "incoming/webhooks",
                "inbound-rejected.json",
                null,
                "missing"),
            new RequestExecutionMetadata("corr-missing", "trace-missing"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<MappingNotFoundException>();
        exception.Which.ErrorCode.Should().Be("mapping_not_found");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Return_Parse_Error_For_Malformed_Payload()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/webhooks",
            "broken.json",
            "{\"notifications\":[");

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            CreateRequest(
                MappingKeys.JsonWebhookNotificationToWmtoco,
                FormatNames.Json,
                FormatNames.Xml,
                "incoming/webhooks",
                "broken.json",
                null,
                "broken"),
            new RequestExecutionMetadata("corr-parse", "trace-parse"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<PayloadParsingException>();
        exception.Which.ErrorCode.Should().Be("payload_parse_failed");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Return_Unsupported_Format_For_Unknown_Target_Format()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/webhooks",
            "outbound-processed.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-webhook-notification-to-wmtoco/outbound_processed_input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            CreateRequest(
                MappingKeys.JsonWebhookNotificationToWmtoco,
                FormatNames.Json,
                "csv",
                "incoming/webhooks",
                "outbound-processed.json",
                null,
                "unsupported"),
            new RequestExecutionMetadata("corr-target", "trace-target"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<UnsupportedFormatException>();
        exception.Which.ErrorCode.Should().Be("unsupported_format");
    }

    private static void AssertContentEquivalent(string targetFormat, string expected, string actual)
    {
        if (targetFormat == FormatNames.Json)
            FixtureAssertions.AssertJsonEquivalent(expected, actual);
        else
            FixtureAssertions.AssertXmlEquivalent(expected, actual);
    }

    private static MappingExecutionRequest CreateRequest(
        string mappingKey,
        string sourceFormat,
        string targetFormat,
        string? inputFolderPath,
        string inputFileName,
        string? outputFolderPath,
        string outputFileName)
    {
        return new MappingExecutionRequest
        {
            MappingKey = mappingKey,
            SourceFormat = sourceFormat,
            TargetFormat = targetFormat,
            Input = new BlobStorageReference
            {
                AccountName = "testaccount",
                Container = "input",
                FolderPath = inputFolderPath,
                FileName = inputFileName
            },
            Output = new BlobStorageReference
            {
                AccountName = "testaccount",
                Container = "output",
                FolderPath = outputFolderPath,
                FileName = outputFileName
            }
        };
    }
}
