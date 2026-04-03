using './_main.bicep'

param apimServiceName = 'apim-appint-prd-ne'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param receiverLogicAppName = 'la-appint-prd-ne-rcv-lw-mesh-partner-webhook'
param receiverLogicAppResourceGroupName = 'rg-appint-prd-ne-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
