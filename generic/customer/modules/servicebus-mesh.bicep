// servicebus-mesh.bicep - Customer-specific Service Bus topics and subscriptions

@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the SAP forwarding topic to subscribe to')
param sapForwardTopicName string

@description('Customer-specific topic and subscription names')
param serviceBusNames object

@description('Customer-specific Service Bus filter values')
param messageFilter object

@description('Orchestration profile identifier used after the inbound orchestrator')
param inboundOrchestrationProfileId string

@description('Orchestration profile identifier used after the orchestrator')
param outboundOrchestrationProfileId string

var serviceBusSettings = {
  information: {
    name: serviceBusNamespaceName
    resourceGroup: serviceBusResourceGroupName
  }
}

module subscriptionOutboundOrchestrator '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_oo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: 'sbst-mesh-warehousing'
      subscriptionName: serviceBusNames.orchestratorSubscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: '${messageFilter.domain}-orchestrator-filter'
          sqlFilter: 'domain = \'${messageFilter.domain}\' AND action = \'${messageFilter.action}\' AND service = \'${messageFilter.service}\' AND version = \'${messageFilter.version}\''
        }
      ]
    }
  }
}

module subscriptionSapForward '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_sf'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: sapForwardTopicName
      subscriptionName: 'forward-${messageFilter.domain}-to-mesh-warehousing'
      subscriptionforwardTo: 'sbst-mesh-warehousing'
      rules: [
        {
          name: '${messageFilter.domain}-forward-filter'
          sqlFilter: 'domain = \'${messageFilter.domain}\' AND action = \'${messageFilter.action}\' AND service = \'${messageFilter.service}\' AND version = \'${messageFilter.version}\''
        }
      ]
    }
  }
  dependsOn: [
    subscriptionOutboundOrchestrator
  ]
}

module subscriptionEngineOutbound '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_eo'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: serviceBusNames.engineOutboundTopicName
      subscriptionName: serviceBusNames.engineOutboundSubscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: '${messageFilter.domain}-engine-outbound-filter'
          sqlFilter: 'domain = \'${messageFilter.domain}\' AND action = \'${outboundOrchestrationProfileId}\' AND service = \'${messageFilter.service}\' AND version = \'${messageFilter.version}\''
        }
      ]
    }
  }
}

module subscriptionEngineInbound '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_ei'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: serviceBusNames.engineOutboundTopicName
      subscriptionName: serviceBusNames.engineInboundSubscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: '${messageFilter.domain}-engine-inbound-filter'
          sqlFilter: 'domain = \'${messageFilter.domain}\' AND action = \'${inboundOrchestrationProfileId}\' AND service = \'${messageFilter.service}\' AND version = \'${messageFilter.version}\''
        }
      ]
    }
  }
}

module subscriptionSendOutbound '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_so'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: serviceBusNames.sendTopicName
      subscriptionName: serviceBusNames.sendSubscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: '${messageFilter.domain}-send-outbound-filter'
          sqlFilter: 'domain = \'${messageFilter.domain}\' AND action = \'${outboundOrchestrationProfileId}\' AND service = \'${messageFilter.service}\' AND version = \'${messageFilter.version}\''
        }
      ]
    }
  }
}

module subscriptionSendInbound '../../_modules/subscriptions-existing-topic.bicep' = {
  name: '${deployment().name}_sub_si'
  scope: resourceGroup('${subscription().subscriptionId}', serviceBusResourceGroupName)
  params: {
    ServiceBus: serviceBusSettings
    SbSubscription: {
      topicName: serviceBusNames.sendTopicName
      subscriptionName: serviceBusNames.sendInboundSubscriptionName
      subscriptionforwardTo: ''
      rules: [
        {
          name: '${messageFilter.domain}-send-inbound-filter'
          sqlFilter: 'domain = \'${messageFilter.domain}\' AND action = \'${inboundOrchestrationProfileId}\' AND service = \'${messageFilter.service}\' AND version = \'${messageFilter.version}\''
        }
      ]
    }
  }
}
