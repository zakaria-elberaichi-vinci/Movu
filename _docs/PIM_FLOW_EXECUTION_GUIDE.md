# PIM Flow Execution Guide (Intern-Friendly)

## Goal

Create a new flow execution in the `FlowExecutors` project under a new `PIM` folder, so the Azure Function can be called locally with this request shape:

```json
{
  "flowKey": "your-new-pim-flow-key",
  "input": {
    "data": "{BASE64ENCODEDFILEDATA}",
    "content-type": "application/xml"
  }
}
```

The new flow must:

1. Accept base64 input (`input.data`).
2. Decode it to XML.
3. Deserialize XML to a typed SAP C# model.
4. Map that typed SAP model to a typed PIM model.
5. Return a standard flow result.

## Important Context From This Repository

- Local solution: `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.slnx`
- Function host project: `AppInt.LogisticsWarehousing.FunctionApp`
- Flow handlers project: `AppInt.LogisticsWarehousing.FlowExecutors`
- Handlers are auto-discovered by assembly scan, no manual registration is needed.
- Existing flow keys are in:
  `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors/Movu/Contracts/FlowExecutionKeys.cs`
- Broader production change scenarios for existing flows are documented in:
  `_docs/FUNCTION_DEVELOPER_GUIDE.md`

Important:

- `cdm-in-ordernotification-to-sap-wmtoco` already exists. Do not reuse it for the new PIM flow.
- Use a new unique flow key (example: `sap-message-to-pim-product`).

## 1. Prerequisites (Visual Studio)

1. Install Visual Studio 2022 (latest) with:
   - `.NET desktop development`
   - `ASP.NET and web development`
   - `Azure development`
2. Install Azure Functions Core Tools v4.
3. Ensure .NET SDK 10 is installed (repo uses `global.json` with `10.0.0`).
4. Sign in to Azure DevOps feed access if NuGet restore fails:
   - feed in `functions/src/AppInt.LogisticsWarehousing/NuGet.Config`
   - `PuratosIntegrationFeed`

## 2. Open and Run Locally

1. Open:
   `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.slnx`
2. Set startup project to:
   `AppInt.LogisticsWarehousing.FunctionApp`
3. Verify `local.settings.json` exists in:
   `functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FunctionApp/local.settings.json`
4. Build and run (F5).
5. Check API is up:
   - `http://localhost:7071/api/swagger/ui`
   - `http://localhost:7071/api/openapi/v3.json`

## 3. Create the New `PIM` Structure

Inside:
`functions/src/AppInt.LogisticsWarehousing/AppInt.LogisticsWarehousing.FlowExecutors`

Create:

```text
PIM/
  Contracts/
    PimFlowExecutionKeys.cs
  Handlers/
    SapToPimFlowExecutionHandler.cs
  Helpers/
    PimFlowHelper.cs
    SapXmlDeserializer.cs
  Models/
    Inbound/
      PimBase64Input.cs
    Sap/
      SapMessage.cs
    Outbound/
      PimMessage.cs
    Results/
      SapToPimFlowResult.cs
```

Keep this same split as existing flows: contracts + handlers + models + helpers.

## 4. Add a New Flow Key

Create `PimFlowExecutionKeys.cs`:

```csharp
namespace AppInt.LogisticsWarehousing.FlowExecutors.PIM.Contracts;

public static class PimFlowExecutionKeys
{
    public const string SapMessageToPimProduct = "sap-message-to-pim-product";
}
```

## 5. Create the Request Input Model (Base64 + content-type)

Create `PimBase64Input.cs`:

```csharp
using System.Text.Json.Serialization;

namespace AppInt.LogisticsWarehousing.FlowExecutors.PIM.Models.Inbound;

public sealed class PimBase64Input
{
    [JsonPropertyName("data")]
    public string? Data { get; init; }

    [JsonPropertyName("content-type")]
    public string? ContentType { get; init; }
}
```

Why `JsonPropertyName`:

- JSON field is `content-type` (with a hyphen), which is not a valid C# property name.

## 6. Build the Handler (Typed Pattern)

