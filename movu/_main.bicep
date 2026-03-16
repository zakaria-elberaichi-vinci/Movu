// _main.bicep — Movu Integration Mesh: Logic App Standard + Service Bus topics
// Deploys the Movu warehousing orchestration Logic App and required Service Bus artifacts.

param logicAppResources object
param location string = resourceGroup().location

// ============================================================================
// Shared Infrastructure (ACR Catalog v3.0-preview)
// ============================================================================

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.1-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

// ============================================================================
// Storage Account (for Logic App)
// ============================================================================

module storageAccount 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: '${deployment().name}_sa'
  params: {
    name: logicAppResources.storageAccount.name
    location: location
    publicNetworkAccess: 'Enabled'
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
  }
}

// ============================================================================
// Application Insights
// ============================================================================

module appInsights 'br/public:avm/res/insights/component:0.4.1' = {
  name: '${deployment().name}_ai'
  params: {
    name: logicAppResources.appInsights.name
    workspaceResourceId: logicAppResources.appInsights.workspaceId
    kind: 'other'
    applicationType: 'web'
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
    retentionInDays: 90
  }
}

// ============================================================================
// Logic App Standard
// ============================================================================

module logicApp 'la-stdrd/la-standard-movu.bicep' = {
  name: '${deployment().name}_la'
  params: {
    location: location
    resourceInfix: catalog.outputs.infra.naming.infix
    environmentShortName: catalog.outputs.infra.environment
    infraResourceGroupName: catalog.outputs.infra.resourceGroup.legacyName
    keyVaultName: catalog.outputs.keyVault.legacy.name
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.legacy.name
    serviceBusConnectionString: 'sb://${catalog.outputs.serviceBus.name}.servicebus.windows.net/'
    logicAppResources: logicAppResources
  }
  dependsOn: [
    storageAccount
    appInsights
  ]
}

// ============================================================================
// Service Bus Topics — Warehousing Mesh
// ============================================================================

resource existingServiceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: catalog.outputs.serviceBus.name
  scope: resourceGroup(catalog.outputs.serviceBus.resourceGroupName)
}

module topicOutbound 'modules/servicebus-topic.bicep' = {
  name: '${deployment().name}_sbt_outbound'
  scope: resourceGroup(catalog.outputs.serviceBus.resourceGroupName)
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    topicName: 'sbst-mesh-warehousing-outbound'
  }
}

module topicInbound 'modules/servicebus-topic.bicep' = {
  name: '${deployment().name}_sbt_inbound'
  scope: resourceGroup(catalog.outputs.serviceBus.resourceGroupName)
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    topicName: 'sbst-mesh-warehousing-inbound'
  }
}

// --- Subscription on outbound topic → triggers orchestrator-outbound workflow ---
module subscriptionOutboundOrchestrator 'modules/servicebus-subscription.bicep' = {
  name: '${deployment().name}_sub_orch_out'
  scope: resourceGroup(catalog.outputs.serviceBus.resourceGroupName)
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    topicName: 'sbst-mesh-warehousing-outbound'
    subscriptionName: '${logicApp.outputs.logicAppName}-orchestrator-outbound'
    sqlFilterExpression: '1=1'
  }
  dependsOn: [
    topicOutbound
  ]
}

// --- Subscription on inbound topic → triggers orchestrator-inbound workflow ---
module subscriptionInboundOrchestrator 'modules/servicebus-subscription.bicep' = {
  name: '${deployment().name}_sub_orch_in'
  scope: resourceGroup(catalog.outputs.serviceBus.resourceGroupName)
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    topicName: 'sbst-mesh-warehousing-inbound'
    subscriptionName: '${logicApp.outputs.logicAppName}-orchestrator-inbound'
    sqlFilterExpression: '1=1'
  }
  dependsOn: [
    topicInbound
  ]
}

// --- Forwarding subscription: SAP topic → mesh outbound topic ---
// The RCVPRN-based SAP topic that forwards messages to the warehousing mesh.
// TODO: Replace 'RCVPRN_PLACEHOLDER' with the actual RCVPRN value for Movu (e.g., 'BEMOVU1120').
module subscriptionSapForward 'modules/servicebus-subscription.bicep' = {
  name: '${deployment().name}_sub_sap_fwd'
  scope: resourceGroup(catalog.outputs.serviceBus.resourceGroupName)
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    topicName: logicAppResources.serviceBus.sapForwardTopicName
    subscriptionName: 'forward-to-mesh-warehousing-outbound'
    sqlFilterExpression: '1=1'
    forwardTo: 'sbst-mesh-warehousing-outbound'
  }
  dependsOn: [
    topicOutbound
  ]
}

// ============================================================================
// Outputs
// ============================================================================

output logicAppName string = logicApp.outputs.logicAppName
