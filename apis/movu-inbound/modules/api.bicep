param apimServiceName string
param apiDisplayName string
param apiPath string
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = 'movu-inbound-apim-subscription-key'

var shouldExportSubscriptionKey = !empty(subscriptionKeyVaultName)
var apiName = toLower(replace(apiDisplayName, ' ', ''))

resource apim 'Microsoft.ApiManagement/service@2024-06-01-preview' existing = {
  name: apimServiceName
}

resource api 'Microsoft.ApiManagement/service/apis@2024-06-01-preview' = {
  parent: apim
  name: apiName
  properties: {
    displayName: apiDisplayName
    format: 'openapi+json'
    isCurrent: true
    path: apiPath
    subscriptionRequired: true
    value: loadTextContent('../configs/_openapi.json')
  }
}

resource apiAllOperationsPolicy 'Microsoft.ApiManagement/service/apis/policies@2021-08-01' = {
  name: 'policy'
  parent: api
  properties: {
    format: 'rawxml'
    value: loadTextContent('../configs/policies/default.xml')
  }
}

resource apiSubscription 'Microsoft.ApiManagement/service/subscriptions@2022-08-01' = {
  parent: apim
  name: 'movu-inbound-subscription'
  properties: {
    allowTracing: false
    displayName: 'Movu Inbound API Subscription'
    scope: '/apis/${apiName}'
    state: 'active'
  }
}

module subscriptionKeySecret '../../../_modules/keyVaultSecret.bicep' = if (shouldExportSubscriptionKey) {
  name: take('${deployment().name}_subscription-key-secret', 64)
  params: {
    keyVaultName: subscriptionKeyVaultName
    secretName: subscriptionKeySecretName
    secretValue: apiSubscription.listSecrets().primaryKey
  }
}

output apiName string = apiName
