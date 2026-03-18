// servicebus-mesh.bicep — Wrapper module for Service Bus topics & subscriptions
// Accepts the Service Bus resource group name as a parameter so it can be used
// as the deployment scope (avoiding BCP120 compile-time evaluation errors).

@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the Logic App (used to construct subscription names)')
param logicAppName string

@description('Name of the SAP forwarding topic to subscribe to')
param sapForwardTopicName string

var serviceBusInfo = {
  information: {
    name: serviceBusNamespaceName
  }
}

// ============================================================================
// Topics (must be created first with properties for new topics)
// ============================================================================

module topicOutbound 'servicebus-topic.bicep' = {
  name: '${deployment().name}_sbt_out'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    topicName: 'sbst-mesh-warehousing-outbound'
  }
}

module topicInbound 'servicebus-topic.bicep' = {
  name: '${deployment().name}_sbt_in'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    topicName: 'sbst-mesh-warehousing-inbound'
  }
}

// ============================================================================
// Subscriptions (using _modules/subscriptions.bicep)
// ============================================================================

module subscriptionOutboundOrchestrator '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_oo'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusInfo
    SbSubscription: {
      topicName: 'sbst-mesh-warehousing-outbound'
      subscriptionName: '${logicAppName}-orchestrator-outbound'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'default-filter'
          sqlFilter: '1=1'
        }
      ]
    }
  }
  dependsOn: [
    topicOutbound
  ]
}

module subscriptionInboundOrchestrator '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_oi'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusInfo
    SbSubscription: {
      topicName: 'sbst-mesh-warehousing-inbound'
      subscriptionName: '${logicAppName}-orchestrator-inbound'
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'default-filter'
          sqlFilter: '1=1'
        }
      ]
    }
  }
  dependsOn: [
    topicInbound
  ]
}

module subscriptionSapForward '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_sf'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusInfo
    SbSubscription: {
      topicName: sapForwardTopicName
      subscriptionName: 'forward-to-mesh-warehousing-outbound'
      subscriptionforwardTo: 'sbst-mesh-warehousing-outbound'
      rules: [
        {
          name: 'default-filter'
          sqlFilter: '1=1'
        }
      ]
    }
  }
  dependsOn: [
    topicOutbound
  ]
}
