using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param apiName = 'movu-temp-outbound'
param apiDisplayName = 'Movu-Temp-Outbound'
param apiPath = 'movu-temp-outbound'
param backendUrl = 'http://172.28.2.22:5000'
param openApiSpec = loadTextContent('./configs/_openapi.json')
