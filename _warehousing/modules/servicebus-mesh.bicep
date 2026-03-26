@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

module serviceBusTopics 'servicebus-topics.bicep' = {
  name: '${deployment().name}_topics'
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
  }
}

output engineTopicName string = serviceBusTopics.outputs.engineTopicName
output sendTopicName string = serviceBusTopics.outputs.sendTopicName
