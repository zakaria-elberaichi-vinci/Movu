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
    filter: {
      domain: 'movu'
      action: 'outbound'
      service: 'wmtoid01'
      version: '1.0'
    }
  }
  movuOutboundCancel: {
    subscriptionName: 'movu-engine-outbound-cancel'
    filter: {
      domain: 'movu'
      action: 'outbound'
      service: 'wmcaid01'
      version: '1.0'
    }
  }
  movuOutboundWmmbid02: {
    subscriptionName: 'movu-engine-outbound-wmmbid02'
    filter: {
      domain: 'movu'
      action: 'outbound'
      service: 'wmmbid02'
      version: '1.0'
    }
  }
  movuOutboundZsaldi: {
    subscriptionName: 'movu-engine-outbound-zsaldi'
    filter: {
      domain: 'movu'
      action: 'outbound'
      service: 'zsaldi01'
      version: '1.0'
    }
  }
  movuInbound: {
    subscriptionName: 'movu-engine-inbound'
    filter: {
      domain: 'movu'
      action: 'inbound'
      service: 'wmtoco'
      version: '1.0'
    }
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
          name: 'movu-engine-order-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.movuOutbound.filter.domain}\' AND action = \'${serviceBusRoutes.movuOutbound.filter.action}\' AND service = \'${serviceBusRoutes.movuOutbound.filter.service}\' AND version = \'${serviceBusRoutes.movuOutbound.filter.version}\''
        }
        {
          name: 'movu-engine-cancel-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.movuOutboundCancel.filter.domain}\' AND action = \'${serviceBusRoutes.movuOutboundCancel.filter.action}\' AND service = \'${serviceBusRoutes.movuOutboundCancel.filter.service}\' AND version = \'${serviceBusRoutes.movuOutboundCancel.filter.version}\''
        }
        {
          name: 'movu-engine-wmmbxy-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.movuOutboundWmmbid02.filter.domain}\' AND action = \'${serviceBusRoutes.movuOutboundWmmbid02.filter.action}\' AND service = \'${serviceBusRoutes.movuOutboundWmmbid02.filter.service}\' AND version = \'${serviceBusRoutes.movuOutboundWmmbid02.filter.version}\''
        }
        {
          name: 'movu-engine-zsaldi-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.movuOutboundZsaldi.filter.domain}\' AND action = \'${serviceBusRoutes.movuOutboundZsaldi.filter.action}\' AND service = \'${serviceBusRoutes.movuOutboundZsaldi.filter.service}\' AND version = \'${serviceBusRoutes.movuOutboundZsaldi.filter.version}\''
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
          name: 'movu-engine-inbound-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.movuInbound.filter.domain}\' AND action = \'${serviceBusRoutes.movuInbound.filter.action}\' AND service = \'${serviceBusRoutes.movuInbound.filter.service}\' AND version = \'${serviceBusRoutes.movuInbound.filter.version}\''
        }
      ]
    }
  }
}

output movuEngineInboundSubscriptionName string = movuEngineInboundSubscription.outputs.subscriptionName
output movuEngineOutboundSubscriptionName string = movuEngineOutboundSubscription.outputs.subscriptionName
output orchestratorSubscriptionName string = orchestratorSubscription.outputs.subscriptionName
