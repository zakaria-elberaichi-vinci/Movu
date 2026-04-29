using AppInt.Common.FlowPlatform.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .AddCommonFlowPlatform()
    .Build();

host.Run();
