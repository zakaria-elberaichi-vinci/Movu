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
    [Fact]
    public async Task ExecuteAsync_Should_Map_Xml_To_Json_And_Write_Output_Blob()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/xml",
            "basic.xml",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/xml-to-json-basic/input.xml"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();
        var responseFactory = serviceProvider.GetRequiredService<IResponseFactory>();

        var request = CreateRequest(
            "xml-to-json-basic",
            FormatNames.Xml,
            FormatNames.Json,
            "incoming/xml",
            "basic.xml",
            folderPath: null,
            fileName: "xml-basic-result");

        var metadata = new RequestExecutionMetadata("corr-xml", "trace-xml");
        var outcome = await executionService.ExecuteAsync(request, metadata, CancellationToken.None);
        var response = responseFactory.CreateSuccess(outcome, metadata);

        response.Output.AccountName.Should().Be("testaccount");
        response.Output.Container.Should().Be("output");
        response.Output.FolderPath.Should().BeNull();
        response.Output.FileName.Should().Be("xml-basic-result.json");
        response.Output.FullFilePath.Should().Be("output/xml-basic-result.json");
        response.Formats.Source.Should().Be(FormatNames.Xml);
        response.Formats.Target.Should().Be(FormatNames.Json);

        var actual = blobStorageGateway.GetText(response.Output);
        var expected = FixtureResourceLoader.LoadText("Fixtures/Outputs/xml-to-json-basic/expected.json");
        FixtureAssertions.AssertJsonEquivalent(expected, actual);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Xml_To_Xml_And_Write_Output_Blob()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/xml",
            "basic.xml",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/xml-to-json-basic/input.xml"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateRequest(
                "xml-to-json-basic",
                FormatNames.Xml,
                FormatNames.Xml,
                "incoming/xml",
                "basic.xml",
                null,
                "xml-basic-result"),
            new RequestExecutionMetadata("corr-xml-xml", "trace-xml-xml"),
            CancellationToken.None);

        outcome.Output.FileName.Should().Be("xml-basic-result.xml");

        var actual = blobStorageGateway.GetText(outcome.Output);
        var expected = FixtureResourceLoader.LoadText("Fixtures/Outputs/xml-to-json-basic/expected.xml");
        FixtureAssertions.AssertXmlEquivalent(expected, actual);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Json_To_Json_And_Write_To_FolderPath()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/json",
            "basic.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-basic/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateRequest(
                "json-to-json-basic",
                FormatNames.Json,
                FormatNames.Json,
                "incoming/json",
                "basic.json",
                "warehouse/outbound",
                "normalized-output"),
            new RequestExecutionMetadata("corr-json", "trace-json"),
            CancellationToken.None);

        outcome.Output.FolderPath.Should().Be("warehouse/outbound");
        outcome.Output.FileName.Should().Be("normalized-output.json");
        outcome.Output.FullFilePath.Should().Be("output/warehouse/outbound/normalized-output.json");

        var actual = blobStorageGateway.GetText(outcome.Output);
        var expected = FixtureResourceLoader.LoadText("Fixtures/Outputs/json-basic/expected.json");
        FixtureAssertions.AssertJsonEquivalent(expected, actual);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Json_To_Xml_And_Normalize_TargetFileName_Extension()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/json",
            "basic.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-basic/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateRequest(
                "json-to-json-basic",
                FormatNames.Json,
                FormatNames.Xml,
                "incoming/json",
                "basic.json",
                "warehouse/outbound",
                "normalized-output.json"),
            new RequestExecutionMetadata("corr-json-xml", "trace-json-xml"),
            CancellationToken.None);

        outcome.Output.FolderPath.Should().Be("warehouse/outbound");
        outcome.Output.FileName.Should().Be("normalized-output.xml");
        outcome.Output.FullFilePath.Should().Be("output/warehouse/outbound/normalized-output.xml");

        var actual = blobStorageGateway.GetText(outcome.Output);
        var expected = FixtureResourceLoader.LoadText("Fixtures/Outputs/json-basic/expected.xml");
        FixtureAssertions.AssertXmlEquivalent(expected, actual);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Normalize_TargetFileName_When_No_Extension_Is_Present()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            "incoming/json",
            "basic.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-basic/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateRequest(
                "json-to-json-basic",
                FormatNames.Json,
                FormatNames.Json,
                "incoming/json",
                "basic.json",
                null,
                "bare-name"),
            new RequestExecutionMetadata("corr-name", "trace-name"),
            CancellationToken.None);

        outcome.Output.FolderPath.Should().BeNull();
        outcome.Output.FileName.Should().Be("bare-name.json");
        outcome.Output.FullFilePath.Should().Be("output/bare-name.json");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Order_Lines_Using_FullFilePath_And_Default_Account()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            null,
            "order.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-order-to-order-lines/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, defaultAccountName: "testaccount");
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateFullPathRequest(
                "json-order-to-order-lines",
                FormatNames.Json,
                FormatNames.Json,
                "input/order.json",
                "output/normalized/orders/order-lines.json"),
            new RequestExecutionMetadata("corr-order", "trace-order"),
            CancellationToken.None);

        outcome.Output.AccountName.Should().Be("testaccount");
        outcome.Output.Container.Should().Be("output");
        outcome.Output.FolderPath.Should().Be("normalized/orders");
        outcome.Output.FileName.Should().Be("order-lines.json");
        outcome.Output.FullFilePath.Should().Be("output/normalized/orders/order-lines.json");

        var actual = blobStorageGateway.GetText(outcome.Output);
        var expected = FixtureResourceLoader.LoadText("Fixtures/Outputs/json-order-to-order-lines/expected.json");
        FixtureAssertions.AssertJsonEquivalent(expected, actual);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Order_Lines_To_Xml()
    {
        var blobStorageGateway = new InMemoryBlobStorageGateway();
        blobStorageGateway.SeedText(
            "testaccount",
            "input",
            null,
            "order.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-order-to-order-lines/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway, defaultAccountName: "testaccount");
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var outcome = await executionService.ExecuteAsync(
            CreateFullPathRequest(
                "json-order-to-order-lines",
                FormatNames.Json,
                FormatNames.Xml,
                "input/order.json",
                "output/normalized/orders/order-lines.xml"),
            new RequestExecutionMetadata("corr-order-xml", "trace-order-xml"),
            CancellationToken.None);

        outcome.Output.FileName.Should().Be("order-lines.xml");

        var actual = blobStorageGateway.GetText(outcome.Output);
        var expected = FixtureResourceLoader.LoadText("Fixtures/Outputs/json-order-to-order-lines/expected.xml");
        FixtureAssertions.AssertXmlEquivalent(expected, actual);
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
            "incoming/json",
            "basic.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-basic/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            CreateRequest(
                "missing-mapping",
                FormatNames.Json,
                FormatNames.Json,
                "incoming/json",
                "basic.json",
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
            "incoming/xml",
            "broken.xml",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/xml-malformed/input.xml"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            CreateRequest(
                "xml-to-json-basic",
                FormatNames.Xml,
                FormatNames.Json,
                "incoming/xml",
                "broken.xml",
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
            "incoming/json",
            "basic.json",
            FixtureResourceLoader.LoadText("Fixtures/Inputs/json-basic/input.json"));

        await using var serviceProvider = TestServiceProviderFactory.Create(blobStorageGateway);
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            CreateRequest(
                "json-to-json-basic",
                FormatNames.Json,
                "csv",
                "incoming/json",
                "basic.json",
                null,
                "unsupported"),
            new RequestExecutionMetadata("corr-target", "trace-target"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<UnsupportedFormatException>();
        exception.Which.ErrorCode.Should().Be("unsupported_format");
    }

    private static MappingExecutionRequest CreateRequest(
        string mappingKey,
        string sourceFormat,
        string targetFormat,
        string? inputFolderPath,
        string inputFileName,
        string? folderPath,
        string fileName)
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
                FolderPath = folderPath,
                FileName = fileName
            }
        };
    }

    private static MappingExecutionRequest CreateFullPathRequest(
        string mappingKey,
        string sourceFormat,
        string targetFormat,
        string inputFullFilePath,
        string outputFullFilePath)
    {
        return new MappingExecutionRequest
        {
            MappingKey = mappingKey,
            SourceFormat = sourceFormat,
            TargetFormat = targetFormat,
            Input = new BlobStorageReference
            {
                FullFilePath = inputFullFilePath
            },
            Output = new BlobStorageReference
            {
                FullFilePath = outputFullFilePath
            }
        };
    }
}
