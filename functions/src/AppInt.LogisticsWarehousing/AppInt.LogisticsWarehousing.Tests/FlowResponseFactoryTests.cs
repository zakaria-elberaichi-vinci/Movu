using System.Text.Json;
using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using AppInt.LogisticsWarehousing.FlowExecutors.Exceptions;
using AppInt.LogisticsWarehousing.FlowExecutors.Models;
using AppInt.LogisticsWarehousing.FlowExecutors.Services;
using AppInt.LogisticsWarehousing.Resources.Contracts;
using AppInt.LogisticsWarehousing.Resources.Models;
using AppInt.LogisticsWarehousing.Resources.Serialization;
using FluentAssertions;

namespace AppInt.LogisticsWarehousing.Tests;

public sealed class FlowResponseFactoryTests
{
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
}
