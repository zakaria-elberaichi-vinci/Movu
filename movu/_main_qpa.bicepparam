using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  nameSuffix: 'movu'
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
  serviceBus: {
    resourceGroupName: 'rg-app-integration-qpa-infra'
    namespaceName: 'sbs-app-integration-qpa01'
    orchestrationProfileId: 'bemovu1120-wmtoid01-receiveidoc-calls'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-qpa01'
  }
  rawStorage: {
    accountName: 'staappintegrationqpa01'
    resourceGroupName: 'rg-app-integration-qpa-infra'
    notificationContainerName: 'movu-inbound-notifications'
    orderContainerName: 'movu-inbound-orders'
  }
}
