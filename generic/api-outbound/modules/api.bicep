targetScope = 'resourceGroup'

param apimServiceName string
param apiName string
param apiDisplayName string
param apiPath string
param openApiSpec string
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = 'movu-apim-subscription-key'
param apiSubscriptionName string = 'customer-subscription'
param apiSubscriptionDisplayName string = 'Customer Subscription'

var shouldExportSubscriptionKey = !empty(subscriptionKeyVaultName)

resource apim 'Microsoft.ApiManagement/service@2022-08-01' existing = {
  name: apimServiceName
}

resource api 'Microsoft.ApiManagement/service/apis@2022-08-01' = {
  parent: apim
  name: apiName
  properties: {
    displayName: apiDisplayName
    path: apiPath
    protocols: [
      'https'
    ]
    subscriptionRequired: true
    format: 'openapi+json'
    value: openApiSpec
  }
}

resource apiPolicy 'Microsoft.ApiManagement/service/apis/policies@2022-08-01' = {
  parent: api
  name: 'policy'
  properties: {
    format: 'rawxml'
    value: loadTextContent('../configs/policies/default.xml')
  }
}

resource apiSubscription 'Microsoft.ApiManagement/service/subscriptions@2022-08-01' = {
  parent: apim
  name: apiSubscriptionName
  properties: {
    allowTracing: false
    displayName: apiSubscriptionDisplayName
    scope: '/apis'
    state: 'active'
  }
}

module subscriptionKeySecret '../../../_modules/keyVaultSecret.bicep' = if (shouldExportSubscriptionKey) {
  name: '${apiName}-subscription-key-secret'
  params: {
    keyVaultName: subscriptionKeyVaultName
    secretName: subscriptionKeySecretName
    secretValue: apiSubscription.listSecrets().primaryKey
  }
}

output apiNameOut string = api.name
