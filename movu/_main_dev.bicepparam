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
  serviceBus: {
    sapForwardTopicName: 'sbst-pubsub-app-integration-BEMOVU1120-dev01'
  }
  eventGridPublish: {
    topicEndpointSecretName: 'eventgrid-publisher-topic-endpoint'
    accessKeySecretName: 'eventgrid-publisher-access-key'
  }
}
