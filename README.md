# AppInt-LogisticsWarehousing

Azure Functions-based integration platform for executing registered logistics and warehousing flows.

## Repository Layout

```text
AppInt-LogisticsWarehousing/
├── functions/   # Azure Functions solution, flow handlers and tests
├── shared-code/ # Shared NuGet source (AppInt.LogisticsWarehousing.FlowPlatform)
├── docs/        # Human-facing function and platform documentation
└── _variables/  # Azure DevOps environment variables
```

## Functions

The Functions solution hosts a thin HTTP entrypoint and a shared execution runtime for flow handlers.

Current flow keys:
- `movu-id-order-lines`
- `movu-cancel-order-line`
- `movu-update-handlingunit-storageprofile`
- `movu-handlingunits-zsaldi`
- `movu-wmtoco-to-sap-wmtoco`

## Quick Start

### Prerequisites

- .NET SDK `10.0.201`
- Azure Functions Core Tools

### Build and Test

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

Open the Swagger UI at `http://localhost:7071/api/swagger/ui`.

## Documentation

Detailed request/response examples and local execution notes live in [docs/FUNCTIONS.md](docs/FUNCTIONS.md).
Current runtime/setup context (NuGet flow-platform + handler typing status) lives in [docs/FLOW_PLATFORM_CONTEXT.md](docs/FLOW_PLATFORM_CONTEXT.md).

## Notes

- The repository is structured for flow execution, not a separate legacy executor.
- Deployment assets are present, but no deployment is performed automatically from this repo.
