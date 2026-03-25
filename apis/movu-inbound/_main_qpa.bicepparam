using './_main.bicep'

param apimServiceName = 'apim-appint-qpa-we'
param apiName = 'movu-inbound'
param apiDisplayName = 'Movu-Inbound'
param apiPath = 'movu-inbound'
param backendUrl = 'http://172.28.2.22:5000'
param webhookLogicAppName = 'la-appint-qpa-we-rcv-movu-inbound'
param webhookLogicAppResourceGroupName = 'rg-appint-qpa-we-lw-common'
param openApiSpec = loadTextContent('./configs/_openapi.json')
