using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  customer: {
    name: 'mecalux'
    displayName: 'Mecalux'
    businessFlow: 'mecalux'
  }
  resourceGroup: 'rg-appint-dev-we-lw'
  apim: {
    subscriptionKey: 'e14c0251e576478b91b93ccea2f6cf1f'
  }
  serviceBus: {
    sapForwardTopicName: 'sbst-pubsub-app-integration-mecalux-dev01'
    filter: {
      domain: 'mecalux'
      action: 'receiveidoc'
      service: 'wmtoid01'
      version: '1'
    }
  }
}
