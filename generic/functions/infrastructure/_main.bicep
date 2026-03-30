@allowed([
  'dev'
  'qpa'
  'prd'
])
param environment string
param logisticsWarehousingSettings object
param baseTime string = utcNow('yyMMddHHmm')

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.8-preview' = {
  name: 'catalog'
  params: {
    env: environment
  }
}

var deploymentName = baseTime
var storageBlobDataContributorRoleDefinitionId = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
)

resource law 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: catalog.outputs.logAnalytics.workspaceName
  scope: resourceGroup(catalog.outputs.logAnalytics.resourceGroupName)
}

resource commonAppServicePlan 'Microsoft.Web/serverfarms@2023-12-01' existing = {
  name: 'asp-${catalog.outputs.infra.naming.infix}-common01'
  scope: resourceGroup(catalog.outputs.Common.resourceGroupName)
}

module logisticsWarehousingResourceGroup 'br/public:avm/res/resources/resource-group:0.4.1' = {
  name: take('${deploymentName}-rg', 58)
  scope: subscription()
  params: {
    name: logisticsWarehousingSettings.resourceGroupName
    enableTelemetry: true
    location: catalog.outputs.infra.location.name
    lock: null
    roleAssignments: null
    tags: logisticsWarehousingSettings.tags
  }
}

var functionAppName = 'func-${catalog.outputs.infra.naming.infix}-${logisticsWarehousingSettings.resourceGroupNameSuffix}01'
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logisticsWarehousingSettings.resourceGroupNameSuffix}01'
module appInsights 'br/public:avm/res/insights/component:0.6.0' = {
  name: take('${deploymentName}-appi', 58)
  scope: resourceGroup(logisticsWarehousingSettings.resourceGroupName)
  params: {
    enableTelemetry: false
    name: appInsightsName
    location: catalog.outputs.infra.location.name
    workspaceResourceId: law.id
    retentionInDays: 30
    tags: {
      'hidden-title': 'Application Insights for ${functionAppName}'
    }
  }
}

// Application Insights Billing — Daily Cap (0.1 GB)
module appInsightsBilling 'modules/appinsights-billing.bicep' = {
  name: '${deployment().name}_ai_bil'
  params: {
    appInsightsName: appInsightsName
  }
  dependsOn: [
    appInsights
  ]
}

var storageAccountName = take('sta${replace(catalog.outputs.infra.naming.infix, '-', '')}falwh01', 24)
module storageAccount 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: take('${deploymentName}-sta', 58)
  scope: resourceGroup(logisticsWarehousingSettings.resourceGroupName)
  params: {
    name: storageAccountName
    location: catalog.outputs.infra.location.name
    publicNetworkAccess: 'Enabled'
    skuName: 'Standard_LRS'
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
  }
}

module commonStorageBlobDataContributorAssignment 'modules/storage-role-assignment.bicep' = {
  name: take('${deploymentName}-commonsta-role', 58)
  params: {
    storageAccountName: catalog.outputs.cosmosDb.accountName
    managedIdentity: catalog.outputs.infra.managedIdentity.primary
    roleDefinitionId: storageBlobDataContributorRoleDefinitionId
    commonResourceGroupName: catalog.outputs.Common.resourceGroupName
  }
}

module functionApp 'modules/function-app.bicep' = {
  name: take('${deploymentName}-func', 58)
  scope: resourceGroup(logisticsWarehousingSettings.resourceGroupName)
  params: {
    functionAppName: functionAppName
    location: catalog.outputs.infra.location.name
    serverFarmResourceId: commonAppServicePlan.id
    appInsightResourceId: appInsights.outputs.resourceId
    storageAccountResourceId: storageAccount.outputs.resourceId
    storageAccountName: storageAccountName
    managedIdentity: catalog.outputs.infra.managedIdentity.primary
    contractVersion: logisticsWarehousingSettings.contractVersion
    supportedMappings: 'xml-to-json-basic,json-to-json-basic,json-order-to-order-lines'
    functionAppEnvVar: logisticsWarehousingSettings.functionAppEnvVar
  }
}

output FunctionAppName string = functionAppName
output FunctionAppResourceGroup string = logisticsWarehousingSettings.resourceGroupName
output ApplicationInsightsName string = appInsightsName
output StorageAccountName string = storageAccountName
