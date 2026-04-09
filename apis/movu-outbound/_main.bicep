param apiDisplayName string
param apiPathName string
param apimServiceName string
param keyVaultName string
param identity object
param backendsConfig array
param namedValuesConfig array
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = 'movu-apim-subscription-key'

resource existingApimService 'Microsoft.ApiManagement/service@2021-04-01-preview' existing = {
  name: apimServiceName
}

module namedValuesModule 'modules/namedValues.bicep' = {
  name: '${deployment().name}_namedvalues'
  params: {
    apimServiceName: existingApimService.name
    keyVaultName: keyVaultName
    namedValues: namedValuesConfig
    identity: identity
  }
}

module backendsModule 'modules/backends.bicep' = {
  name: '${deployment().name}_backends'
  params: {
    apimServiceName: existingApimService.name
    backendsConfig: backendsConfig
  }
}

module apiModule 'modules/api.bicep' = {
  name: '${deployment().name}_api'
  params: {
    apimServiceName: existingApimService.name
    apiDisplayName: apiDisplayName
    apiPath: apiPathName
    subscriptionKeyVaultName: subscriptionKeyVaultName
    subscriptionKeySecretName: subscriptionKeySecretName
  }
}

module operationsModule 'modules/operations.bicep' = {
  name: '${deployment().name}_operations'
  params: {
    apiName: apiModule.outputs.apiName
    apimServiceName: apimServiceName
  }
  dependsOn: [
    namedValuesModule
    backendsModule
  ]
}
