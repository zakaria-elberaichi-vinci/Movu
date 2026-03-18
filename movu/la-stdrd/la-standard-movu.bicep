// la-standard-movu.bicep — Logic App Standard resource for Movu Integration Mesh

// --- [ Parameters ] ---
param resourceInfix string
param environmentShortName string
param infraResourceGroupName string
param userAssignedIdentityName string
param keyVaultName string
param serviceBusConnectionString string
param storageAccountName string
param appInsightsName string
param cosmosGetArtifactCallbackUrl string
param cosmosGetInterfaceCallbackUrl string
param logicAppResources object
param location string = resourceGroup().location

// --- [ Variables ] ---
var logicAppName = 'la-${resourceInfix}-standard-${logicAppResources.nameSuffix}'

// --- [ Existing Resources ] ---
resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup(subscription().subscriptionId, infraResourceGroupName)
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' existing = {
  name: storageAccountName
}

// NOTE: App Service Plan is a placeholder — will be referenced from catalog once available.
// For now, the ASP resource ID is passed directly via logicAppResources.appServicePlan.resourceId.

// --- [ Logic App Standard ] ---
resource logicApp 'Microsoft.Web/sites@2023-01-01' = {
  name: logicAppName
  location: location
  tags: {
    'hidden-link: /app-insights-resource-id': appInsights.id
    domain: 'logistics-warehousing'
    vendor: 'movu'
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
    serverFarmId: logicAppResources.appServicePlan.resourceId
    reserved: false
    isXenon: false
    hyperV: false
    siteConfig: {
      numberOfWorkers: 1
      acrUseManagedIdentityCreds: false
      alwaysOn: false
      http20Enabled: true
      functionAppScaleLimit: 0
      minimumElasticInstanceCount: 1
      appSettings: [
        {
          name: 'APPINSIGHTS_INSTRUMENTATIONKEY'
          value: appInsights.properties.InstrumentationKey
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsights.properties.ConnectionString
        }
        {
          name: 'APP_KIND'
          value: 'workflowApp'
        }
        {
          name: 'AzureFunctionsJobHost__extensionBundle__id'
          value: 'Microsoft.Azure.Functions.ExtensionBundle.Workflows'
        }
        {
          name: 'AzureFunctionsJobHost__extensionBundle__version'
          value: '[1.*, 2.0.0)'
        }
        {
          name: 'AzureWebJobsStorage'
          value: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${storageAccount.listKeys().keys[0].value};EndpointSuffix=core.windows.net'
        }
        {
          name: 'FUNCTIONS_EXTENSION_VERSION'
          value: '~4'
        }
        {
          name: 'AzureFunctionsWebHost__hostid'
          value: replace(guid(logicAppName), '-', '')
        }
        {
          name: 'FUNCTIONS_WORKER_RUNTIME'
          value: 'node'
        }
        {
          name: 'WEBSITE_CONTENTAZUREFILECONNECTIONSTRING'
          value: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${storageAccount.listKeys().keys[0].value};EndpointSuffix=core.windows.net'
        }
        {
          name: 'WEBSITE_NODE_DEFAULT_VERSION'
          value: '~18'
        }
        {
          name: 'WEBSITE_LOAD_USER_PROFILE'
          value: '1'
        }
        {
          name: 'environment'
          value: environmentShortName
        }
        // --- Service Bus connection (built-in connector) ---
        {
          name: 'serviceBus_connectionString'
          value: '@Microsoft.KeyVault(SecretUri=https://${keyVaultName}.vault.azure.net/secrets/ServiceBusConnectionString)'
        }
        {
          name: 'serviceBus_fullyQualifiedNamespace'
          value: serviceBusConnectionString
        }
        // --- Cosmos Mesh Logic App callback URLs ---
        {
          name: 'cosmos_getArtifactCallbackUrl'
          value: cosmosGetArtifactCallbackUrl
        }
        {
          name: 'cosmos_getInterfaceCallbackUrl'
          value: cosmosGetInterfaceCallbackUrl
        }
      ]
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

output logicAppName string = logicAppName
output logicAppId string = logicApp.id
output logicAppDefaultHostName string = logicApp.properties.defaultHostName
