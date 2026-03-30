param functionAppName string
param location string
param serverFarmResourceId string
param appInsightResourceId string
param storageAccountResourceId string
param storageAccountName string
param managedIdentity object
param contractVersion string
param supportedMappings string
param functionAppEnvVar object = {}

var managedIdentityResourceId = extensionResourceId(
  format('/subscriptions/{0}/resourceGroups/{1}', subscription().subscriptionId, managedIdentity.resourceGroupName),
  'Microsoft.ManagedIdentity/userAssignedIdentities',
  managedIdentity.name)
var managedIdentityClientId = reference(managedIdentityResourceId, '2023-01-31', 'full').clientId

module functionApp 'br/public:avm/res/web/site:0.15.1' = {
  name: 'function-app'
  params: {
    name: functionAppName
    location: location
    kind: 'functionapp'
    serverFarmResourceId: serverFarmResourceId
    appInsightResourceId: appInsightResourceId
    storageAccountResourceId: storageAccountResourceId
    enableTelemetry: false
    appSettingsKeyValuePairs: union({
      FUNCTIONS_EXTENSION_VERSION: '~4'
      FUNCTIONS_WORKER_RUNTIME: 'dotnet-isolated'
      WEBSITES_ENABLE_APP_SERVICE_STORAGE: true
      AzureWebJobsStorage__accountName: storageAccountName
      AzureWebJobsStorage__credential: 'managedidentity'
      MapperPlatform__Storage__ManagedIdentityClientId: managedIdentityClientId
      MapperPlatform__ContractVersion: contractVersion
      MapperPlatform__SupportedMappings: supportedMappings
    }, functionAppEnvVar)
    keyVaultAccessIdentityResourceId: managedIdentityResourceId
    managedIdentities: {
      userAssignedResourceIds: [
        managedIdentityResourceId
      ]
    }
  }
}
