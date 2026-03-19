@allowed([
  'dev'
  'qpa'
  'prd'
])
param environment string
param logisticsWarehousingSettings object
param sharedSettings object
param baseTime string = utcNow('yyMMddHHmm')

var deploymentName = baseTime

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.6-preview' = {
  name: 'catalog'
  params: {
    env: environment
  }
}

resource law 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: sharedSettings.logAnalytics.workspaceName
  scope: resourceGroup(sharedSettings.logAnalytics.resourceGroupName)
}

resource commonAppServicePlan 'Microsoft.Web/serverfarms@2023-12-01' existing = {
  name: 'asp-${catalog.outputs.infra.naming.infix}-common01'
  scope: resourceGroup(sharedSettings.commonResourceGroupName)
}

resource managedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: catalog.outputs.infra.managedIdentity.primary.name
  scope: resourceGroup(catalog.outputs.infra.managedIdentity.primary.resourceGroupName)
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

var functionAppName = 'func-${catalog.outputs.infra.naming.infix}-${logisticsWarehousingSettings.resourceGroupNameSuffix}01'
module functionApp 'br/public:avm/res/web/site:0.15.1' = {
  name: take('${deploymentName}-func', 58)
  scope: resourceGroup(logisticsWarehousingSettings.resourceGroupName)
  params: {
    name: functionAppName
    location: catalog.outputs.infra.location.name
    kind: 'functionapp'
    serverFarmResourceId: commonAppServicePlan.id
    appInsightResourceId: appInsights.outputs.resourceId
    storageAccountResourceId: storageAccount.outputs.resourceId
    enableTelemetry: false
    appSettingsKeyValuePairs: union({
      FUNCTIONS_EXTENSION_VERSION: '~4'
      FUNCTIONS_WORKER_RUNTIME: 'dotnet-isolated'
      WEBSITES_ENABLE_APP_SERVICE_STORAGE: true
      AzureWebJobsStorage__accountName: storageAccountName
      AzureWebJobsStorage__credential: 'managedidentity'
      APPLICATIONINSIGHTS_CONNECTION_STRING: appInsights.outputs.connectionString
      MapperPlatform__ContractVersion: logisticsWarehousingSettings.contractVersion
      MapperPlatform__SupportedMappings: 'xml-to-json-basic,json-to-json-basic'
    }, logisticsWarehousingSettings.functionAppEnvVar)
    keyVaultAccessIdentityResourceId: managedIdentity.id
    managedIdentities: {
      userAssignedResourceIds: [
        managedIdentity.id
      ]
    }
  }
}

output FunctionAppName string = functionAppName
output FunctionAppResourceGroup string = logisticsWarehousingSettings.resourceGroupName
output ApplicationInsightsName string = appInsightsName
output StorageAccountName string = storageAccountName
