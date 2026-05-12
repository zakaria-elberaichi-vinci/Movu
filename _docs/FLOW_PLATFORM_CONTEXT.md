# Flow Platform Context (Current Setup)

Detailed developer change scenarios and production playbooks are documented in:

- `docs/FUNCTION_DEVELOPER_GUIDE.md`

## Runtime Bootstrapping

- `AppInt.LogisticsWarehousing.FunctionApp` is now a thin host bootstrap only.
- Startup is done via `AddLogisticsWarehousingFlowPlatform()` in:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FunctionApp/Program.cs`
- The shared runtime comes from NuGet package:
  - `AppInt.Common.FlowPlatform` (currently `0.0.2`)
  - configured in `AppInt.LogisticsWarehousing.FlowExecutors.csproj`
- NuGet sources are configured in:
  - `functions/src/AppInt.LogisticsWarehousing/NuGet.Config`

## Where Core Flow Logic Lives

- Business handlers remain in:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Handlers`
- Shared execution context, contracts and middleware are provided by the FlowPlatform package.
- Handler registration is assembly-scanned through the FlowPlatform DI extension.

## Handler Input Typing Status

- `movu-cancel-order-line`: typed XML mapping (`WmcaId01Idoc`) is active.
- `cdm-in-notification-to-sap-wmtoco`: typed JSON input (`WebhookNotificationEnvelope`).
- `sap-out-wmtoid01-to-movu-order`: typed XML mapping (`Zwmtoid01EwmsIdoc`) is active.
- `movu-update-handlingunit-storageprofile`: still `XDocument` input.
- `movu-handlingunits-zsaldi`: still `XDocument` input.

## End-to-End Message Path

1. Receiver Logic App accepts partner webhook and stores raw payload in blob.
2. Receiver publishes normalized route metadata to orchestrator topic.
3. Orchestrator resolves flow config (Cosmos callback) and dispatches to engine topic.
4. Engine Logic App calls `POST /api/flows/execute`.
5. Flow handler runs and may emit follow-up `serviceBusProperties` for Service Bus dispatch.

## Logic App Naming/Description Conventions (Applied)

- Action names are explicit about intent (parse/compose/validate/dispatch/publish/terminate).
- Complex `Compose` and `If` actions include short `description` text.
- In receiver webhook flow:
  - request normalization is split into two actions:
    - `ComposeIncomingRequestContext`
    - `ComposeAvailableWebhookRoutes`
  - route validation reads from the separate routes compose output.

## Practical Next Step For Upcoming Handler Refactors

When migrating remaining handlers to typed mappings, keep:

- `FlowKey`, `DisplayName`, output contract unchanged.
- trackedProperties keys stable (`BusinessProcessId*`, `flowKey`, `idocNumber` etc.).
- claim-check conventions unchanged (`blob-filePath`, `blob-fileName`).
- engine/orchestrator message contract unchanged.
