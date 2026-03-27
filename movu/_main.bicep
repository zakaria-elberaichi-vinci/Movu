// _main.bicep — Movu Integration Mesh: Logic App Standard + Service Bus topics
// Deploys the Movu warehousing orchestration Logic App and required Service Bus artifacts.

param logicAppResources object
param location string = resourceGroup().location

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.8-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

var cosmosLogicAppName = catalog.outputs.cosmosDb.cosmosLogicApp.name
var cosmosLogicAppResourceGroupName = catalog.outputs.cosmosDb.cosmosLogicApp.resourceGroupName
var cosmosLogicApp = {
  name: cosmosLogicAppName
  resourceGroupName: cosmosLogicAppResourceGroupName
}
var mappingFunction = {
  appName: catalog.outputs.functionApps.logisticsWarehousing01.name
  resourceGroupName: catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
  route: catalog.outputs.functionApps.logisticsWarehousing01.functions.mappingsExecute
}
var logAnalyticsWorkspaceName = catalog.outputs.logAnalytics.workspaceName
var logAnalyticsResourceGroupName = catalog.outputs.logAnalytics.resourceGroupName

var movuApimGatewayUrl = catalog.outputs.apim.primary.gatewayUrl

var storageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${logicAppResources.nameSuffix}', '-', '')
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logicAppResources.nameSuffix}'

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
      'hidden-title': 'Movu Warehousing (streaming to: ${logAnalyticsWorkspaceName})'
    }
    workspaceResourceId: law.id
  }
}

// Application Insights Billing — Daily Cap (0.1 GB)
module appInsightsBilling 'modules/appinsights-billing.bicep' = {
  name: '${deployment().name}_ai_billing'
  params: {
    appInsightsName: appInsightsName
  }
  dependsOn: [
    appInsights
  ]
}

// ============================================================================
// Logic App Standard
// ============================================================================

module logicApp 'la-stdrd/la-standard-movu.bicep' = {
  name: '${deployment().name}_la'
  params: {
    appInsightsName: appInsights.outputs.name
    cosmosLogicApp: cosmosLogicApp
    environmentShortName: catalog.outputs.infra.environment
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    keyVaultName: catalog.outputs.keyVault.primary.name
    location: location
    logicAppResources: logicAppResources
    mappingFunction: mappingFunction
    movuApimGatewayUrl: movuApimGatewayUrl
    orchestrationOutboundProfileId: logicAppResources.serviceBus.outboundOrchestrationProfileId
    orchestrationInboundProfileId: logicAppResources.serviceBus.inboundOrchestrationProfileId
    sapLogicApp: catalog.outputs.sapLogicApp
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
    inboundOrchestrationProfileId: logicAppResources.serviceBus.inboundOrchestrationProfileId
    outboundOrchestrationProfileId: logicAppResources.serviceBus.outboundOrchestrationProfileId
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    sapForwardTopicName: logicAppResources.serviceBus.sapForwardTopicName
  }
  dependsOn: [
    logicApp
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
