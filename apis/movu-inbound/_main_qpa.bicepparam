using '_main.bicep'

param apimServiceName = 'apim-appint-qpa-we'
param keyVaultName = 'kv-appint-qpa-we'
param apiPathName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param subscriptionKeyVaultName = 'kv-appint-qpa-we'
param subscriptionKeySecretName = 'movu-inbound-apim-subscription-key'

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

param namedValuesLogicAppUrlsConfig = [
  {
    name: 'movu-inbound-receiver-webhook-url'
    logicAppResourceGroup: 'rg-appint-qpa-we-lw'
    logicAppName: 'la-appint-qpa-we-rcv-lw-mesh-partner-webhook'
    triggerName: 'ReceivePartnerWebhook'
  }
]

param backendsConfig = []
