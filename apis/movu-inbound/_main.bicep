targetScope = 'resourceGroup'

param apimServiceName string
param apiName string = 'movu-inbound'
param apiDisplayName string = 'Movu-Inbound'
param apiPath string = 'movu-inbound'
param backendName string = '${apiName}-backend'
param backendUrl string = 'http://172.28.2.22:5000'
param webhookLogicAppName string
param webhookLogicAppResourceGroupName string
param openApiSpec string

var webhookCallbackUrl = listCallbackUrl(resourceId(webhookLogicAppResourceGroupName, 'Microsoft.Logic/workflows/triggers', webhookLogicAppName, 'manual'), '2019-05-01').value

module backends './modules/backends.bicep' = {
  name: 'backends'
  params: {
    apimServiceName: apimServiceName
    backendName: backendName
    backendUrl: backendUrl
  }
}

module api './modules/api.bicep' = {
  name: 'api'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    apiDisplayName: apiDisplayName
    apiPath: apiPath
    openApiSpec: openApiSpec
    defaultPolicyXml: loadTextContent('./configs/policies/default.xml')
  }
  dependsOn: [
    backends
  ]
}

module opGetOrderById './modules/operations/Generic.bicep' = {
  name: 'opGetOrderById'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'get-orders'
    displayName: 'Get Order By Id'
    method: 'GET'
    urlTemplate: '/api/v3/orders/{id}'
    policyXml: loadTextContent('./configs/policies/GetOrder.xml')
    templateParameters: [
      {
        name: 'id'
        required: true
        type: 'string'
      }
    ]
    responses: [
      {
        statusCode: 200
        description: 'OK'
      }
      {
        statusCode: 400
        description: 'Bad Request'
      }
      {
        statusCode: 404
        description: 'Not Found'
      }
    ]
  }
  dependsOn: [ api ]
}

module opWebhook './modules/operations/Generic.bicep' = {
  name: 'opWebhook'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'webhook'
    displayName: 'Webhook'
    method: 'POST'
    urlTemplate: '/Webhook'
    policyXml: replace(loadTextContent('./configs/policies/Webhook.xml'), '__WEBHOOK_CALLBACK_URL__', webhookCallbackUrl)
    templateParameters: []
    responses: [
      {
        statusCode: 202
        description: 'Accepted'
      }
    ]
  }
  dependsOn: [ api ]
}
