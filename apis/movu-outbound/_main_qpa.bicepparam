using '_main.bicep'

param apimServiceName = 'apim-appint-qpa-we'
param keyVaultName = 'kv-appint-qpa-we'
param apiPathName = 'movu-outbound'
param apiDisplayName = 'Movu-Outbound'
param subscriptionKeyVaultName = 'kv-appint-qpa-we'
param subscriptionKeySecretName = 'movu-outbound-apim-subscription-key'

param identity = {
  userassigned: {
    name: 'uami-appint-qpa-we-infra'
    resourceGroup: 'rg-appint-qpa-we-infra'
  }
}

param namedValuesConfig = [
  {
    name: 'environment'
    secret: false
    value: 'Qpa'
  }
]

param backendsConfig = [
  {
    name: 'movu-outbound-backend'
    protocol: 'http'
    url: 'http://172.28.2.22:5000'
  }
]
