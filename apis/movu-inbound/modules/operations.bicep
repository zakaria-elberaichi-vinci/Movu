param apiName string
param apimServiceName string

module webhook 'operations/webhook.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_webhook', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'Webhook'
  }
}
