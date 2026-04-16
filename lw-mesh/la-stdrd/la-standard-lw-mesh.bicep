param resourceInfix string
param environmentShortName string
param logicAppNameSuffix string
param uamiResourceGroupName string
param userAssignedIdentityName string
param keyVaultName string
param legacyKeyVaultName string
param storageAccountName string
param appInsightsName string
param cosmosLogicAppName string
param cosmosLogicAppResourceGroupName string
param flowExecuteFunctionAppName string
param flowExecuteFunctionResourceGroupName string
param flowExecuteFunctionRoute string
param flowInputStorageAccountName string
param processorFunctionAppName string
param processorFunctionResourceGroupName string
param processorFunctionRoute string
param wrapperFunctionAppName string
param wrapperFunctionResourceGroupName string
param wrapperFunctionRoute string
param businessFlow string
param messageVersion string
param orchestratorTopicName string
param orchestratorSubscriptionName string
param engineTopicName string
param movuEngineOutboundSubscriptionName string
param movuEngineInboundSubscriptionName string
param sapEngineInboundSubscriptionName string
param sapEngineOutboundSubscriptionName string
param location string = resourceGroup().location
param appServicePlanName string
param appServicePlanResourceGroupName string

var logicAppName = 'la-${resourceInfix}-standard-${logicAppNameSuffix}'
var cosmosGetFlowCallbackUrl = listCallbackUrl(
  resourceId(
    cosmosLogicAppResourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    cosmosLogicAppName,
    'runtime',
    'workflow',
    'management',
    'cosmos-get-interface',
    'manual'
  ),
  '2023-01-01'
).value
var processorExecuteFunctionHostDefaultKey = listKeys(
  resourceId(processorFunctionResourceGroupName, 'Microsoft.Web/sites/host', processorFunctionAppName, 'default'),
  '2022-09-01'
).functionKeys.default
var flowExecuteFunctionHostDefaultKey = listKeys(
  resourceId(flowExecuteFunctionResourceGroupName, 'Microsoft.Web/sites/host', flowExecuteFunctionAppName, 'default'),
  '2022-09-01'
).functionKeys.default
var processorExecuteFunctionUrl = 'https://${processorFunctionAppName}.azurewebsites.net/api/${processorFunctionRoute}?code=${processorExecuteFunctionHostDefaultKey}'
var flowExecuteFunctionUrl = 'https://${flowExecuteFunctionAppName}.azurewebsites.net/api/${flowExecuteFunctionRoute}?code=${flowExecuteFunctionHostDefaultKey}'
var wrapperExecuteFunctionHostDefaultKey = listKeys(
  resourceId(wrapperFunctionResourceGroupName, 'Microsoft.Web/sites/host', wrapperFunctionAppName, 'default'),
  '2022-09-01'
).functionKeys.default
var wrapperExecuteFunctionUrl = 'https://${wrapperFunctionAppName}.azurewebsites.net/api/${wrapperFunctionRoute}?code=${wrapperExecuteFunctionHostDefaultKey}'

resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup(subscription().subscriptionId, uamiResourceGroupName)
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' existing = {
  name: storageAccountName
}

resource asp 'Microsoft.Web/serverfarms@2023-01-01' existing = {
  name: appServicePlanName
  scope: resourceGroup(appServicePlanResourceGroupName)
}

