# AppInt.LogisticsWarehousing.FlowPlatform

Shared runtime package for Logistics Warehousing flow execution in Azure Functions (isolated worker).

## Consumer setup

1. Add package reference to `AppInt.LogisticsWarehousing.FlowPlatform`.
2. Keep the Function App entrypoint minimal:

```csharp
using AppInt.LogisticsWarehousing.FlowPlatform.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .AddLogisticsWarehousingFlowPlatform()
    .Build();

host.Run();
```

The extension method wires:
- middleware and correlation/error handling
- `ExecuteFlowFunction`
- OpenAPI/Swagger
- flow runtime services
- automatic registration of discovered `IFlowExecutionHandler` implementations

## Publishing

Azure DevOps pipeline: `shared-code/.azuredevops/pipelines/publish-flow-platform-package.yml`

- default version bump: `patch` (e.g. `1.0.4 -> 1.0.5`)
- manual alternatives: `minor` and `major`

## Using The Feed In This Repo

`functions/src/AppInt.LogisticsWarehousing/Directory.Build.props` controls local-vs-feed usage:

- `UseFlowPlatformNuget=false` (default): use local `ProjectReference`
- `UseFlowPlatformNuget=true`: use `AppInt.LogisticsWarehousing.FlowPlatform` from NuGet feed
