@description('Name of the resource group containing the Service Bus namespace')
param serviceBusResourceGroupName string

@description('Name of the existing Service Bus namespace')
param serviceBusNamespaceName string

@description('Name of the mesh orchestrator topic')
param orchestratorTopicName string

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
output orchestratorSubscriptionName string = orchestratorSubscription.outputs.subscriptionName
