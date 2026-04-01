using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-dev-we-lw'
  serviceBus: {
    inboundOrchestrationProfileId: 'bemovu1120-wmtoid01-inbound-calls'
    outboundOrchestrationProfileId: 'bemovu1120-wmtoid01-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-dev01'
  }
}
