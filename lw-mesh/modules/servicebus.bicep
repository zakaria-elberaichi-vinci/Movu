param serviceBusResourceGroupName string
param serviceBusNamespaceName string
param environment string
param sapForwardTopicName string

module serviceBusTopics 'servicebus/servicebus-topics.bicep' = {
  name: '${deployment().name}_sbt'
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    environment: environment
  }
}

module serviceBusSubscriptions 'servicebus/servicebus-mesh.bicep' = {
  name: '${deployment().name}_sbs'
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    serviceBusResourceGroupName: serviceBusResourceGroupName
    engineTopicName: serviceBusTopics.outputs.engineTopicName
    orchestratorTopicName: serviceBusTopics.outputs.orchestratorTopicName
    sapForwardTopicName: sapForwardTopicName
  }
}

output engineTopicName string = serviceBusTopics.outputs.engineTopicName
output orchestratorTopicName string = serviceBusTopics.outputs.orchestratorTopicName
output orchestratorSubscriptionName string = serviceBusSubscriptions.outputs.orchestratorSubscriptionName
output movuEngineInboundSubscriptionName string = serviceBusSubscriptions.outputs.movuEngineInboundSubscriptionName
output movuEngineOutboundSubscriptionName string = serviceBusSubscriptions.outputs.movuEngineOutboundSubscriptionName
