using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param orchestratorLogicAppName = 'la-appint-dev-we-standard-movu'
param orchestratorLogicAppResourceGroupName = 'rg-appint-dev-we-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
