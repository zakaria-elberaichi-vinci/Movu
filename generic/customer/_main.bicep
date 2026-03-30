// _main.bicep - Customer warehousing integration mesh
// Deploys the customer-specific Logic App Standard and required Service Bus artifacts.

param logicAppResources object
param location string = resourceGroup().location

var customerName = toLower(logicAppResources.customer.name)
var customerDisplayName = logicAppResources.customer.displayName
var customerBusinessFlow = logicAppResources.customer.businessFlow

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.8-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

var cosmosLogicApp = {
  name: catalog.outputs.cosmosDb.cosmosLogicApp.name
  resourceGroupName: catalog.outputs.cosmosDb.cosmosLogicApp.resourceGroupName
}

var mappingFunction = {
  appName: catalog.outputs.functionApps.logisticsWarehousing01.name
  resourceGroupName: catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
  route: catalog.outputs.functionApps.logisticsWarehousing01.functions.mappingsExecute
}

var customerApimGatewayUrl = catalog.outputs.apim.primary.gatewayUrl
var storageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${customerName}', '-', '')
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${customerName}'
var logAnalyticsWorkspaceName = catalog.outputs.logAnalytics.workspaceName
var logAnalyticsResourceGroupName = catalog.outputs.logAnalytics.resourceGroupName
var inboundOrchestrationProfileId = contains(logicAppResources.serviceBus, 'inboundOrchestrationProfileId')
  ? logicAppResources.serviceBus.inboundOrchestrationProfileId
  : '${customerName}-${logicAppResources.serviceBus.filter.service}-inbound-calls'
var outboundOrchestrationProfileId = contains(logicAppResources.serviceBus, 'outboundOrchestrationProfileId')
  ? logicAppResources.serviceBus.outboundOrchestrationProfileId
  : '${logicAppResources.serviceBus.filter.domain}-${logicAppResources.serviceBus.filter.service}-${logicAppResources.serviceBus.filter.action}-calls'

var serviceBusNames = {
  orchestratorSubscriptionName: 'orchestrator-${customerName}'
  engineOutboundTopicName: 'sbst-mesh-warehousing-engine'
  engineOutboundSubscriptionName: 'engine-${customerName}-outbound'
  engineInboundSubscriptionName: 'engine-${customerName}-inbound'
  sendTopicName: 'sbst-mesh-warehousing-send'
  sendSubscriptionName: 'send-${customerName}-outbound'
  sendInboundSubscriptionName: 'send-${customerName}-inbound'
}

resource law 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: logAnalyticsWorkspaceName
  scope: resourceGroup(logAnalyticsResourceGroupName)
}

module storageAccount 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: '${deployment().name}_sa'
  params: {
    name: storageAccountName
    location: location
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
    publicNetworkAccess: 'Enabled'
  }
}

module appInsights 'br/public:avm/res/insights/component:0.4.1' = {
  name: '${deployment().name}_ai'
  params: {
    applicationType: 'web'
    kind: 'other'
    name: appInsightsName
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
    retentionInDays: 90
    samplingPercentage: 1
    tags: {
      'hidden-title': '${customerDisplayName} Warehousing (streaming to: ${logAnalyticsWorkspaceName})'
    }
    workspaceResourceId: law.id
  }
}

module appInsightsBilling 'modules/appinsights-billing.bicep' = {
  name: '${deployment().name}_ai_billing'
  params: {
    appInsightsName: appInsightsName
  }
  dependsOn: [
    appInsights
  ]
}

module logicApp 'la-stdrd/la-standard-customer.bicep' = {
  name: '${deployment().name}_la'
  params: {
    appInsightsName: appInsights.outputs.name
    cosmosLogicApp: cosmosLogicApp
    customerApimGatewayUrl: customerApimGatewayUrl
    customerBusinessFlow: customerBusinessFlow
    customerDisplayName: customerDisplayName
    customerName: customerName
    environmentShortName: catalog.outputs.infra.environment
    keyVaultName: catalog.outputs.keyVault.primary.name
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    location: location
    logicAppResources: logicAppResources
    mappingFunction: mappingFunction
    messageFilter: logicAppResources.serviceBus.filter
    inboundOrchestrationProfileId: inboundOrchestrationProfileId
    outboundOrchestrationProfileId: outboundOrchestrationProfileId
    sapLogicApp: catalog.outputs.sapLogicApp
    serviceBusNames: serviceBusNames
    appServicePlan: {
      name: catalog.outputs.Common.appServicePlans.laStandard02.name
      resourceGroup: catalog.outputs.Common.resourceGroupName
    }
    resourceInfix: catalog.outputs.infra.naming.infix
    storageAccountName: storageAccount.outputs.name
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    uamiResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
  }
}

module serviceBusMesh 'modules/servicebus-mesh.bicep' = {
  name: '${deployment().name}_sbmesh'
  params: {
    inboundOrchestrationProfileId: inboundOrchestrationProfileId
    messageFilter: logicAppResources.serviceBus.filter
    outboundOrchestrationProfileId: outboundOrchestrationProfileId
    sapForwardTopicName: logicAppResources.serviceBus.sapForwardTopicName
    serviceBusNames: serviceBusNames
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
  }
  dependsOn: [
    logicApp
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
