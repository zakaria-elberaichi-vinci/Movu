using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  customer: {
    name: 'mecalux'
    displayName: 'Mecalux'
    businessFlow: 'mecalux'
  }
  resourceGroup: 'rg-appint-qpa-we-lw-common'
  logAnalytics: {
    workspaceName: 'log-appint-qpa-we'
    resourceGroupName: 'rg-appint-qpa-we-infra'
  }
  cosmosLogicApp: {
    name: 'la-appint-qpa-we-standard-mesh-shared'
    resourceGroupName: 'rg-appint-qpa-we-common'
  }
  mappingFunction: {
    appName: 'func-appint-qpa-we-logisticswarehousing01'
    resourceGroupName: 'rg-appint-qpa-we-lw-common'
    route: 'mappings/execute'
  }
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
