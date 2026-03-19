# AppInt-LogisticsWarehousing

Reusable .NET 10 Azure Functions mapping platform for generic source-to-target transformations. The first version ships with three reference mappings:

- `xml-to-json-basic`
- `json-to-json-basic`
- `json-order-to-order-lines`

The platform is designed so that new mappings plug into a shared engine instead of being hardcoded inside the HTTP function.

## Solution Structure

```text
AppInt-LogisticsWarehousing/
├── _variables/                                   # Azure DevOps environment variables
├── functions/
│   ├── infrastructure/                           # Bicep and infra pipeline
│   └── src/AppInt.LogisticsWarehousing/
│       ├── AppInt.LogisticsWarehousing.Mapper.slnx
│       ├── AppInt.LogisticsWarehousing.Mapper.FunctionApp/
│       ├── AppInt.LogisticsWarehousing.Mapper.Resources/
│       └── AppInt.LogisticsWarehousing.Mapper.Tests/
└── global.json
```

## Architecture

- The Function App stays thin: it parses the HTTP request, forwards execution to the mapping engine, and writes standardized responses.
- The Resources project contains contracts, validators, mapping registry, format readers/writers, response factory, transformation helpers, and mapping handlers.
- The Tests project validates success and failure paths end to end at service level.

### Extensibility Model

To add a new mapping:

1. Add a new `IMappingHandler` implementation in the Resources project.
2. Register a new `MappingDefinition` and the handler in `AddGenericMapperPlatform`.
3. Reuse or add the required `IFormatReader` / `IFormatWriter`.
4. Add tests for happy path, invalid input, and final output contract.

## API

### Endpoint

`POST /api/mappings/execute`

### Request Contract

```json
{
  "mappingKey": "json-to-json-basic",
  "sourceFormat": "json",
  "targetFormat": "json",
  "payload": "{ \"sourceName\": \"Generic Example\", \"status\": \"ready for review\", \"lines\": [{ \"sku\": \"ABC-01\", \"quantity\": 2 }] }",
  "options": {
    "sampleOption": "value"
  },
  "metadata": {
    "requestedBy": "local-test"
  }
}
```

### Success Response Example

```json
{
  "status": "Succeeded",
  "mapping": {
    "key": "json-to-json-basic",
    "name": "JSON document to normalized JSON payload",
    "version": "1.0.0"
  },
  "formats": {
    "source": "json",
    "target": "json"
  },
  "executedAtUtc": "2026-03-19T12:34:56.789Z",
  "durationMs": 9.42,
  "correlationId": "demo-correlation-id",
  "traceId": "demo-trace-id",
  "version": "1.0.0",
  "warnings": [],
  "result": {
    "displayName": "Generic Example",
    "statusCode": "READY-FOR-REVIEW",
    "lineCount": 1,
    "totalQuantity": 2,
    "lines": [
      {
        "sku": "ABC-01",
        "quantity": 2
      }
    ]
  }
}
```

### Error Response Example

```json
{
  "status": "Failed",
  "error": {
    "code": "payload_parse_failed",
    "message": "The payload is not valid XML.",
    "details": [
      {
        "target": "payload",
        "message": "Failed to parse payload as xml."
      }
    ]
  },
  "correlationId": "demo-correlation-id",
  "traceId": "demo-trace-id",
  "timestampUtc": "2026-03-19T12:34:56.789Z"
}
```

## Local Development

### Prerequisites

- .NET SDK `10.0.201`
- Azure Functions Core Tools

### Restore, Build, Test

```bash
cd functions/src/AppInt.LogisticsWarehousing
dotnet restore AppInt.LogisticsWarehousing.Mapper.slnx
dotnet build AppInt.LogisticsWarehousing.Mapper.slnx
dotnet test AppInt.LogisticsWarehousing.Mapper.slnx
```

### Run Locally

```bash
cd functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Mapper.FunctionApp
func start
```

### Swagger / OpenAPI

When the Function App is running locally, you can inspect and test the API through:

- `http://localhost:7071/api/swagger/ui`
- `http://localhost:7071/api/openapi/v3.json`

The Swagger UI exposes the `POST /api/mappings/execute` operation so you can exercise registered mappings interactively.

### Illustrative Mapping Example

The `json-order-to-order-lines` mapping is intentionally didactic: it takes a verbose imaginary order document with customer data, audit info, attachments, shipping details, pricing, and fulfillment metadata, and projects it down to just the order lines that a downstream warehouse-style consumer actually needs.

Sample request:

```json
{
  "mappingKey": "json-order-to-order-lines",
  "sourceFormat": "json",
  "targetFormat": "json",
  "payload": "{ \"messageId\": \"MSG-20260319-001\", \"customer\": { \"name\": \"Northwind Retail Europe\" }, \"order\": { \"orderNumber\": \"SO-2026-00421\", \"lines\": [{ \"lineNumber\": 10, \"product\": { \"sku\": \"VEST-001\", \"description\": \"High Visibility Safety Vest\" }, \"quantities\": { \"ordered\": 24, \"uom\": \"ea\" }, \"fulfillment\": { \"warehouse\": \"wh north 01\", \"status\": \"ready to pick\" } }] } }"
}
```

Sample projected result:

```json
{
  "orderLines": [
    {
      "lineNumber": 10,
      "sku": "VEST-001",
      "description": "High Visibility Safety Vest",
      "requestedQuantity": 24,
      "unitOfMeasure": "EA",
      "warehouseCode": "WH-NORTH-01",
      "statusCode": "READY-TO-PICK"
    }
  ]
}
```

### Local Smoke Request

```bash
curl -X POST "http://localhost:7071/api/mappings/execute" \
  -H "Content-Type: application/json" \
  -H "x-correlation-id: local-smoke-001" \
  -d '{
    "mappingKey": "xml-to-json-basic",
    "sourceFormat": "xml",
    "targetFormat": "json",
    "payload": "<document><name>Generic Example</name><category>priority item</category><items><item sku=\"ABC-01\">2</item></items></document>"
  }'
```

## Deployment Assets

- Infra pipeline: `functions/infrastructure/.azuredevops/pipelines/pipeline.yml`
- App pipeline: `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Mapper.FunctionApp/Deployment/deploy.yml`
- Bicep uses the shared ACR-backed infra catalog module pattern and targets the shared common App Service Plan naming convention.

## Notes

- This implementation prepares Azure deployment assets but does not execute any Azure deployment.
- The first version supports JSON output only, while the engine abstractions are ready for additional formats.
