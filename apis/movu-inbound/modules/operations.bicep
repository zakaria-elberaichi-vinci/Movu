param apiName string
param apimServiceName string

module webhook 'operations/webhook.bicep' = {
  name: '${deployment().name}_${toLower(apiName)}_webhook'
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'Webhook'
  }
}
