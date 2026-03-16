// servicebus-topic.bicep — Deploys a Service Bus topic into an existing namespace

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the topic to create')
param topicName string

@description('Maximum size of the topic in MB')
param maxSizeInMegabytes int = 1024

@description('Default message time to live (ISO 8601)')
param defaultMessageTimeToLive string = 'P14D'

// --- [ Existing namespace ] ---
resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusNamespaceName
}

// --- [ Topic ] ---
resource topic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: topicName
  properties: {
    maxSizeInMegabytes: maxSizeInMegabytes
    defaultMessageTimeToLive: defaultMessageTimeToLive
    enableBatchedOperations: true
    supportOrdering: true
  }
}

output topicName string = topic.name
output topicId string = topic.id
