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
  serviceBus: {
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-qpa01'
  }
  eventGridPublish: {
    topicEndpointSecretName: 'eventgrid-publisher-topic-endpoint'
    accessKeySecretName: 'eventgrid-publisher-access-key'
  }
}
