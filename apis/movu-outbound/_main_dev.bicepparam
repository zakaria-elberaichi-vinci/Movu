using './_main.bicep'

param apimServiceName = 'apim-appint-dev-we'
param apiName = 'movu-outbound'
param apiDisplayName = 'Movu-Outbound'
param apiPath = 'movu-outbound'
param backendUrl = 'http://172.28.2.22:5000'
param subscriptionKeyVaultName = 'kv-appint-dev-we'
param subscriptionKeySecretName = 'movu-apim-subscription-key'
param openApiSpec = loadTextContent('./configs/_openapi.json')
