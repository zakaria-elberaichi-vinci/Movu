using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Validation;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.Mapper.Tests;

public sealed class MappingExecutionRequestValidatorTests
{
    [Fact]
    public void Validate_Should_Accept_Legacy_Structured_Reference()
    {
        var validator = CreateValidator();
        var result = validator.Validate(CreateStructuredRequest());

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_Should_Accept_FullFilePath_When_Default_Account_Is_Configured()
    {
        var validator = CreateValidator("testaccount");
        var result = validator.Validate(CreateFullFilePathRequest());

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_Should_Reject_When_Both_Location_Forms_Are_Missing()
    {
        var validator = CreateValidator("testaccount");
        var request = new MappingExecutionRequest
        {
            MappingKey = MappingKeys.JsonToJsonBasic,
            SourceFormat = FormatNames.Json,
            TargetFormat = FormatNames.Json,
            Input = new BlobStorageReference(),
            Output = new BlobStorageReference
            {
                AccountName = "testaccount",
                Container = "mapper-output",
                FolderPath = "normalized/json",
                FileName = "normalized-output.json"
            }
        };

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "input");
    }

    [Fact]
    public void Validate_Should_Reject_Mixed_FullFilePath_And_Structured_Fields()
    {
        var validator = CreateValidator("testaccount");
        var request = new MappingExecutionRequest
        {
            MappingKey = MappingKeys.JsonOrderToOrderLines,
            SourceFormat = FormatNames.Json,
            TargetFormat = FormatNames.Json,
            Input = new BlobStorageReference
            {
                FullFilePath = "mapper-input/basic.json",
                Container = "mapper-input"
            },
            Output = new BlobStorageReference
            {
                FullFilePath = "mapper-output/normalized/orders/order-lines.json"
            }
        };

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "input.fullFilePath");
    }

    [Fact]
    public void Validate_Should_Reject_Malformed_FullFilePath()
    {
        var validator = CreateValidator("testaccount");
        var request = new MappingExecutionRequest
        {
            MappingKey = MappingKeys.JsonOrderToOrderLines,
            SourceFormat = FormatNames.Json,
            TargetFormat = FormatNames.Json,
            Input = new BlobStorageReference
            {
                FullFilePath = "mapper-input/order.json"
            },
            Output = new BlobStorageReference
            {
                FullFilePath = "mapper-output/"
            }
        };

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "output.fullFilePath");
    }

    [Fact]
    public void Validate_Should_Reject_When_AccountName_Is_Missing_And_No_Default_Is_Configured()
    {
        var validator = CreateValidator();
        var result = validator.Validate(CreateFullFilePathRequest());

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "input.accountName");
        result.Errors.Should().Contain(error => error.PropertyName == "output.accountName");
    }

    private static MappingExecutionRequestValidator CreateValidator(string? defaultAccountName = null)
    {
        return new MappingExecutionRequestValidator(
            Options.Create(new MapperStorageOptions
            {
                DefaultAccountName = defaultAccountName
            }));
    }

    private static MappingExecutionRequest CreateStructuredRequest()
    {
        return new MappingExecutionRequest
        {
            MappingKey = MappingKeys.JsonToJsonBasic,
            SourceFormat = FormatNames.Json,
            TargetFormat = FormatNames.Json,
            Input = new BlobStorageReference
            {
                AccountName = "testaccount",
                Container = "mapper-input",
                FileName = "basic.json"
            },
            Output = new BlobStorageReference
            {
                AccountName = "testaccount",
                Container = "mapper-output",
                FolderPath = "normalized/json",
                FileName = "normalized-output.json"
            }
        };
    }

    private static MappingExecutionRequest CreateFullFilePathRequest()
    {
        return new MappingExecutionRequest
        {
            MappingKey = MappingKeys.JsonOrderToOrderLines,
            SourceFormat = FormatNames.Json,
            TargetFormat = FormatNames.Json,
            Input = new BlobStorageReference
            {
                FullFilePath = "mapper-input/order.json"
            },
            Output = new BlobStorageReference
            {
                FullFilePath = "mapper-output/normalized/orders/order-lines.json"
            }
        };
    }
}
