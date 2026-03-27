using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-dev-we-lw'
  serviceBus: {
    inboundOrchestrationProfileId: 'movu-wmtord-inbound-calls'
    outboundOrchestrationProfileId: 'bemovu1120-wmtord-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-dev01'
  }
}
