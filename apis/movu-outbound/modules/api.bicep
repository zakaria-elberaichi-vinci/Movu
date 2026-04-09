param apimServiceName string
param apiDisplayName string
param apiPath string
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = 'movu-apim-subscription-key'

var shouldExportSubscriptionKey = !empty(subscriptionKeyVaultName)

resource apim 'Microsoft.ApiManagement/service@2024-06-01-preview' existing = {
  name: apimServiceName
}

resource api 'Microsoft.ApiManagement/service/apis@2024-06-01-preview' = {
  name: '${apimServiceName}/${toLower(replace(apiDisplayName, ' ', ''))}'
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
  name: 'movu-subscription'
  properties: {
    allowTracing: false
    displayName: 'Movu Subscription'
    scope: '/apis'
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

output apiName string = toLower(replace(apiDisplayName, ' ', ''))
