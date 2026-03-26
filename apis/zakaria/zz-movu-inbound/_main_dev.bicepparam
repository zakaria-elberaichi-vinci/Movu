using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param apiName = 'movu-temp-inbound'
param apiDisplayName = 'Movu-Temp-Inbound'
param apiPath = 'movu-temp-inbound'
param orchestratorLogicAppName = 'la-appint-dev-we-standard-lw'
param orchestratorLogicAppResourceGroupName = 'rg-appint-dev-we-lw'
param openApiSpec = loadTextContent('./configs/_openapi.json')
