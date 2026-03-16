// servicebus-subscription.bicep — Deploys a subscription + SQL filter rule on a Service Bus topic

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the topic to subscribe to')
param topicName string

@description('Name of the subscription')
param subscriptionName string

@description('SQL filter expression for the default rule')
param sqlFilterExpression string = '1=1'

@description('Optional: forward messages to another topic/queue')
param forwardTo string = ''

@description('Maximum delivery count before dead-lettering')
param maxDeliveryCount int = 10

@description('Lock duration (ISO 8601)')
param lockDuration string = 'PT5M'

// --- [ Existing namespace + topic ] ---
resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusNamespaceName
}

resource topic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' existing = {
  parent: serviceBusNamespace
  name: topicName
}

// --- [ Subscription ] ---
resource subscription 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2022-10-01-preview' = {
  parent: topic
  name: subscriptionName
  properties: {
    deadLetteringOnMessageExpiration: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    lockDuration: lockDuration
    maxDeliveryCount: maxDeliveryCount
    forwardTo: !empty(forwardTo) ? forwardTo : null
  }
}

// --- [ Default rule with SQL filter ] ---
resource defaultRule 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2022-10-01-preview' = {
  parent: subscription
  name: 'default-filter'
  properties: {
    filterType: 'SqlFilter'
    sqlFilter: {
      sqlExpression: sqlFilterExpression
    }
    action: {}
  }
}

output subscriptionName string = subscription.name
output subscriptionId string = subscription.id
