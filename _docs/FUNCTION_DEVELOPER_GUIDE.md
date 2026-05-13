# Function Developer Guide

## Purpose

This guide is the practical reference for changing the Logistics Warehousing function flows safely.
It reflects the current typed-handler setup, CDM notification routing, and Logic App orchestration pattern.

Use this file when you need to:

- change a mapping
- add a new notification type
- change DAS routing values (`Domain`, `Action`, `Service`, `Version`)
- change tracked properties
- change claim-check/artifact behavior
- troubleshoot production flow behavior

## Current Architecture

### Projects

- Function host:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FunctionApp`
- Flow handlers and flow models:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors`
- Logic Apps mesh:
  - `lw-mesh/la-rcv`
  - `lw-mesh/la-stdrd/workflows`

### Runtime package

The shared flow runtime (`ExecuteFlowFunction`, `FlowExecutionService`, response factory, context model) is consumed via NuGet package (`AppInt.Common.FlowPlatform`).
Its source is not maintained in this repository.

### End-to-end execution path

1. Partner webhook lands in LA receiver (`la-rcv`).
2. Receiver writes incoming payload to blob and dispatches to orchestrator Service Bus.
3. Orchestrator resolves target flow from Cosmos interface document.
4. Engine workflow calls function `ExecuteFlowFunction` with `flowKey` + claim-check input.
5. Flow handler executes typed mapping, stores artifacts, sets tracked properties, and optionally sets service bus return properties.
6. Engine optionally dispatches follow-up message to orchestrator based on returned routing data.

## Active Flow Keys

Source:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Contracts/FlowExecutionKeys.cs`

- `movu-notifications-to-cdm`
- `sap-out-wmtoid01-to-movu-order`
- `movu-cancel-order-line`
- `movu-update-handlingunit-storageprofile`
- `movu-handlingunits-zsaldi`
- `cdm-in-ordernotification-to-sap-wmtoco`
- `cdm-in-handlingunitnotification-to-sap-wmtoco`
- `cdm-in-ordernotification-to-sap-wmcato`

Important:

- `FlowExecutionKeys` symbol names may evolve for readability.
- Keep the string values stable unless you intentionally migrate external routing (Cosmos, Logic Apps, APIM/test payloads).

## Handler Map

### Inbound handlers

Path:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Handlers/Inbound`

- `MovuInboundNotificationRoutingFlowExecutionHandler.cs`
  - Flow key: `movu-notifications-to-cdm`
  - Purpose: split webhook bundle/single into per-notification CDM envelopes and assign DAS/partner route
- `MovuInboundOrderNotificationToSapWmtocoFlowExecutionHandler.cs`
  - Flow key: `cdm-in-ordernotification-to-sap-wmtoco`
  - Purpose: map order notification CDM event to SAP WMTOCO
- `MovuInboundHandlingUnitWmtocoToSapWmtocoFlowExecutionHandler.cs`
  - Flow key: `cdm-in-handlingunitnotification-to-sap-wmtoco`
  - Purpose: map `HandlingUnitDiscarded` CDM event to SAP WMTOCO
- `MovuInboundOrderNotificationToSapWmcaFlowExecutionHandler.cs`
  - Flow key: `cdm-in-ordernotification-to-sap-wmcato`
  - Purpose: map `OrderLineCancelled` CDM event to SAP WMCAID01

### Outbound handlers

