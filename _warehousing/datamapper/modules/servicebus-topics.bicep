@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusNamespaceName
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
}

resource engineTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-mesh-warehousing-engine'
}

resource sendTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-mesh-warehousing-send'
}

output engineTopicName string = engineTopic.name
output sendTopicName string = sendTopic.name
