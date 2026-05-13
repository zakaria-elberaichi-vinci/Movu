# Flow Platform Context (Current Setup)

Detailed production change scenarios are documented in:

- `_docs/FUNCTION_DEVELOPER_GUIDE.md`

## Runtime Bootstrapping

- `AppInt.LogisticsWarehousing.FunctionApp` is a thin host bootstrap only.
- Startup is done via `AddLogisticsWarehousingFlowPlatform()` in:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FunctionApp/Program.cs`
- Shared runtime is consumed via NuGet package:
  - `AppInt.Common.FlowPlatform`
- NuGet sources are configured in:
  - `functions/src/AppInt.LogisticsWarehousing/NuGet.Config`

## Where Core Flow Logic Lives

- Business handlers:
  - `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Handlers`
- Shared execution context, contracts, and middleware come from `AppInt.Common.FlowPlatform`.
- Handler registration is assembly-scanned via the FlowPlatform DI extension.

## Active Flow Keys

From:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Contracts/FlowExecutionKeys.cs`

- `movu-notifications-to-cdm`
- `sap-out-wmtoid01-to-movu-order`
- `movu-cancel-order-line`
- `movu-update-handlingunit-storageprofile`
- `movu-handlingunits-zsaldi`
- `cdm-in-ordernotification-to-sap-wmtoco`
- `cdm-in-handlingunitnotification-to-sap-wmtoco`
- `cdm-in-ordernotification-to-sap-wmcato`

## Handler Input Typing Status

All active flows are typed:

- `movu-notifications-to-cdm`: `WebhookNotificationEnvelope` input
- `sap-out-wmtoid01-to-movu-order`: `Zwmtoid01EwmsIdoc` input
- `movu-cancel-order-line`: `WmcaId01Idoc` input
- `movu-update-handlingunit-storageprofile`: `Zwmmbxy01EwmsIdoc` input
- `movu-handlingunits-zsaldi`: `ZsaldiRequestIdoc` input
- `cdm-in-ordernotification-to-sap-wmtoco`: `CdmNotificationEnvelope` input
- `cdm-in-handlingunitnotification-to-sap-wmtoco`: `CdmNotificationEnvelope` input
- `cdm-in-ordernotification-to-sap-wmcato`: `CdmNotificationEnvelope` input

## End-to-End Message Path

1. Receiver Logic App accepts partner webhook and stores raw payload in blob.
2. Receiver publishes normalized route metadata to orchestrator topic.
3. Orchestrator resolves flow config from Cosmos and dispatches to engine queue.
4. Engine Logic App calls `POST /api/flows/execute`.
5. Flow handler executes typed mapping and emits:
   - `result`
   - `trackedProperties`
   - optional `serviceBusProperties`
   - `artifactUrls`

## Logic App Conventions (Current)

- Action names are explicit and functional.
- Complex compose/condition actions include short descriptions.
- Receiver request normalization is split into:
  - `ComposeIncomingRequestContext`
  - `ComposeAvailableWebhookRoutes`
- Engine workflows parse function response and set tracked properties from that parsed payload.

## Practical Rule For Future Refactors

When changing handlers:

- keep `flowKey` string stable unless migration is intentional
- keep tracked property keys stable where monitoring depends on them
- keep claim-check and artifact behavior deterministic
- update Cosmos routing when DAS values change
