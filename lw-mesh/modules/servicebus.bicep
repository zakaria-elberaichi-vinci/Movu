param serviceBusResourceGroupName string
param serviceBusNamespaceName string
param environment string
param sapForwardTopicName string

module serviceBusTopics 'servicebus/servicebus-entities.bicep' = {
  name: '${deployment().name}_sbt'
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    environment: environment
  }
}

module serviceBusSubscriptions 'servicebus/servicebus-subs.bicep' = {
  name: '${deployment().name}_sbs'
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    serviceBusResourceGroupName: serviceBusResourceGroupName
    orchestratorTopicName: serviceBusTopics.outputs.orchestratorTopicName
    sapForwardTopicName: sapForwardTopicName
  }
}

output orchestratorTopicName string = serviceBusTopics.outputs.orchestratorTopicName
output orchestratorSubscriptionName string = serviceBusSubscriptions.outputs.orchestratorSubscriptionName
output movuEngineInboundQueueName string = serviceBusTopics.outputs.movuEngineInboundQueueName
output movuEngineOutboundQueueName string = serviceBusTopics.outputs.movuEngineOutboundQueueName
output sapEngineOutboundQueueName string = serviceBusTopics.outputs.sapEngineOutboundQueueName
