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
  serviceBus: {
    resourceGroupName: 'rg-app-integration-prd-infra'
    namespaceName: 'sbs-app-integration-prd01'
    orchestrationProfileId: 'bemovu1120-wmtoid01-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-prd01'
  }
  rawStorage: {
    accountName: 'staappintegrationprd01'
    resourceGroupName: 'rg-app-integration-prd-infra'
    notificationContainerName: 'movu-inbound-notifications'
    orderContainerName: 'movu-inbound-orders'
  }
}
