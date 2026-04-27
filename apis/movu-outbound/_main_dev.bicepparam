using '_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param keyVaultName = 'kv-appint-dev-we'
param apiPathName = 'movu-outbound'
param apiDisplayName = 'Movu-Outbound'
param subscriptionKeyVaultName = 'kv-appint-dev-we'
param subscriptionKeySecretName = 'movu-outbound-apim-subscription-key'

param identity = {
  userassigned: {
    name: 'uami-appint-dev-we-infra'
    resourceGroup: 'rg-appint-dev-we-infra'
  }
}

param namedValuesConfig = [
  {
    name: 'environment'
    secret: false
    value: 'Dev'
  }
]

param backendsConfig = [
  {
    name: 'movu-outbound-backend'
    protocol: 'http'
    url: 'http://172.28.2.22:5000'
  }
]
