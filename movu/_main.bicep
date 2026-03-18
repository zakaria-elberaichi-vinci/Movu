// _main.bicep — Movu Integration Mesh: Logic App Standard + Service Bus topics
// Deploys the Movu warehousing orchestration Logic App and required Service Bus artifacts.

param logicAppResources object
param location string = resourceGroup().location

var cosmosGetArtifactCallbackUrl = listCallbackUrl(
  resourceId(
    logicAppResources.cosmosLogicApp.resourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    logicAppResources.cosmosLogicApp.name,
    'runtime',
    'workflow',
    'management',
    'cosmos-get-artifact',
    'manual'
  ),
  '2023-01-01'
).value
var cosmosGetInterfaceCallbackUrl = listCallbackUrl(
  resourceId(
    logicAppResources.cosmosLogicApp.resourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    logicAppResources.cosmosLogicApp.name,
    'runtime',
    'workflow',
    'management',
    'cosmos-get-interface',
    'manual'
  ),
  '2023-01-01'
).value

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.6-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

var storageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${logicAppResources.nameSuffix}', '-', '')
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logicAppResources.nameSuffix}'

resource law 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: logicAppResources.logAnalytics.workspaceName
  scope: resourceGroup(logicAppResources.logAnalytics.resourceGroupName)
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
      'hidden-title': 'Movu Warehousing (streaming to: ${logicAppResources.logAnalytics.workspaceName})'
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
    cosmosGetArtifactCallbackUrl: cosmosGetArtifactCallbackUrl
    cosmosGetInterfaceCallbackUrl: cosmosGetInterfaceCallbackUrl
    environmentShortName: catalog.outputs.infra.environment
    infraResourceGroupName: catalog.outputs.infra.resourceGroup.legacyName
    keyVaultName: catalog.outputs.keyVault.legacy.name
    location: location
    logicAppResources: logicAppResources
    appServicePlan: {
      name: catalog.outputs.Common.appServicePlans.laStandard02.name
      resourceGroup: catalog.outputs.Common.resourceGroupName
    }
    resourceInfix: catalog.outputs.infra.naming.infix
    serviceBusConnectionString: 'sb://${catalog.outputs.serviceBus.name}.servicebus.windows.net/'
    storageAccountName: storageAccount.outputs.name
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.legacy.name
  }
}

module serviceBusMesh 'modules/servicebus-mesh.bicep' = {
  name: '${deployment().name}_sbmesh'
  params: {
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    logicAppName: logicApp.outputs.logicAppName
    sapForwardTopicName: logicAppResources.serviceBus.sapForwardTopicName
  }
  dependsOn: [
    logicApp
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
