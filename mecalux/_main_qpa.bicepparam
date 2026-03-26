using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  customer: {
    name: 'mecalux'
    displayName: 'Mecalux'
    businessFlow: 'mecalux'
  }
  resourceGroup: 'rg-appint-qpa-we-lw'
  apim: {
    subscriptionKey: 'e14c0251e576478b91b93ccea2f6cf1f'
  }
  serviceBus: {
    sapForwardTopicName: 'sbst-pubsub-app-integration-mecalux-qpa01'
    filter: {
      domain: 'mecalux'
      action: 'receiveidoc'
      service: 'wmtoid01'
      version: '1'
    }
  }
}
