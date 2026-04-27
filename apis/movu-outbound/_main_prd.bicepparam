using '_main.bicep'

param apimServiceName = 'apim-appint-prd-ne'
param keyVaultName = 'kv-appint-prd-ne'
param apiPathName = 'movu-outbound'
param apiDisplayName = 'Movu-Outbound'
param subscriptionKeyVaultName = 'kv-appint-prd-ne'
param subscriptionKeySecretName = 'movu-outbound-apim-subscription-key'

param identity = {
  userassigned: {
    name: 'uami-appint-prd-ne-infra'
    resourceGroup: 'rg-appint-prd-ne-infra'
  }
}

param namedValuesConfig = [
  {
    name: 'environment'
    secret: false
    value: 'Prd'
  }
]

param backendsConfig = [
  {
    name: 'movu-outbound-backend'
    protocol: 'http'
    url: 'http://172.28.2.22:5000'
  }
]
