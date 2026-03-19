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
  serviceBus: {
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-prd01'
  }
  eventGridPublish: {
    topicEndpointSecretName: 'eventgrid-publisher-topic-endpoint'
    accessKeySecretName: 'eventgrid-publisher-access-key'
  }
}
