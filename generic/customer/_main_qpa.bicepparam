using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  customer: {
    name: 'customer'
    displayName: 'Customer'
    businessFlow: 'customer'
  }
  resourceGroup: 'rg-appint-qpa-we-lw'
  apim: {
    subscriptionKey: 'replace-me'
  }
  serviceBus: {
    inboundOrchestrationProfileId: 'customer-wmtord-inbound-calls'
    outboundOrchestrationProfileId: 'customer-wmtord-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-customer-qpa01'
    filter: {
      domain: 'customer'
      action: 'receiveidoc'
      service: 'wmtord'
      version: '1'
    }
  }
}
