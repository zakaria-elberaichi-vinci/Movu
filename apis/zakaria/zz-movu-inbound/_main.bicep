targetScope = 'resourceGroup'

param apimServiceName string
param apiName string
param apiDisplayName string
param apiPath string
param orchestratorLogicAppName string
param orchestratorLogicAppResourceGroupName string
param orchestratorWorkflowName string = 'orchestrator-http'
param orchestratorTriggerName string = 'manual'
param openApiSpec string

var webhookCallbackUrl = replace(listCallbackUrl(resourceId(orchestratorLogicAppResourceGroupName, 'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers', orchestratorLogicAppName, 'runtime', 'workflow', 'management', orchestratorWorkflowName, orchestratorTriggerName), '2023-01-01').value, '&', '&amp;')

module api './modules/api.bicep' = {
  name: '${apiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    apiDisplayName: apiDisplayName
    apiPath: apiPath
    openApiSpec: openApiSpec
    defaultPolicyXml: loadTextContent('./configs/policies/default.xml')
  }
}

module opGetOrderById './modules/operations/Generic.bicep' = {
  name: '${apiName}-opGetOrderById'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'GetOrderById'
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
  name: '${apiName}-opWebhook'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'Webhook'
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
