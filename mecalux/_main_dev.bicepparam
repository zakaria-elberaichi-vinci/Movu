using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  customer: {
    name: 'mecalux'
    displayName: 'Mecalux'
    businessFlow: 'mecalux'
  }
  resourceGroup: 'rg-appint-dev-we-lw-common'
  logAnalytics: {
    workspaceName: 'log-appint-dev-we'
    resourceGroupName: 'rg-appint-dev-we-infra'
  }
  cosmosLogicApp: {
    name: 'la-appint-dev-we-standard-mesh-shared'
    resourceGroupName: 'rg-appint-dev-we-common'
  }
  mappingFunction: {
    appName: 'func-appint-dev-we-logisticswarehousing01'
    resourceGroupName: 'rg-appint-dev-we-lw-common'
    route: 'mappings/execute'
  }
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
