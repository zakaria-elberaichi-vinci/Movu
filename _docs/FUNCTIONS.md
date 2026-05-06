# Functions

This folder contains the Azure Functions implementation for the flow execution platform.

## Overview

The platform exposes a single HTTP endpoint that executes a registered flow by key and returns a standardized response envelope.

Current flows are defined in `FlowExecutionKeys`:

- `movu-id-order-lines`
- `movu-cancel-order-line`
- `movu-update-handlingunit-storageprofile`
- `movu-handlingunits-zsaldi`
- `cdm-in-ordernotification-to-sap-wmtoco`

## Solution Structure

```text
functions/
└── src/AppInt.LogisticsWarehousing/
    ├── AppInt.LogisticsWarehousing.slnx
    ├── AppInt.LogisticsWarehousing.FunctionApp/
    ├── AppInt.LogisticsWarehousing.FlowExecutors/
    └── AppInt.LogisticsWarehousing.Tests/
shared-code/
└── AppInt.Common.FlowPlatform/
```

## Architecture

- The Function App is intentionally thin and only bootstraps the host through one extension method.
- The shared NuGet package project (`shared-code/AppInt.Common.FlowPlatform`) contains contracts, runtime, middleware, OpenAPI config, and the `ExecuteFlowFunction` endpoint.
- The FlowExecutors project contains the actual business flow handlers and supporting flow-specific services, and is auto-discovered at startup.
- The Tests project exercises the execution pipeline end to end at service level.

## API

### Endpoint

`POST /api/flows/execute`

### Request Contract

```json
{
  "flowKey": "cdm-in-ordernotification-to-sap-wmtoco",
  "input": {
    "fullFilePath": "mapper-input/incoming/webhooks/source.json"
  },
  "options": {
    "sampleOption": "value"
  },
  "metadata": {
    "requestedBy": "local-test"
  }
}
```

`input` may be provided as:

- a blob reference using `accountName`, `fullFilePath`, `container`, `folderPath`, and `fileName`
- inline JSON payload for JSON-based flows

XML-based flows require a blob reference input so the payload can be read before execution.

### Success Response

```json
{
  "status": "Succeeded",
  "flow": {
    "key": "cdm-in-ordernotification-to-sap-wmtoco",
    "name": "Map Movu webhook notifications to SAP WMTOCO confirmation IDOC",
    "version": "1.0.0"
  },
  "executedAtUtc": "2026-03-19T12:34:56.789Z",
  "durationMs": 9.42,
  "correlationId": "demo-correlation-id",
  "traceId": "demo-trace-id",
  "version": "1.0.0",
  "traces": [],
  "trackedProperties": {},
  "result": {
    "success": true
  }
}
```

### Error Response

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
  "timestampUtc": "2026-03-19T12:34:56.789Z",
  "traces": [],
  "trackedProperties": {}
}
```

## Local Development

### Restore, Build, Test

```bash
cd functions/src/AppInt.LogisticsWarehousing
dotnet restore AppInt.LogisticsWarehousing.slnx
dotnet build AppInt.LogisticsWarehousing.slnx
dotnet test AppInt.LogisticsWarehousing.slnx
```

### Run Locally

```bash
cd functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FunctionApp
func start
```

### Swagger / OpenAPI

When the Function App is running locally, the API is available through:

- `http://localhost:7071/api/swagger/ui`
- `http://localhost:7071/api/openapi/v3.json`

## Notes

- The platform is flow-oriented and no longer contains a separate mapping execution path.
- The function reads input from Blob Storage when a blob reference is supplied and writes transformed output back to Blob Storage for the executing flow.
- Detailed production change playbooks (mapping updates, service bus return changes, tracked properties, logic app contract alignment, troubleshooting) are documented in `docs/FUNCTION_DEVELOPER_GUIDE.md`.
- Runtime/setup context and handler typing status are documented in `docs/FLOW_PLATFORM_CONTEXT.md`.
- Intern onboarding guide for creating a base64 XML -> typed PIM flow is documented in `docs/PIM_FLOW_EXECUTION_GUIDE.md`.
