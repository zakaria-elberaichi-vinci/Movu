# Functions (Azure Functions)

This folder contains the Azure Functions implementation for data mapping transformations.

## Overview

The Functions project provides a reusable .NET 10 Azure Functions mapping platform for generic source-to-target transformations. The current reference mapping is:

- `json-webhook-notification-to-wmtoco`

The platform is designed so that new mappings plug into a shared engine instead of being hardcoded inside the HTTP function.

## Solution Structure

```text
functions/
├── infrastructure/                           # Bicep and infra pipeline
└── src/AppInt.LogisticsWarehousing/
    ├── AppInt.LogisticsWarehousing.Mapper.slnx
    ├── AppInt.LogisticsWarehousing.Mapper.FunctionApp/
    ├── AppInt.LogisticsWarehousing.Mapper.Resources/
    └── AppInt.LogisticsWarehousing.Mapper.Tests/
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
  "mappingKey": "json-webhook-notification-to-wmtoco",
  "sourceFormat": "json",
  "targetFormat": "xml",
  "input": {
    "fullFilePath": "mapper-input/incoming/webhooks/source.json"
  },
  "output": {
    "fullFilePath": "mapper-output/normalized/sap/wmtoco-outbound.xml"
  },
  "options": {
    "sampleOption": "value"
  },
  "metadata": {
    "requestedBy": "local-test"
  }
}
```

`input` and `output` support two equivalent forms:

- compact: `fullFilePath` formatted as `container[/folder...]/filename.ext`
- structured: `container`, optional `folderPath`, and `fileName`

`accountName` remains supported on both objects, but it becomes optional when `MapperPlatform__Storage__DefaultAccountName` is configured for the environment.

### Success Response Example

```json
{
  "status": "Succeeded",
  "mapping": {
    "key": "json-webhook-notification-to-wmtoco",
    "name": "Webhook notification payload to WMTCID03 SAP XML",
    "version": "1.0.0"
  },
  "formats": {
    "source": "json",
    "target": "xml"
  },
  "executedAtUtc": "2026-03-19T12:34:56.789Z",
  "durationMs": 9.42,
  "correlationId": "demo-correlation-id",
  "traceId": "demo-trace-id",
  "version": "1.0.0",
  "warnings": [],
  "output": {
    "accountName": "staappintegrationdev01",
    "container": "mapper-output",
    "folderPath": "normalized/sap",
    "fileName": "wmtoco-outbound.xml"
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

When hosted in Azure, use a host key or a key for the specific HTTP-triggered function when calling `POST /api/mappings/execute` or `POST /api/flows/execute`.
If the Swagger/OpenAPI endpoints themselves are protected with `Function` auth, the `code` used to open `/api/swagger/ui` or `/api/swagger.json` can be scoped only to those OpenAPI functions and can still return `401 Unauthorized` when reused against `mappings/execute` or `flows/execute`.

### Illustrative Mapping Example

The current reference mapping converts webhook notifications into SAP XML and exercises the same request, validation, parsing, and response pipeline that new mappings should follow.

Sample request:

```json
{
  "mappingKey": "json-webhook-notification-to-wmtoco",
  "sourceFormat": "json",
  "targetFormat": "xml",
  "input": {
    "fullFilePath": "mapper-input/incoming/webhooks/source.json"
  },
  "output": {
    "fullFilePath": "mapper-output/normalized/sap/wmtoco-outbound.xml"
  }
}
```

### Local Smoke Request

```bash
curl -X POST "http://localhost:7071/api/mappings/execute" \
  -H "Content-Type: application/json" \
  -H "x-correlation-id: local-smoke-001" \
  -d '{
    "mappingKey": "json-webhook-notification-to-wmtoco",
    "sourceFormat": "json",
    "targetFormat": "xml",
    "input": {
      "accountName": "staappintegrationdev01",
      "fullFilePath": "mapper-input/incoming/webhooks/source.json"
    },
    "output": {
      "accountName": "staappintegrationdev01",
      "fullFilePath": "mapper-output/normalized/sap/wmtoco-outbound.xml"
    }
  }'
```

## Deployment Assets

- Infra pipeline: `functions/infrastructure/.azuredevops/pipelines/pipeline.yml`
- App pipeline: `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Mapper.FunctionApp/Deployment/deploy.yml`
- Bicep uses the shared ACR-backed infra catalog module pattern and targets the shared common App Service Plan naming convention.

## Notes

- This implementation prepares Azure deployment assets but does not execute any Azure deployment.
- The function reads input from Blob Storage and writes the transformed output back to Blob Storage.
- The engine currently supports JSON and XML as target output formats.
