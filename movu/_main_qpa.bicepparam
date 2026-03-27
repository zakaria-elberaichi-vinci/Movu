using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-qpa-we-lw'
  serviceBus: {
    inboundOrchestrationProfileId: 'movu-wmtord-inbound-calls'
    outboundOrchestrationProfileId: 'bemovu1120-wmtord-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-qpa01'
  }
}
