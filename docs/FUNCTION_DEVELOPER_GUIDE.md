# Function Developer Guide

## Purpose

This guide is a practical playbook for changing the Logistics Warehousing flow function safely.
It explains where to edit code for common production requests and what to validate before deployment.

Use this file when you need to:
- change a mapping
- change response fields
- change Service Bus dispatch behavior
- add or change tracked properties
- migrate handlers to typed models
- troubleshoot production errors quickly

## Current Runtime Architecture

### Projects

- Function host bootstrap:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FunctionApp`
- Business flow handlers and flow-specific models:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors`
- Shared runtime package source (NuGet package origin):
  - `shared-code/AppInt.LogisticsWarehousing.FlowPlatform`
- Logic Apps and mesh integration:
  - `lw-mesh/la-stdrd/workflows`
  - `lw-mesh/la-rcv`

### Execution pipeline

1. Logic App engine reads claim-check message from Service Bus.
2. Engine builds request for `POST /api/flows/execute`.
3. `ExecuteFlowFunction` parses and validates request.
4. `FlowExecutionService` resolves handler by `flowKey`.
5. Handler executes mapping and optional side effects (for example blob write).
6. Runtime returns standardized envelope with:
   - `result`
   - `trackedProperties`
   - optional top-level `serviceBusProperties`

### Where this is implemented

- Function endpoint:
  - `shared-code/AppInt.LogisticsWarehousing.FlowPlatform/Functions/ExecuteFlowFunction.cs`
- Runtime orchestration and response factory:
  - `shared-code/AppInt.LogisticsWarehousing.FlowPlatform/Services/FlowFrameworkServices.cs`
- Context and service bus return model:
  - `shared-code/AppInt.LogisticsWarehousing.FlowPlatform/Models/FlowPlatformModels.cs`
- Public response contract:
  - `shared-code/AppInt.LogisticsWarehousing.FlowPlatform/Contracts/FlowExecutionContracts.cs`

## Active Flow Keys

Source:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Contracts/FlowExecutionKeys.cs`

- `movu-id-order-lines`
- `movu-cancel-order-line`
- `movu-update-handlingunit-storageprofile`
- `movu-handlingunits-zsaldi`
- `movu-wmtoco-to-sap-wmtoco`

## Source Map For Fast Changes

### Handler entrypoints

- `MovuIdOrderLinesFlowExecutionHandler.cs`
- `MovuCancelOrderLineFlowExecutionHandler.cs`
- `MovuUpdateHandlingUnitStorageProfileFlowExecutionHandler.cs`
- `MovuHandlingUnitsZsaldiFlowExecutionHandler.cs`
- `MovuWmtocoToSapWmtocoFlowExecutionHandler.cs`

Path:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Handlers`

### Outbound API client

- `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Services/MovuOutboundApiClient.cs`

### Shared helper conventions

- `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Helpers/MovuFlowHelper.cs`
- `shared-code/AppInt.LogisticsWarehousing.FlowPlatform/Services/BlobStoragePathBuilder.cs`

### Tests

- `FlowExecutionServiceMovuOrderTests.cs`
- `FlowExecutionServiceMovuCancelOrderLineTests.cs`
- `FlowExecutionServiceMovuHandlingUnitsTests.cs`
- `FlowExecutionServiceMovuWmtocoTests.cs`
- `FlowResponseFactoryTests.cs`

