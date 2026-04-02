// servicebus-mesh.bicep — Wrapper module for Service Bus topics & subscriptions
// Accepts the Service Bus resource group name as a parameter so it can be used
// as the deployment scope (avoiding BCP120 compile-time evaluation errors).

@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the SAP forwarding topic to subscribe to')
param sapForwardTopicName string

@description('Orchestration profile identifier used by outbound engine/send topics')
param outboundOrchestrationProfileId string

@description('Orchestration profile identifier used by the inbound engine subscription')
param inboundOrchestrationProfileId string

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
  }
}

var genericWarehousingTopicName = 'sbst-mesh-warehousing'
var engineTopicName = 'sbst-mesh-warehousing-engine'
var sendMovuTopicName = 'sbst-mesh-warehousing-send'

// --- Subscription on outbound topic ---
module subscriptionServicebusOrchestrator '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_oo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: genericWarehousingTopicName
      subscriptionName: 'orchestrator-servicebus'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'default-filter'
          sqlFilter: '1=1'
        }
      ]
    }
  }
}

// --- Forwarding subscription: SAP topic → mesh outbound topic ---
module subscriptionSapForward '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sf'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: sapForwardTopicName
      subscriptionName: 'forward-to-mesh-warehousing'
      subscriptionforwardTo: 'sbst-mesh-warehousing'
      rules: [
        {
          name: 'default-filter'
          sqlFilter: '1=1'
        }
      ]
    }
  }
  dependsOn: [
    subscriptionServicebusOrchestrator
  ]
}

// --- Engine outbound subscription ---
module subscriptionEngineMovuOutbound '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_emo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineTopicName
      subscriptionName: 'engine-movu-outbound'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'movu-outbound-filter'
          sqlFilter: 'domain = \'bemovu1120\' AND action = \'${outboundOrchestrationProfileId}\' AND service = \'wmtoid01\' AND version = \'1\''
        }
      ]
    }
  }
}

module subscriptionEngineMovuInbound '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_emi'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineTopicName
      subscriptionName: 'engine-movu-inbound'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'movu-inbound-filter'
          sqlFilter: 'domain = \'bemovu1120\' AND action = \'${inboundOrchestrationProfileId}\' AND service = \'wmtoid01\' AND version = \'1\''
        }
      ]
    }
  }
}

module subscriptionSendMovu '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sm'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: sendMovuTopicName
      subscriptionName: 'send-movu'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'send-movu-filter'
          sqlFilter: 'domain = \'bemovu1120\' AND action = \'${outboundOrchestrationProfileId}\' AND service = \'wmtoid01\' AND version = \'1\''
        }
      ]
    }
  }
}

module subscriptionSendIdoc '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_si'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: sendMovuTopicName
      subscriptionName: 'send-idoc'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'send-idoc-filter'
          sqlFilter: 'domain = \'bemovu1120\' AND action = \'${inboundOrchestrationProfileId}\' AND service = \'wmtoid01\' AND version = \'1\''
        }
      ]
    }
  }
}