Path:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Handlers/Outbound`

- `MovuOutboundSapWmtordToMovuOrderFlowExecutionHandler.cs`
  - Flow key: `sap-out-wmtoid01-to-movu-order`
  - Purpose: map SAP WMTORD IDOC to Movu order create/update or close/cancel path
- `MovuOutboundCancelOrderLineFlowExecutionHandler.cs`
  - Flow key: `movu-cancel-order-line`
  - Purpose: map SAP WMCA to Movu order line cancel API
- `MovuOutboundUpdateHandlingUnitStorageProfileFlowExecutionHandler.cs`
  - Flow key: `movu-update-handlingunit-storageprofile`
  - Purpose: map SAP WMMBXY to Movu storage profile update API
- `MovuOutboundHandlingUnitsZsaldiFlowExecutionHandler.cs`
  - Flow key: `movu-handlingunits-zsaldi`
  - Purpose: query Movu handling units and map to SAP ZSALDI output

## CDM Notification Envelope

Inbound split routing uses this envelope shape:

```json
{
  "notification": {
    "notificationType": "OrderLineProcessed",
    "notificationId": "...",
    "timeStamp": "...",
    "contextType": "...",
    "payload": {
      "id": "...",
      "order": "...",
      "handlingUnitId": "..."
    }
  },
  "versionId": "1",
  "collectionName": "notifications"
}
```

## Current Inbound DAS Routing (from splitter)

Configured in:
`MovuInboundNotificationRoutingFlowExecutionHandler.cs`

- `OrderLineFinished` -> `movuInbound` / `notificationTransformed` / `orderWebhookNotification` / `1.0` / `movu-wmtoco`
- `OrderLineProcessed` -> `movuInbound` / `notificationTransformed` / `orderWebhookNotification` / `1.0` / `movu-wmtoco`
- `OrderLineRejected` -> `movuInbound` / `notificationTransformed` / `orderWebhookNotification` / `1.0` / `movu-wmtoco`
- `HandlingUnitDiscarded` -> `movuInbound` / `notificationTransformed` / `handlingUnitWebhookNotification` / `1.0` / `movu-wmtoco`
- `OrderLineCancelled` -> `movuInbound` / `notificationTransformed` / `orderCancellationWebhookNotification` / `1.0` / `movu-wmcato`

If you change these values, matching Cosmos interface routing documents must be updated in lockstep.

## Tracked Properties Convention

All flows should keep:

- `flowKey`
- `BusinessProcessIdTypeN` + `BusinessProcessIdN` pairs

Guidelines:

- Use stable semantic keys in `BusinessProcessIdTypeN` (for example `notificationType`, `messageType`, `operation`, `orderId`).
- Avoid random renaming of existing keys used by monitoring queries.
- Keep failure paths setting tracked properties as early as possible.

## Artifacts And Claim-Check

Current practice:

- use `context.StoreArtifact(...)` for incoming payloads, mapped payloads, and external API exchanges
- do not rely on oversized inline `result` payloads for debugging
- keep claim-check output in blob for downstream transport where needed

For outbound API flows, artifacts should include:

- mapped request payload
- dispatched request payload (if transformed per endpoint path)
- API response payload
- API exchange details when available

## Change Playbooks

## 1) Add a new inbound webhook notification type

1. Add mapping entry in `MovuInboundNotificationRoutingFlowExecutionHandler.cs`.
2. Decide target `partnerKey` and DAS (`Domain`/`Action`/`Service`/`Version`).
3. Add or update downstream consumer flow key handler.
4. Add/update Cosmos interface route document.
5. Add tests:
   - routing test validates notification is not skipped
   - consumer flow test validates expected output mapping

## 2) Change SAP -> Movu order mapping (`sap-out-wmtoid01-to-movu-order`)

1. Update mapping logic in `MovuOutboundSapWmtordToMovuOrderFlowExecutionHandler.cs`.
2. Update request model in `Movu/Models/Outbound` if needed.
3. Keep tracked properties updated for operation mode (`orderUpsert` vs `orderCancel`).
4. Update `FlowExecutionServiceMovuOrderTests.cs` fixtures and assertions.

## 3) Change Movu webhook -> SAP XML mapping

1. Update matching inbound handler (`...ToSapWmtoco` or `...ToSapWmca`).
2. Keep typed XML model compatibility in `Movu/Models/Sap`.
3. Store mapped XML as artifact.
4. Keep service bus return properties only when SAP dispatch is required.
5. Update corresponding flow tests.

## 4) Change DAS values

1. Update DAS assignment in function handler.
2. Update Cosmos routing documents to match.
3. Validate orchestrator query still resolves exact flow key.
4. Validate with integration test run through orchestrator path.

## 5) Change response or error handling behavior

1. Keep top-level contract (`result`, `trackedProperties`, optional `serviceBusProperties`, `artifactUrls`) backward-compatible unless coordinated.
2. Update engine Parse JSON schemas and expressions when contract changes.
3. Validate catch scope message extraction behavior in Logic Apps.

## 6) Change file naming or claim-check strategy

1. Prefer centralized helper changes (for example flow-key normalization patterns) over per-handler duplication.
2. Keep deterministic naming to preserve debug traceability.
3. Update tests that assert filename fragments.

## Test Coverage Map

Path:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Tests`

Primary suites:

- `FlowExecutionServiceMovuOrderTests.cs`
- `FlowExecutionServiceMovuCancelOrderLineTests.cs`
- `FlowExecutionServiceMovuHandlingUnitsTests.cs`
- `FlowExecutionServiceMovuWmtocoTests.cs`
- `FlowExecutionServiceMovuInboundRoutingTests.cs`

When changing mappings, always update fixtures in:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Tests/Fixtures`

## Troubleshooting Quick Reference

### "XML root was not expected"

- Typed model root or namespace mismatch with real payload.
- Validate `[XmlRoot]`, `[XmlElement]`, and namespace usage against real sample.

### "No flow is registered for key"

- Missing or mismatched `flowKey` in request.
- Verify orchestrator-resolved flow key in Cosmos interface document.

### Orchestrator resolves wrong or no route

- DAS mismatch between produced message and Cosmos interface record.
- Validate exact casing and values for `domain`, `action`, `service`, `version`.

### Service Bus dispatch skipped unexpectedly

- No `serviceBusProperties` returned, or engine dispatch condition blocks because properties are empty.
- Validate parse schema path and dispatch condition.

### Blob read/write failures

- Validate managed identity configuration and RBAC on target storage account.
- Validate expected storage account/container path values from settings.

## Related Docs

- [FUNCTIONS.md](/C:/Work/Puratos/AppInt-LogisticsWarehousing/_docs/FUNCTIONS.md)
- [FLOW_PLATFORM_CONTEXT.md](/C:/Work/Puratos/AppInt-LogisticsWarehousing/_docs/FLOW_PLATFORM_CONTEXT.md)
