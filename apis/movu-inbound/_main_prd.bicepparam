using '_main.bicep'

param apimServiceName = 'apim-appint-prd-ne'
param keyVaultName = 'kv-appint-prd-ne'
param apiPathName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param subscriptionKeyVaultName = 'kv-appint-prd-ne'
param subscriptionKeySecretName = 'movu-inbound-apim-subscription-key'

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

param namedValuesLogicAppUrlsConfig = [
  {
    name: 'movu-inbound-receiver-webhook-url'
    logicAppResourceGroup: 'rg-appint-prd-ne-lw'
    logicAppName: 'la-appint-prd-ne-rcv-lw-mesh-partner-webhook'
    triggerName: 'ReceivePartnerWebhook'
  }
]

param backendsConfig = []
