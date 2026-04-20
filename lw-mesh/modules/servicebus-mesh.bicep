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

@description('Name of the Movu outbound subscription')
param movuEngineOutboundSubscriptionName string

@description('Name of the Movu inbound subscription')
param movuEngineInboundSubscriptionName string

@description('Name of the SAP inbound subscription')
param sapEngineInboundSubscriptionName string

@description('Name of the SAP outbound subscription')
param sapEngineOutboundSubscriptionName string

@description('Routing configuration for all engine subscriptions')
param serviceBusRoutes object

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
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
      subscriptionName: movuEngineOutboundSubscriptionName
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
      subscriptionName: movuEngineInboundSubscriptionName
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
      subscriptionName: sapEngineInboundSubscriptionName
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
      subscriptionName: sapEngineOutboundSubscriptionName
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
