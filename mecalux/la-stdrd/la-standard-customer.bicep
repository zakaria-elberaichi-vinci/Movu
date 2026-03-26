// la-standard-customer.bicep - Logic App Standard resource for a customer warehousing integration

param resourceInfix string
param environmentShortName string
param uamiResourceGroupName string
param userAssignedIdentityName string
param keyVaultName string
param legacyKeyVaultName string
param storageAccountName string
param appInsightsName string
param cosmosLogicApp object
param mappingFunction object
param customerApimGatewayUrl string
param customerName string
param customerDisplayName string
param customerBusinessFlow string
param orchestrationProfileId string
param serviceBusNames object
param messageFilter object
param logicAppResources object
param location string = resourceGroup().location
param appServicePlan object

var logicAppName = 'la-${resourceInfix}-standard-${customerName}'
var cosmosGetArtifactCallbackUrl = listCallbackUrl(
  resourceId(
    cosmosLogicApp.resourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    cosmosLogicApp.name,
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
var mappingExecuteFunctionHostDefaultKey = listKeys(
  resourceId(
    mappingFunction.resourceGroupName,
    'Microsoft.Web/sites/host',
    mappingFunction.appName,
    'default'
  ),
  '2022-09-01'
).functionKeys.default
var mappingExecuteFunctionUrl = 'https://${mappingFunction.appName}.azurewebsites.net/api/${mappingFunction.route}?code=${mappingExecuteFunctionHostDefaultKey}'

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
    customerName: customerName
    customerDisplayName: customerDisplayName
    businessFlow: customerBusinessFlow
    orchestratorSubscriptionName: serviceBusNames.orchestratorSubscriptionName
    engineOutboundTopicName: serviceBusNames.engineOutboundTopicName
    engineOutboundSubscriptionName: serviceBusNames.engineOutboundSubscriptionName
    sendTopicName: serviceBusNames.sendTopicName
    sendSubscriptionName: serviceBusNames.sendSubscriptionName
    orchestrationProfileId: orchestrationProfileId
    messageAction: messageFilter.action
    messageVersion: messageFilter.version
    serviceBus_connectionString: '@Microsoft.KeyVault(SecretUri=https://${legacyKeyVaultName}.vault.azure.net/secrets/InfraServiceBusConnection)'
    eventGridPublish_topicEndpoint: '@Microsoft.KeyVault(SecretUri=https://${keyVaultName}.vault.azure.net/secrets/infra-eventgrid-topicendpoint)'
    eventGridPublish_accessKey: '@Microsoft.KeyVault(SecretUri=https://${keyVaultName}.vault.azure.net/secrets/infra-eventgrid-accesskey)'
    blobStorage_connectionString: '@Microsoft.KeyVault(SecretUri=https://${legacyKeyVaultName}.vault.azure.net/secrets/InfraStorage)'
    cosmos_getArtifactCallbackUrl: cosmosGetArtifactCallbackUrl
    cosmos_getInterfaceCallbackUrl: cosmosGetInterfaceCallbackUrl
    mappingExecuteFunctionUrl: mappingExecuteFunctionUrl
    customerApimGatewayUrl: customerApimGatewayUrl
    customerApimSubscriptionKey: logicAppResources.apim.subscriptionKey
  }
}

output logicAppName string = logicAppName
output logicAppId string = logicApp.id
output logicAppDefaultHostName string = logicApp.properties.defaultHostName
