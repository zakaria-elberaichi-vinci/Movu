targetScope = 'resourceGroup'

param apimServiceName string
param apiName string = 'movu-temp'
param apiDisplayName string = 'Movu-Temp'

param apiPath string = 'movu-temp'


param backendName string = '${apiName}-backend'

param backendUrl string = 'http://172.28.2.22:5000'


param openApiSpec string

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


module opGetWebhook './modules/operations/GetWebhook.bicep' = {
  name: 'opGetWebhook'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'get-webhook'
    displayName: 'Get Webhook'
    method: 'GET'
    urlTemplate: '/api/v1/webhook'
    policyXml: loadTextContent('./configs/policies/GetWebhook.xml')
    templateParameters: []
  }
  dependsOn: [ api ]
}


module opPutWebhookById './modules/operations/PutWebhook.bicep' = {
  name: 'opPutWebhookById'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'put-webhook'
    displayName: 'Put Webhook'
    method: 'PUT'
    urlTemplate: '/api/v1/webhook/{id}'
    policyXml: loadTextContent('./configs/policies/PutWebhook.xml')
    templateParameters: [
      {
        name: 'id'
        required: true
        type: 'string'
      }
    ]
  }
  dependsOn: [ api ]
}

module opDeleteWebhookById './modules/operations/DeleteWebhook.bicep' = {
  name: 'opDeleteWebhookById'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'delete-webhook'
    displayName: 'Delete Webhook'
    method: 'DELETE'
    urlTemplate: '/api/v1/webhook/{id}'
    policyXml: loadTextContent('./configs/policies/DeleteWebhook.xml')
    templateParameters: [
      {
        name: 'id'
        required: true
        type: 'string'
      }
    ]
  }
  dependsOn: [ api ]
}

module opPostWebhookRegister './modules/operations/PostWebhook.bicep' = {
  name: 'opPostWebhookRegister'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'post-webhook'
    displayName: 'Post Webhook Register'
    method: 'POST'
    urlTemplate: '/api/v1/webhook/register'
    policyXml: loadTextContent('./configs/policies/PostWebhook.xml')
    templateParameters: []
  }
  dependsOn: [ api ]
}
