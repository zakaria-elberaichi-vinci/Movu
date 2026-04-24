@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the mesh orchestrator topic')
param orchestratorTopicName string

@description('Name of the mesh engine topic')
param engineTopicName string

@description('Name of the SAP forward topic')
param sapForwardTopicName string

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
  }
}

var serviceBusRoutes = {
  orchestrator: {
    subscriptionName: 'orchestrator'
  }
  movuOutbound: {
    subscriptionName: 'movu-engine-outbound'
    targetEngine: 'movu-engine-outbound'
  }
  movuInbound: {
    subscriptionName: 'movu-engine-inbound'
    targetEngine: 'movu-engine-inbound'
  }
}

module orchestratorSubscription '../../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_orchestrator'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: orchestratorTopicName
      subscriptionName: serviceBusRoutes.orchestrator.subscriptionName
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

// --- Forwarding subscription: SAP BEMOVU1120 topic → mesh warehousing topic ---
module subscriptionSapForward '../../../_modules/subscriptions-existing-topic.bicep' = {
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
    orchestratorSubscription
  ]
}

module movuEngineOutboundSubscription '../../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_movu_out'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineTopicName
      subscriptionName: serviceBusRoutes.movuOutbound.subscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'movu-engine-outbound-target-filter'
          sqlFilter: 'targetEngine = \'${serviceBusRoutes.movuOutbound.targetEngine}\''
        }
      ]
    }
  }
}

module movuEngineInboundSubscription '../../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_movu_in'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineTopicName
      subscriptionName: serviceBusRoutes.movuInbound.subscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'movu-engine-inbound-target-filter'
          sqlFilter: 'targetEngine = \'${serviceBusRoutes.movuInbound.targetEngine}\''
        }
      ]
    }
  }
}

output movuEngineInboundSubscriptionName string = movuEngineInboundSubscription.outputs.subscriptionName
output movuEngineOutboundSubscriptionName string = movuEngineOutboundSubscription.outputs.subscriptionName
output orchestratorSubscriptionName string = orchestratorSubscription.outputs.subscriptionName