resource logicApp 'Microsoft.Web/sites@2023-01-01' = {
  name: logicAppName
  location: location
  tags: {
    'hidden-link: /app-insights-resource-id': appInsights.id
  }
  kind: 'functionapp,workflowapp'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${userAssignedIdentity.id}': {}
    }
  }
  properties: {
    enabled: true
    hostNameSslStates: [
      {
        name: '${logicAppName}.azurewebsites.net'
        sslState: 'Disabled'
        hostType: 'Standard'
      }
      {
        name: '${logicAppName}.scm.azurewebsites.net'
        sslState: 'Disabled'
        hostType: 'Repository'
      }
    ]
    serverFarmId: asp.id
    reserved: false
    isXenon: false
    hyperV: false
    siteConfig: {
      numberOfWorkers: 1
      acrUseManagedIdentityCreds: false
      alwaysOn: true
      http20Enabled: true
      functionAppScaleLimit: 0
      minimumElasticInstanceCount: 1
    }
    scmSiteAlsoStopped: false
    clientAffinityEnabled: false
    clientCertEnabled: false
    clientCertMode: 'Required'
    hostNamesDisabled: false
    containerSize: 1536
    dailyMemoryTimeQuota: 0
    httpsOnly: true
    redundancyMode: 'None'
    storageAccountRequired: false
    keyVaultReferenceIdentity: userAssignedIdentity.id
  }
}

resource logicAppAppSettings 'Microsoft.Web/sites/config@2023-01-01' = {
  name: 'appsettings'
  parent: logicApp
  properties: {
    APPINSIGHTS_INSTRUMENTATIONKEY: appInsights.properties.InstrumentationKey
    APPLICATIONINSIGHTS_CONNECTION_STRING: appInsights.properties.ConnectionString
    APP_KIND: 'workflowApp'
    AzureFunctionsJobHost__extensionBundle__id: 'Microsoft.Azure.Functions.ExtensionBundle.Workflows'
    AzureFunctionsJobHost__extensionBundle__version: '[1.*, 2.0.0)'
    AzureWebJobsStorage: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${storageAccount.listKeys().keys[0].value};EndpointSuffix=core.windows.net'
    FUNCTIONS_EXTENSION_VERSION: '~4'
    AzureFunctionsWebHost__hostid: replace(guid(logicAppName), '-', '')
    FUNCTIONS_WORKER_RUNTIME: 'dotnet'
    WEBSITE_CONTENTAZUREFILECONNECTIONSTRING: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${storageAccount.listKeys().keys[0].value};EndpointSuffix=core.windows.net'
    WEBSITE_CONTENTSHARE: storageAccount.name
    WEBSITE_NODE_DEFAULT_VERSION: '~22'
    WEBSITE_LOAD_USER_PROFILE: '1'
    environment: environmentShortName
    businessFlow: businessFlow
    messageVersion: messageVersion
    orchestratorTopicName: orchestratorTopicName
    orchestratorSubscriptionName: orchestratorSubscriptionName
    engineTopicName: engineTopicName
    movuEngineOutboundSubscriptionName: movuEngineOutboundSubscriptionName
    movuEngineInboundSubscriptionName: movuEngineInboundSubscriptionName
    sapEngineInboundSubscriptionName: sapEngineInboundSubscriptionName
    sapEngineOutboundSubscriptionName: sapEngineOutboundSubscriptionName
    serviceBus_connectionString: '@Microsoft.KeyVault(SecretUri=https://${legacyKeyVaultName}.vault.azure.net/secrets/InfraServiceBusConnection)'
    eventGridPublish_topicEndpoint: '@Microsoft.KeyVault(SecretUri=https://${keyVaultName}.vault.azure.net/secrets/infra-eventgrid-topicendpoint)'
    eventGridPublish_accessKey: '@Microsoft.KeyVault(SecretUri=https://${keyVaultName}.vault.azure.net/secrets/infra-eventgrid-accesskey)'
    blobStorage_connectionString: '@Microsoft.KeyVault(SecretUri=https://${legacyKeyVaultName}.vault.azure.net/secrets/InfraStorage)'
    cosmos_getFlowCallbackUrl: cosmosGetFlowCallbackUrl
    flowExecuteFunctionUrl: flowExecuteFunctionUrl
    flowInputStorageAccountName: flowInputStorageAccountName
    processorExecuteFunctionUrl: processorExecuteFunctionUrl
    wrapperExecuteFunctionUrl: wrapperExecuteFunctionUrl
  }
}

output logicAppName string = logicAppName
output logicAppId string = logicApp.id
output logicAppDefaultHostName string = logicApp.properties.defaultHostName
