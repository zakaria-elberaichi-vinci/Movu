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
}
