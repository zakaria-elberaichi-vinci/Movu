using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param receiverLogicAppName = 'la-appint-dev-we-rcv-lw-mesh-partner-webhook'
param receiverLogicAppResourceGroupName = 'rg-appint-dev-we-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
