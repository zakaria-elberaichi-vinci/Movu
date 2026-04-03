using './_main.bicep'

param apimServiceName = 'apim-appint-qpa-we'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param receiverLogicAppName = 'la-appint-qpa-we-rcv-lw-mesh-partner-webhook'
param receiverLogicAppResourceGroupName = 'rg-appint-qpa-we-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
