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

resource engineTopic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: 'sbst-mesh-warehousing-engine'
}

output engineTopicName string = engineTopic.name
output orchestratorTopicName string = orchestratorTopic.name
