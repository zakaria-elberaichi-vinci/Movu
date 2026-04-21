param ServiceBus object
param SbSubscription object

resource existing_infra_servicebus 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: ServiceBus.information.name
}

resource servicebus_namespace_topic 'Microsoft.ServiceBus/namespaces/topics@2022-10-01-preview' existing = {
  parent: existing_infra_servicebus
  name: SbSubscription.topicName
}

resource subscription_create 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2022-10-01-preview' = {
  parent: servicebus_namespace_topic
  name: SbSubscription.subscriptionName
  properties: {
    deadLetteringOnMessageExpiration: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    lockDuration: 'PT5M'
    maxDeliveryCount: 10
    forwardTo: !empty(SbSubscription.?subscriptionforwardTo)
      ? SbSubscription.?subscriptionforwardTo
      : (!empty(SbSubscription.?subscriptionforwardTo) ? SbSubscription.?subscriptionforwardTo : null)
  }
}

resource subscription_rule 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2022-10-01-preview' = [
  for rule in SbSubscription.rules: {
    parent: subscription_create
    name: rule.name
    properties: {
      filterType: 'SqlFilter'
      sqlFilter: {
        sqlExpression: rule.sqlFilter
      }
      action: {}
    }
  }
]

output subscriptionName string = subscription_create.name
