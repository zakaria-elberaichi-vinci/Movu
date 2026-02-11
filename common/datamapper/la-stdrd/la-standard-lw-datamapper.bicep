param resourceInfix string
param environmentShortName string
param infraResourceGroupName string
param userAssignedIdentityName string
param keyVaultName string
@secure()
param blobConnectionStringSecretName string
param logicAppResources object
param location string = resourceGroup().location

// --- [ VARIABLES ] ---
var logicAppName = 'la-${resourceInfix}-standard-${logicAppResources.nameSuffix}'

// --- [ EXISTING RESOURCES ] ---
resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2018-11-30' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup('${subscription().subscriptionId}', infraResourceGroupName)
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: logicAppResources.appInsights.name
  scope: resourceGroup('${subscription().subscriptionId}', logicAppResources.resourceGroup)
}

resource appServicePlan 'Microsoft.Web/serverfarms@2022-09-01' existing = {
  name: logicAppResources.appServicePlan.name
  scope: resourceGroup('${subscription().subscriptionId}', logicAppResources.resourceGroup)
}

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' existing = {
  name: logicAppResources.storageAccount.name
  scope: resourceGroup('${subscription().subscriptionId}', logicAppResources.resourceGroup)
}

// --- [ RESOURCES TO BE DEPLOYED ] ---

resource logicApp 'Microsoft.Web/sites@2021-03-01' = {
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
    serverFarmId: appServicePlan.id
    reserved: false
    isXenon: false
    hyperV: false
    siteConfig: {
      numberOfWorkers: 1
      acrUseManagedIdentityCreds: false
      alwaysOn: false
      http20Enabled: false
      functionAppScaleLimit: 0
      minimumElasticInstanceCount: 1
      appSettings: [
        {
          name: 'APPINSIGHTS_INSTRUMENTATIONKEY'
          value: reference(appInsights.id, '2015-05-01').InstrumentationKey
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
          value: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${listKeys(storageAccount.id, '2019-04-01').keys[0].value};EndpointSuffix=core.windows.net'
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
          value: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${listKeys(storageAccount.id, '2019-04-01').keys[0].value};EndpointSuffix=core.windows.net'
        }
        {
          name: 'environment'
          value: environmentShortName
        }
        {
          name: 'WEBSITE_NODE_DEFAULT_VERSION'
          value: '~14'
        }
        {
          name: 'blob_connectionString'
          value: '@Microsoft.KeyVault(SecretUri=https://${keyVaultName}.vault.azure.net/secrets/${blobConnectionStringSecretName})'
        }
        {
          name: 'WEBSITE_LOAD_USER_PROFILE'
          value: '1'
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
    httpsOnly: false
    redundancyMode: 'None'
    storageAccountRequired: false
    keyVaultReferenceIdentity: userAssignedIdentity.id
  }
}

output logicAppName string = logicAppName
