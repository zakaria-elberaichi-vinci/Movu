using './_main.bicep'

param apimServiceName = 'apim-appint-qpa-we'
param apiName = 'movu-outbound'
param apiDisplayName = 'Movu-Outbound'
param apiPath = 'movu-outbound'
param openApiSpec = loadTextContent('./configs/_openapi.json')
