using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  nameSuffix: 'movu'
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
  serviceBus: {
    resourceGroupName: 'rg-app-integration-dev-infra'
    namespaceName: 'sbs-app-integration-dev01'
    orchestrationProfileId: 'bemovu1120-wmtoid01-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-dev01'
  }
  rawStorage: {
    accountName: 'staappintegrationdev01'
    resourceGroupName: 'rg-app-integration-dev-infra'
    notificationContainerName: 'movu-inbound-notifications'
    orderContainerName: 'movu-inbound-orders'
  }
}
