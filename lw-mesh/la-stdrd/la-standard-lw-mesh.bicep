param resourceInfix string
param environmentShortName string
param uamiResourceGroupName string
param userAssignedIdentityName string
param keyVaultName string
param legacyKeyVaultName string
param storageAccountName string
param appInsightsName string
param cosmosLogicApp object
param flowExecuteFunction object
param flowInputStorageAccountName string
param processorFunction object
param wrapperFunction object
param businessFlow string
param messageVersion string
param serviceBusNames object
param logicAppResources object
param location string = resourceGroup().location
param appServicePlan object

var logicAppName = 'la-${resourceInfix}-standard-${logicAppResources.nameSuffix}'
var cosmosGetFlowCallbackUrl = listCallbackUrl(
  resourceId(
    cosmosLogicApp.resourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    cosmosLogicApp.name,
    'runtime',
    'workflow',
    'management',
    'cosmos-get-interface',
    'manual'
  ),
  '2023-01-01'
).value
var processorExecuteFunctionHostDefaultKey = listKeys(
  resourceId(processorFunction.resourceGroupName, 'Microsoft.Web/sites/host', processorFunction.appName, 'default'),
  '2022-09-01'
).functionKeys.default
var flowExecuteFunctionHostDefaultKey = listKeys(
  resourceId(flowExecuteFunction.resourceGroupName, 'Microsoft.Web/sites/host', flowExecuteFunction.appName, 'default'),
  '2022-09-01'
).functionKeys.default
var processorExecuteFunctionUrl = 'https://${processorFunction.appName}.azurewebsites.net/api/${processorFunction.route}?code=${processorExecuteFunctionHostDefaultKey}'
var flowExecuteFunctionUrl = 'https://${flowExecuteFunction.appName}.azurewebsites.net/api/${flowExecuteFunction.route}?code=${flowExecuteFunctionHostDefaultKey}'
var wrapperExecuteFunctionHostDefaultKey = listKeys(
  resourceId(wrapperFunction.resourceGroupName, 'Microsoft.Web/sites/host', wrapperFunction.appName, 'default'),
  '2022-09-01'
).functionKeys.default
var wrapperExecuteFunctionUrl = 'https://${wrapperFunction.appName}.azurewebsites.net/api/${wrapperFunction.route}?code=${wrapperExecuteFunctionHostDefaultKey}'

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
  name: appServicePlan.name
  scope: resourceGroup(appServicePlan.resourceGroup)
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
    orchestratorTopicName: serviceBusNames.orchestratorTopicName
    orchestratorSubscriptionName: serviceBusNames.orchestratorSubscriptionName
    engineTopicName: serviceBusNames.engineTopicName
    movuEngineOutboundSubscriptionName: serviceBusNames.movuEngineOutboundSubscriptionName
    movuEngineInboundSubscriptionName: serviceBusNames.movuEngineInboundSubscriptionName
    sapEngineInboundSubscriptionName: serviceBusNames.sapEngineInboundSubscriptionName
    sapEngineOutboundSubscriptionName: serviceBusNames.sapEngineOutboundSubscriptionName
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
