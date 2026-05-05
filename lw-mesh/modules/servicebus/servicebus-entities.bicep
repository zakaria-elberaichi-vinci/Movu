@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Environment (dev / qpa / prd)')
param environment string

resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusNamespaceName
}

resource movuTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-pubsub-app-integration-bemovu1120-${environment}01'
}

resource orchestratorTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-mesh-warehousing'
}

resource movuEngineInboundQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'movu-engine-inbound'
}

resource movuEngineOutboundQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'movu-engine-outbound'
}

resource sapEngineOutboundQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'lw-sap-engine-outbound'
}

output orchestratorTopicName string = orchestratorTopic.name
output movuEngineInboundQueueName string = movuEngineInboundQueue.name
output movuEngineOutboundQueueName string = movuEngineOutboundQueue.name
output sapEngineOutboundQueueName string = sapEngineOutboundQueue.name
