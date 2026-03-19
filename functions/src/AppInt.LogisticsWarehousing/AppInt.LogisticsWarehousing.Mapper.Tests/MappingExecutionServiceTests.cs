using System.Text.Json;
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
    public async Task ExecuteAsync_Should_Map_Xml_To_Json_And_Return_Standardized_Response()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();
        var responseFactory = serviceProvider.GetRequiredService<IResponseFactory>();

        var request = new MappingExecutionRequest
        {
            MappingKey = "xml-to-json-basic",
            SourceFormat = "xml",
            TargetFormat = "json",
            Payload = """
                      <document>
                        <name>  Generic   Example  </name>
                        <category>priority item</category>
                        <items>
                          <item sku="ABC-01">2</item>
                          <item sku="XYZ-02">5</item>
                        </items>
                      </document>
                      """
        };

        var metadata = new RequestExecutionMetadata("corr-xml", "trace-xml");
        var outcome = await executionService.ExecuteAsync(request, metadata, CancellationToken.None);
        var response = responseFactory.CreateSuccess(outcome, metadata);

        response.Status.Should().Be(ResponseStatuses.Succeeded);
        response.Mapping.Key.Should().Be("xml-to-json-basic");
        response.Formats.Source.Should().Be("xml");
        response.Formats.Target.Should().Be("json");
        response.CorrelationId.Should().Be("corr-xml");
        response.TraceId.Should().Be("trace-xml");
        response.Version.Should().Be("1.0.0");
        response.Result.Should().NotBeNull();

        var result = response.Result!.ToString();
        result.Should().Contain("Generic Example");
        result.Should().Contain("PRIORITY-ITEM");
        result.Should().Contain("ABC-01");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Map_Json_To_Json_Using_Custom_Transformations()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var request = new MappingExecutionRequest
        {
            MappingKey = "json-to-json-basic",
            SourceFormat = "json",
            TargetFormat = "json",
            Payload = """
                      {
                        "sourceName": "  Generic   Example  ",
                        "status": "ready for review",
                        "lines": [
                          { "sku": "ABC-01", "quantity": 2 },
                          { "sku": "XYZ-02", "quantity": 5 }
                        ]
                      }
                      """
        };

        var outcome = await executionService.ExecuteAsync(
            request,
            new RequestExecutionMetadata("corr-json", "trace-json"),
            CancellationToken.None);

        outcome.Definition.MappingKey.Should().Be("json-to-json-basic");
        outcome.Result.Should().NotBeNull();

        var result = outcome.Result!.ToString();
        result.Should().Contain("Generic Example");
        result.Should().Contain("READY-FOR-REVIEW");
        result.Should().Contain("totalQuantity");
        result.Should().Contain("7");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Project_Verbose_Order_Down_To_Order_Lines_Only()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();
        var responseFactory = serviceProvider.GetRequiredService<IResponseFactory>();

        var request = new MappingExecutionRequest
        {
            MappingKey = "json-order-to-order-lines",
            SourceFormat = "json",
            TargetFormat = "json",
            Payload = """
                      {
                        "messageId": "MSG-20260319-001",
                        "receivedAtUtc": "2026-03-19T09:15:00Z",
                        "sourceSystem": "Imaginitive ERP",
                        "customer": {
                          "customerNumber": "CUST-1001",
                          "name": "Northwind Retail Europe",
                          "priority": "gold"
                        },
                        "auditTrail": {
                          "createdBy": "integration-bot",
                          "createdAtUtc": "2026-03-19T09:14:58Z"
                        },
                        "attachments": [
                          { "name": "packing-instructions.pdf", "type": "application/pdf" }
                        ],
                        "order": {
                          "orderNumber": "SO-2026-00421",
                          "currency": "EUR",
                          "shippingAddress": {
                            "street": "Dock Lane 4",
                            "city": "Antwerp",
                            "country": "BE"
                          },
                          "lines": [
                            {
                              "lineNumber": 10,
                              "product": {
                                "sku": "VEST-001",
                                "description": "  High   Visibility   Safety Vest "
                              },
                              "quantities": {
                                "ordered": 24,
                                "allocated": 12,
                                "uom": "ea"
                              },
                              "fulfillment": {
                                "warehouse": "wh north 01",
                                "status": "ready to pick"
                              },
                              "pricing": {
                                "unitPrice": 14.95,
                                "discountCode": "SPRING24"
                              }
                            },
                            {
                              "lineNumber": 20,
                              "product": {
                                "sku": "HELM-002",
                                "description": "Protective Helmet"
                              },
                              "quantities": {
                                "ordered": "8",
                                "allocated": 8,
                                "uom": "ea"
                              },
                              "fulfillment": {
                                "warehouse": "wh south 02",
                                "status": "awaiting carrier"
                              },
                              "notes": [
                                "Deliver on euro pallet"
                              ]
                            }
                          ]
                        }
                      }
                      """
        };

        var metadata = new RequestExecutionMetadata("corr-order-lines", "trace-order-lines");
        var outcome = await executionService.ExecuteAsync(request, metadata, CancellationToken.None);
        var response = responseFactory.CreateSuccess(outcome, metadata);

        response.Mapping.Key.Should().Be("json-order-to-order-lines");
        response.Warnings.Should().BeEmpty();
        response.Result.Should().BeOfType<JsonElement>();

        var result = (JsonElement)response.Result!;
        result.TryGetProperty("orderLines", out var orderLinesElement).Should().BeTrue();
        orderLinesElement.ValueKind.Should().Be(JsonValueKind.Array);
        orderLinesElement.GetArrayLength().Should().Be(2);

        var firstLine = orderLinesElement[0];
        firstLine.GetProperty("lineNumber").GetInt32().Should().Be(10);
        firstLine.GetProperty("sku").GetString().Should().Be("VEST-001");
        firstLine.GetProperty("description").GetString().Should().Be("High Visibility Safety Vest");
        firstLine.GetProperty("requestedQuantity").GetInt32().Should().Be(24);
        firstLine.GetProperty("unitOfMeasure").GetString().Should().Be("EA");
        firstLine.GetProperty("warehouseCode").GetString().Should().Be("WH-NORTH-01");
        firstLine.GetProperty("statusCode").GetString().Should().Be("READY-TO-PICK");

        result.ToString().Should().NotContain("customer");
        result.ToString().Should().NotContain("attachments");
        result.ToString().Should().NotContain("auditTrail");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Reject_Invalid_Request_Before_Mapping()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new MappingExecutionRequest
            {
                SourceFormat = "json",
                TargetFormat = "json",
                Payload = "{}"
            },
            new RequestExecutionMetadata("corr-invalid", "trace-invalid"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<RequestValidationException>();
        exception.Which.Details.Should().Contain(detail => detail.Target == "MappingKey");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Return_NotFound_For_Unknown_Mapping()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new MappingExecutionRequest
            {
                MappingKey = "missing-mapping",
                SourceFormat = "json",
                TargetFormat = "json",
                Payload = "{}"
            },
            new RequestExecutionMetadata("corr-missing", "trace-missing"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<MappingNotFoundException>();
        exception.Which.ErrorCode.Should().Be("mapping_not_found");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Return_Parse_Error_For_Malformed_Payload()
    {
        await using var serviceProvider = TestServiceProviderFactory.Create();
        var executionService = serviceProvider.GetRequiredService<IMappingExecutionService>();

        var action = async () => await executionService.ExecuteAsync(
            new MappingExecutionRequest
            {
                MappingKey = "xml-to-json-basic",
                SourceFormat = "xml",
                TargetFormat = "json",
                Payload = "<document><name>broken</document>"
            },
            new RequestExecutionMetadata("corr-parse", "trace-parse"),
            CancellationToken.None);

        var exception = await action.Should().ThrowAsync<PayloadParsingException>();
        exception.Which.ErrorCode.Should().Be("payload_parse_failed");
    }
}
