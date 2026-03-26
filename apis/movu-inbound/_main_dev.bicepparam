using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param backendUrl = 'http://172.28.2.22:5000'
param orchestratorLogicAppName = 'la-appint-dev-we-standard-movu'
param orchestratorLogicAppResourceGroupName = 'rg-appint-dev-we-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
