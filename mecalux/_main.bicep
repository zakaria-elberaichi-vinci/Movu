// _main.bicep - Customer warehousing integration mesh
// Deploys the customer-specific Logic App Standard and required Service Bus artifacts.

param logicAppResources object
param location string = resourceGroup().location

var customerName = toLower(logicAppResources.customer.name)
var customerDisplayName = logicAppResources.customer.displayName
var customerBusinessFlow = logicAppResources.customer.businessFlow

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.6-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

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

var mappingExecuteFunctionHostDefaultKey = listKeys(
  resourceId(
    logicAppResources.mappingFunction.resourceGroupName,
    'Microsoft.Web/sites/host',
    logicAppResources.mappingFunction.appName,
    'default'
  ),
  '2022-09-01'
).functionKeys.default

var mappingExecuteFunctionUrl = 'https://${logicAppResources.mappingFunction.appName}.azurewebsites.net/api/${logicAppResources.mappingFunction.route}?code=${mappingExecuteFunctionHostDefaultKey}'
var customerApimGatewayUrl = catalog.outputs.apim.primary.gatewayUrl
var storageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${customerName}', '-', '')
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${customerName}'

var serviceBusNames = {
  orchestratorSubscriptionName: 'orchestrator-${customerName}'
  engineOutboundTopicName: 'sbst-mesh-warehousing-${customerName}-engine-outbound'
  engineOutboundSubscriptionName: 'engine-${customerName}-outbound'
  sendTopicName: 'sbst-mesh-warehousing-${customerName}-send-outbound'
  sendSubscriptionName: 'send-${customerName}-outbound'
}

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
      'hidden-title': '${customerDisplayName} Warehousing (streaming to: ${logicAppResources.logAnalytics.workspaceName})'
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
    cosmosGetArtifactCallbackUrl: cosmosGetArtifactCallbackUrl
    cosmosGetInterfaceCallbackUrl: cosmosGetInterfaceCallbackUrl
    customerApimGatewayUrl: customerApimGatewayUrl
    customerBusinessFlow: customerBusinessFlow
    customerDisplayName: customerDisplayName
    customerName: customerName
    environmentShortName: catalog.outputs.infra.environment
    keyVaultName: catalog.outputs.keyVault.primary.name
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    location: location
    logicAppResources: logicAppResources
    mappingExecuteFunctionUrl: mappingExecuteFunctionUrl
    messageFilter: logicAppResources.serviceBus.filter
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
    messageFilter: logicAppResources.serviceBus.filter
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
