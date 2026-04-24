using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  nameSuffix: 'lw-mesh'
  displayName: 'LW Mesh'
  businessFlow: 'lw-mesh'
  resourceGroup: 'rg-appint-dev-we-lw'
  serviceBus: {
    messageVersion: '1.0'
    orchestrator: {
      subscriptionName: 'orchestrator-servicebus'
      sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-dev01'
    }
  }
}
