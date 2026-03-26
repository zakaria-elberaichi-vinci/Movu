// servicebus-mesh.bicep — Wrapper module for Service Bus topics & subscriptions
// Accepts the Service Bus resource group name as a parameter so it can be used
// as the deployment scope (avoiding BCP120 compile-time evaluation errors).

@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the SAP forwarding topic to subscribe to')
param sapForwardTopicName string

@description('Orchestration profile identifier used for the shared engine/send topics')
param orchestrationProfileId string

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
  }
}

var inboundTopicName = 'sbst-mesh-warehousing-inbound'
var engineOutboundTopicName = 'sbst-mesh-warehousing-engine'
var sendMovuTopicName = 'sbst-mesh-warehousing-send'
var engineInboundTopicName = 'sbst-mesh-warehousing-engine-inbound'

// --- Subscription on outbound topic ---
module subscriptionOutboundOrchestrator '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_oo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: 'sbst-mesh-warehousing'
      subscriptionName: 'orchestrator'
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

module subscriptionInboundOrchestrator '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_oi'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: inboundTopicName
      subscriptionName: 'orchestrator-inbound'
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
    subscriptionOutboundOrchestrator
  ]
}

// --- Engine outbound subscription ---
module subscriptionEngineMovuOutbound '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_emo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineOutboundTopicName
      subscriptionName: 'engine-movu-outbound'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'movu-outbound-filter'
          sqlFilter: 'domain = \'bemovu1120\' AND action = \'receiveidoc\' AND service = \'wmtoid01\' AND version = \'1\''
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
      topicName: engineInboundTopicName
      subscriptionName: 'engine-movu-inbound'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'movu-inbound-filter'
          sqlFilter: 'domain = \'movu\' AND action = \'inbound\' AND service = \'wmtord\' AND version = \'1\''
        }
      ]
    }
  }
}

module subscriptionEngineByOrchestrationProfile '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_eop'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineOutboundTopicName
      subscriptionName: orchestrationProfileId
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'orchestration-profile-filter'
          sqlFilter: 'orchestrationProfileId = \'${orchestrationProfileId}\''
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
          sqlFilter: 'domain = \'bemovu1120\' AND action = \'receiveidoc\' AND service = \'wmtoid01\' AND version = \'1\''
        }
      ]
    }
  }
}

module subscriptionSendByOrchestrationProfile '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sop'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: sendMovuTopicName
      subscriptionName: orchestrationProfileId
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'orchestration-profile-filter'
          sqlFilter: 'orchestrationProfileId = \'${orchestrationProfileId}\''
        }
      ]
    }
  }
}
