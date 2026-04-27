using '_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param keyVaultName = 'kv-appint-dev-we'
param apiPathName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param subscriptionKeyVaultName = 'kv-appint-dev-we'
param subscriptionKeySecretName = 'movu-inbound-apim-subscription-key'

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

param namedValuesLogicAppUrlsConfig = [
  {
    name: 'movu-inbound-receiver-webhook-url'
    logicAppResourceGroup: 'rg-appint-dev-we-lw'
    logicAppName: 'la-appint-dev-we-rcv-lw-mesh-partner-webhook'
    triggerName: 'ReceivePartnerWebhook'
  }
]

param backendsConfig = []
