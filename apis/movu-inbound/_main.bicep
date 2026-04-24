param apiDisplayName string
param apiPathName string
param apimServiceName string
param keyVaultName string
param identity object
param namedValuesConfig array
param namedValuesLogicAppUrlsConfig array
param backendsConfig array
param subscriptionKeyVaultName string
param subscriptionKeySecretName string = 'movu-inbound-apim-subscription-key'

resource existingApimService 'Microsoft.ApiManagement/service@2021-04-01-preview' existing = {
  name: apimServiceName
}

module namedValuesModule 'modules/namedValues.bicep' = {
  name: take('${deployment().name}_namedvalues', 64)
  params: {
    apimServiceName: existingApimService.name
    keyVaultName: keyVaultName
    namedValues: namedValuesConfig
    namedValuesLogicAppUrls: namedValuesLogicAppUrlsConfig
    identity: identity
  }
}

module backendsModule 'modules/backends.bicep' = {
  name: take('${deployment().name}_backends', 64)
  params: {
    apimServiceName: existingApimService.name
    backendsConfig: backendsConfig
  }
}

module apiModule 'modules/api.bicep' = {
  name: take('${deployment().name}_api', 64)
  params: {
    apimServiceName: existingApimService.name
    apiDisplayName: apiDisplayName
    apiPath: apiPathName
    subscriptionKeyVaultName: subscriptionKeyVaultName
    subscriptionKeySecretName: subscriptionKeySecretName
  }
}

module operationsModule 'modules/operations.bicep' = {
  name: take('${deployment().name}_operations', 64)
  params: {
    apiName: apiModule.outputs.apiName
    apimServiceName: apimServiceName
  }
  dependsOn: [
    namedValuesModule
    backendsModule
  ]
}