Path:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Tests`

### Flow samples

- `lw-mesh/samples/flow-input-samples`
- `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.Tests/Fixtures`

## Change Playbooks

## 1) Business asks for mapping changes

Typical request:
- "field X must map to Y"
- "output XML segment must change"
- "skip processing for unsupported event types"

Where to change:
1. Update transformation logic in the matching handler in `Movu/Handlers`.
2. If shape changes, update model classes in `Movu/Models`.
3. If XML parsing behavior changes, update typed XML model attributes.
4. Update tests in the corresponding `FlowExecutionService...Tests.cs` file.
5. Update fixtures in `Tests/Fixtures` when needed.

Production guardrails:
- keep `flowKey` stable
- keep envelope structure stable unless explicitly agreed
- keep existing tracked properties unless change is intentional and communicated

## 2) Changing Service Bus return type

Typical request:
- "route follow-up to another topic"
- "messageType for dispatch must be basic type instead of message type"

Where to change:
1. In handler, update `context.SetServiceBusReturnProperties(new ServiceBusProperties(...))`.
2. Keep in mind this is emitted top-level as `serviceBusProperties`, not under `result`.
3. Verify Logic App schema and expressions read from `body('ParseFlowExecutionResponse')?['serviceBusProperties']`.

Files to verify:
- handler file in `Movu/Handlers`
- `lw-mesh/la-stdrd/workflows/movu-engine-outbound/workflow.json`
- `lw-mesh/la-stdrd/workflows/movu-engine-inbound/workflow.json`

## 3) Adding extra Service Bus properties

Current platform model has fixed fields:
- Domain
- Action
- Service
- Version
- TopicName
- MessageType

Source:
`shared-code/AppInt.LogisticsWarehousing.FlowPlatform/Models/FlowPlatformModels.cs`

If you add new fields:
1. Extend `ServiceBusProperties` record in FlowPlatform source.
2. Rebuild/publish FlowPlatform package.
3. Consume updated package version in FlowExecutors.
4. Update Logic App `ParseFlowExecutionResponse` schema for inbound and outbound engines.
5. Update dispatch compose/action mappings in both engine workflows.
6. Add tests that assert serialization and downstream use.

High risk area:
- Logic App Parse JSON failures due schema drift.

## 4) Changing trackedProperties

Typical request:
- "new business process id"
- "rename tracking key"

Where to change:
1. Handler method that builds tracked properties.
2. Tests asserting tracked properties.
3. Any Event Grid payload mapping in Logic Apps that forwards tracked properties.

Recommendation:
- prefer additive changes
- avoid removing keys used by monitoring, dashboards, or correlators

## 5) Migrating from XDocument handler to typed handler

Typed migration pattern:
1. Replace `XDocument` input with typed model in handler generic type.
2. Add/adjust typed models in `Movu/Models`.
3. Ensure XML root and namespaces match real payloads exactly.
4. Keep output contract backward compatible unless planned change.

Common failure:
- `XmlSerializer` error `... was not expected` when root element/namespace mismatches.

Use real samples:
- validate against `lw-mesh/samples/flow-input-samples`
- keep tests with real-life payload variants

## 6) Changing claim-check blob naming

Current filename logic is centralized via:
- `MovuFlowHelper.ClaimCheckFileNamePattern`
- `BlobStoragePathBuilder.BuildClaimCheckReference(...)`

If business asks for clearer file names:
1. Prefer changing pattern/helpers, not each handler separately.
2. Keep extension and folder partition predictable.
3. Verify Logic Apps only depend on path and file, not specific pattern parsing.

Current convention includes flow key and source file base name.

## 7) Changing function error behavior

Current behavior:
- handler/runtime throws platform exceptions
- response returns standardized failed envelope
- Logic App catch scopes extract message from:
  - `result.errorMessage`
  - fallback `error.message`
  - fallback action error message

Where to change:
- FlowPlatform error creation:
  - `FlowResponseFactory` in `FlowFrameworkServices.cs`
- Logic App terminate message expressions:
  - inbound and outbound workflow catch scopes

Guideline:
- do not remove `result.errorMessage` unless all consumers are updated.

## 8) Changing APIM subscription key usage for Movu outbound calls

Function outbound client uses config key:
- `MovuApimSubscriptionKey`

Source:
- `MovuOutboundApiClient.cs`

Infra wiring:
- Key Vault secret reference in `functions/infrastructure/_main.bicep`

If APIM subscription/secret names change:
1. Update APIM bicep modules and params.
2. Update function infra secret reference.
3. Redeploy APIM first, then function infra.

## 9) Logic App adjustments after response contract changes

When function response fields move or rename:
1. Update `ParseFlowExecutionResponse` schema.
2. Update all expressions that read changed fields.
3. Re-check `If` conditions that gate Service Bus dispatch.
4. Re-check compose action for dispatch payload generation.

Current important contract:
- `serviceBusProperties` is top-level, not nested under `result`.

## 10) Storage and identity changes

For blob read/write with managed identity, verify all three:
1. Correct account configuration (`MapperPlatform__Storage__DefaultAccountName`).
2. Correct managed identity client id (`MapperPlatform__Storage__ManagedIdentityClientId`).
3. Identity RBAC on storage account.

Infra source:
- `functions/infrastructure/_main.bicep`

Typical production error:
- `ManagedIdentityCredential authentication failed: Unable to load the proper Managed Identity`.

## 11) Production-safe release checklist

Before merge:
1. Run targeted tests for touched flows.
2. Validate tracked properties assertions.
3. Validate serviceBusProperties serialization assertions when touched.
4. Validate sample compatibility for changed typed models.

Before deploy:
1. Deploy APIM or infra prerequisites first if contract/secrets changed.
2. Deploy function/logic app changes.
3. Run smoke test with a real sample claim-check payload.

After deploy:
1. Check function traces for expected steps.
2. Check Logic App run history for Parse JSON and dispatch actions.
3. Check Event Grid success/error events for correlation and tracked properties.

## Troubleshooting quick reference

### Error: XML root not expected

Meaning:
- typed XML model root name or namespace does not match payload.

Check:
1. typed model attributes
2. actual sample root element
3. namespace handling

### Error: cancellation order id could not be mapped

Meaning:
- required source field (for example `E1LTCAH/CNAME`) was missing or moved.

Check:
1. real SAP sample payload
2. typed model field mapping
3. normalization/required checks in handler

### Error: service bus message not sent

Meaning:
- `serviceBusProperties.topicName` is empty or parse expression points to wrong path.

Check:
1. function response includes top-level `serviceBusProperties`
2. Logic App condition and dispatch compose expressions

### Error: function can read request but fails blob read

Meaning:
- MI selection or RBAC issue.

Check:
1. function app settings for managed identity client id
2. storage RBAC assignments
3. target account/container/path

## Related docs

- Platform and runtime context:
  - `docs/FLOW_PLATFORM_CONTEXT.md`
- Function endpoint and local run basics:
  - `docs/FUNCTIONS.md`
- PIM onboarding path for new typed flow:
  - `docs/PIM_FLOW_EXECUTION_GUIDE.md`
