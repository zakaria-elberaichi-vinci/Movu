using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'

param apiName = 'movu-temp'
param apiDisplayName = 'Movu-Temp'
param apiPath = 'movu-temp'

param backendUrl = 'http://172.28.2.22:5000'

param openApiSpec = loadTextContent('./configs/_openapi.json')
