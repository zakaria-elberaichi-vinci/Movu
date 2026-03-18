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

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
  }
}

// --- Subscription on outbound topic ---
module subscriptionOutboundOrchestrator '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_oo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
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
}

// --- Subscription on inbound topic ---
module subscriptionInboundOrchestrator '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_oi'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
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
}

// --- Forwarding subscription: SAP topic → mesh outbound topic ---
module subscriptionSapForward '../../_modules/subscriptions.bicep' = {
  name: '${deployment().name}_sub_sf'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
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
    subscriptionOutboundOrchestrator
  ]
}
