using AppInt.LogisticsWarehousing.FlowPlatform.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .AddLogisticsWarehousingFlowPlatform()
    .Build();

host.Run();
