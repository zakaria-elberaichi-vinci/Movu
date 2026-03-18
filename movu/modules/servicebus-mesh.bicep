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

// ============================================================================
// Topics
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
// Subscriptions
// ============================================================================

// --- Subscription on outbound topic → triggers orchestrator-outbound workflow ---
module subscriptionOutboundOrchestrator 'servicebus-subscription.bicep' = {
  name: '${deployment().name}_sub_oo'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    topicName: 'sbst-mesh-warehousing-outbound'
    subscriptionName: '${logicAppName}-orchestrator-outbound'
    sqlFilterExpression: '1=1'
  }
  dependsOn: [
    topicOutbound
  ]
}

// --- Subscription on inbound topic → triggers orchestrator-inbound workflow ---
module subscriptionInboundOrchestrator 'servicebus-subscription.bicep' = {
  name: '${deployment().name}_sub_oi'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    topicName: 'sbst-mesh-warehousing-inbound'
    subscriptionName: '${logicAppName}-orchestrator-inbound'
    sqlFilterExpression: '1=1'
  }
  dependsOn: [
    topicInbound
  ]
}

// --- Forwarding subscription: SAP topic → mesh outbound topic ---
module subscriptionSapForward 'servicebus-subscription.bicep' = {
  name: '${deployment().name}_sub_sf'
  scope: resourceGroup(serviceBusResourceGroupName)
  params: {
    serviceBusNamespaceName: serviceBusNamespaceName
    topicName: sapForwardTopicName
    subscriptionName: 'forward-to-mesh-warehousing-outbound'
    sqlFilterExpression: '1=1'
    forwardTo: 'sbst-mesh-warehousing-outbound'
  }
  dependsOn: [
    topicOutbound
  ]
}
