using './_main.bicep'

param apimServiceName = 'apim-appint-qpa-we'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param orchestratorLogicAppName = 'la-appint-qpa-we-standard-movu'
param orchestratorLogicAppResourceGroupName = 'rg-appint-qpa-we-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