Create `SapToPimFlowExecutionHandler.cs` and use:

- `FlowInputHandlerBase<PimBase64Input, SapToPimFlowResult>`

Suggested method split (same style as current handlers):

1. `HandleAsync(...)`
2. `ValidateInput(...)`
3. `DecodeBase64Xml(...)`
4. `DeserializeSapMessage(...)`
5. `MapSapToPim(...)`
6. `BuildTrackedProperties(...)`
7. `BuildResult(...)`
8. Small trace methods (`TraceInputReceived`, `TraceMappingComplete`, ...)

Minimal skeleton:

```csharp
public sealed class SapToPimFlowExecutionHandler
    : FlowInputHandlerBase<PimBase64Input, SapToPimFlowResult>
{
    public override string FlowKey => PimFlowExecutionKeys.SapMessageToPimProduct;
    public override string DisplayName => "Map SAP message to PIM message";
    public override string Version => "1.0.0";

    public override Task<SapToPimFlowResult> HandleAsync(
        PimBase64Input input,
        FlowExecutionContext context,
        CancellationToken cancellationToken)
    {
        // 1) Validate input
        // 2) Decode input.Data from base64 -> xml string
        // 3) Deserialize xml string -> typed SAP model
        // 4) Map typed SAP model -> typed PIM model
        // 5) Return result
    }
}
```

## 7. Decode Base64 and Deserialize XML (Typed SAP Model)

Recommended helper logic:

1. Base64 decode

```csharp
var xmlBytes = Convert.FromBase64String(input.Data!);
var xml = Encoding.UTF8.GetString(xmlBytes);
```

2. XML deserialize to typed SAP model using `XmlSerializer`

```csharp
var serializer = new XmlSerializer(typeof(SapMessage));
using var reader = new StringReader(xml);
var sapMessage = (SapMessage?)serializer.Deserialize(reader);
```

3. Throw clear errors when:
   - `data` is missing
   - base64 is invalid
   - content-type is not `application/xml`
   - XML parse fails

## 8. Add Typed Models

Create:

- `Models/Sap/SapMessage.cs` (typed C# model with `[XmlRoot]`, `[XmlElement]`, etc.)
- `Models/Outbound/PimMessage.cs` (typed PIM output model)
- `Models/Results/SapToPimFlowResult.cs` (response payload from this flow)

For now, output mapping can be a placeholder until final mapping arrives next week.
Keep TODO markers clear inside mapping code.

## 9. Local Test Request (PowerShell)

Use a local XML file and send base64:

```powershell
$xmlPath = "C:\temp\sap-message.xml"
$base64 = [Convert]::ToBase64String([System.IO.File]::ReadAllBytes($xmlPath))

$body = @{
  flowKey = "sap-message-to-pim-product"
  input = @{
    data = $base64
    "content-type" = "application/xml"
  }
  metadata = @{
    requestedBy = "intern-local"
    sourceFileName = "sap-message.xml"
  }
} | ConvertTo-Json -Depth 10

Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:7071/api/flows/execute" `
  -ContentType "application/json" `
  -Body $body
```

## 10. Suggested First Unit Tests

Add tests similar to existing `FlowExecutionServiceTests`:

1. Valid base64 XML -> success.
2. Missing `input.data` -> validation error.
3. Invalid base64 -> parse/validation error.
4. Wrong `content-type` -> validation error.
5. XML that misses required SAP fields -> mapping error with clear message.

## 11. Done Checklist

- Function runs locally in Visual Studio.
- New unique PIM flow key is recognized.
- Handler is in `PIM` folder and follows typed pattern.
- Request works with `input.data` (base64 XML) and `input.content-type`.
- XML is deserialized to typed SAP model.
- SAP typed model is mapped to typed PIM model.
- Result is returned in standard response envelope.
- Basic tests pass.

## Optional Note (Architecture)

The current runtime forces blob-reference input only for XML-typed handlers.  
Using a custom input model (`PimBase64Input`) lets this new flow accept inline base64 safely without changing the shared FlowPlatform package.
