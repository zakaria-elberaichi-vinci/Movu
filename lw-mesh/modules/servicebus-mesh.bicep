@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the SAP forwarding topic to subscribe to')
param sapForwardTopicName string

@description('Name of the mesh orchestrator topic')
param orchestratorTopicName string

@description('Name of the orchestrator subscription')
param orchestratorSubscriptionName string

@description('Name of the mesh engine topic')
param engineTopicName string

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
  }
}

var serviceBusRoutes = {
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
  movuOutboundWmmbxy: {
    subscriptionName: 'movu-engine-outbound-wmmbxy'
    filter: {
      domain: 'movu'
      action: 'outbound'
      service: 'wmmbxy'
      version: '1.0'
    }
  }
  movuOutboundZsaldi: {
    subscriptionName: 'movu-engine-outbound-zsaldi'
    filter: {
      domain: 'movu'
      action: 'outbound'
      service: 'zsaldi'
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
  sapInbound: {
    subscriptionName: 'sap-engine-inbound'
    filter: {
      domain: 'sap'
      action: 'inbound'
      service: 'wmtoco'
      version: '1.0'
    }
  }
  sapOutbound: {
    subscriptionName: 'sap-engine-outbound'
    filter: {
      domain: 'sap'
      action: 'outbound'
      service: 'wmtord'
      version: '1.0'
    }
  }
}

module orchestratorSubscription '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_orchestrator'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: orchestratorTopicName
      subscriptionName: orchestratorSubscriptionName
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

module sapForwardSubscription '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sapforward'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: sapForwardTopicName
      subscriptionName: 'forward-to-mesh-warehousing'
      subscriptionforwardTo: orchestratorTopicName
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

module movuEngineOutboundSubscription '../../_modules/subscriptions-existing-topic.bicep' = {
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
          sqlFilter: 'domain = \'${serviceBusRoutes.movuOutboundWmmbxy.filter.domain}\' AND action = \'${serviceBusRoutes.movuOutboundWmmbxy.filter.action}\' AND service = \'${serviceBusRoutes.movuOutboundWmmbxy.filter.service}\' AND version = \'${serviceBusRoutes.movuOutboundWmmbxy.filter.version}\''
        }
        {
          name: 'movu-engine-zsaldi-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.movuOutboundZsaldi.filter.domain}\' AND action = \'${serviceBusRoutes.movuOutboundZsaldi.filter.action}\' AND service = \'${serviceBusRoutes.movuOutboundZsaldi.filter.service}\' AND version = \'${serviceBusRoutes.movuOutboundZsaldi.filter.version}\''
        }
      ]
    }
  }
}

module movuEngineInboundSubscription '../../_modules/subscriptions-existing-topic.bicep' = {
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

module sapEngineInboundSubscription '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sap_in'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineTopicName
      subscriptionName: serviceBusRoutes.sapInbound.subscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'sap-engine-inbound-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.sapInbound.filter.domain}\' AND action = \'${serviceBusRoutes.sapInbound.filter.action}\' AND service = \'${serviceBusRoutes.sapInbound.filter.service}\' AND version = \'${serviceBusRoutes.sapInbound.filter.version}\''
        }
      ]
    }
  }
}

module sapEngineOutboundSubscription '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sap_out'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: engineTopicName
      subscriptionName: serviceBusRoutes.sapOutbound.subscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: 'sap-engine-outbound-filter'
          sqlFilter: 'domain = \'${serviceBusRoutes.sapOutbound.filter.domain}\' AND action = \'${serviceBusRoutes.sapOutbound.filter.action}\' AND service = \'${serviceBusRoutes.sapOutbound.filter.service}\' AND version = \'${serviceBusRoutes.sapOutbound.filter.version}\''
        }
      ]
    }
  }
}

output sapEngineInboundSubscriptionName string = sapEngineInboundSubscription.outputs.subscriptionName
output sapEngineOutboundSubscriptionName string = sapEngineOutboundSubscription.outputs.subscriptionName
output movuEngineInboundSubscriptionName string = movuEngineInboundSubscription.outputs.subscriptionName
output movuEngineOutboundSubscriptionName string = movuEngineOutboundSubscription.outputs.subscriptionName
output orchestratorSubscriptionName string = orchestratorSubscription.outputs.subscriptionName
