# AppInt-LogisticsWarehousing

Platform for logistics and warehousing integrations. This repository is structured to support multiple functional components.

## Repository Structure

```text
AppInt-LogisticsWarehousing/
├── functions/                                  # Azure Functions for data mapping
├── _variables/                                 # Azure DevOps environment variables
├── docs/                                       # Documentation
└── global.json
```

## Components

### Functions

The Azure Functions implementation provides a reusable .NET 10 mapping platform for generic source-to-target transformations.

**Features:**
- Reference mappings: `xml-to-json-basic`, `json-to-json-basic`, `json-order-to-order-lines`
- Plugin-based architecture for new mappings
- Supports JSON and XML formats
- Reads from/writes to Blob Storage

See [docs/FUNCTIONS.md](docs/FUNCTIONS.md) for detailed documentation including API reference, local development setup, and deployment instructions.

## Quick Start

### Prerequisites

- .NET SDK `10.0.201`
- Azure Functions Core Tools

### Build and Test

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

Access Swagger UI at `http://localhost:7071/api/swagger/ui`

## Future Components

This repository is designed to accommodate additional functional components beyond the current Functions implementation. New capabilities can be added as peer folders to `functions/` with their own documentation in `docs/`.

## Notes

- Deployment assets are prepared but no automatic Azure deployment is executed.
- See individual component documentation for detailed configuration and usage.
