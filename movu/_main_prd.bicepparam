using '_main.bicep'

param logicAppResources = {
  environment: 'prd'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-prd-ne-lw'
  serviceBus: {
    inboundOrchestrationProfileId: 'movu-wmtord-inbound-calls'
    outboundOrchestrationProfileId: 'bemovu1120-wmtord-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-prd01'
  }
}
