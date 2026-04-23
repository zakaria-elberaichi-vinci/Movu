@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusNamespaceName
}

resource engineTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-mesh-warehousing-engine'
}

resource orchestratorTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-mesh-warehousing-orchestrator'
}

output engineTopicName string = engineTopic.name
output orchestratorTopicName string = orchestratorTopic.name
