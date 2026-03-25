using '_main.bicep'

param logicAppResources = {
  environment: 'prd'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-prd-ne-lw-common'
  logAnalytics: {
    workspaceName: 'log-appint-prd-ne'
    resourceGroupName: 'rg-appint-prd-ne-infra'
  }
  cosmosLogicApp: {
    name: 'la-appint-prd-ne-standard-mesh-shared'
    resourceGroupName: 'rg-appint-prd-ne-common'
  }
  mappingFunction: {
    appName: 'func-appint-prd-ne-logisticswarehousing01'
    resourceGroupName: 'rg-appint-prd-ne-lw-common'
    route: 'mappings/execute'
  }
  apim: {
    subscriptionKey: 'e14c0251e576478b91b93ccea2f6cf1f'
  }
  serviceBus: {
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-prd01'
  }
}
