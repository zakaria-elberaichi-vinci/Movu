targetScope = 'resourceGroup'

param apimServiceName string
param apiName string = 'movu-outbound'
param apiDisplayName string = 'Movu-Outbound'
param apiPath string = 'movu-outbound'
param backendName string = '${apiName}-backend'
param backendUrl string = 'http://172.28.2.22:5000'
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = 'movu-apim-subscription-key'
param openApiSpec string

module backends './modules/backends.bicep' = {
  name: '${apiName}-backends'
  params: {
    apimServiceName: apimServiceName
    backendName: backendName
    backendUrl: backendUrl
  }
}

module api './modules/api.bicep' = {
  name: '${apiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    apiDisplayName: apiDisplayName
    apiPath: apiPath
    openApiSpec: openApiSpec
    defaultPolicyXml: loadTextContent('./configs/policies/default.xml')
    subscriptionKeyVaultName: subscriptionKeyVaultName
    subscriptionKeySecretName: subscriptionKeySecretName
  }
  dependsOn: [
    backends
  ]
}

module opGetOrders './modules/operations/Generic.bicep' = {
  name: '${apiName}-opGetOrders'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'GetOrders'
    displayName: 'Get Orders'
    method: 'GET'
    urlTemplate: '/api/v3/orders'
    policyXml: loadTextContent('./configs/policies/GetOrder.xml')
    responses: [
      {
        statusCode: 200
        description: 'OK'
      }
      {
        statusCode: 400
        description: 'Bad Request'
      }
    ]
  }
  dependsOn: [ api ]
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

module opPatchOrder './modules/operations/Generic.bicep' = {
  name: '${apiName}-opPatchOrder'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'PatchOrder'
    displayName: 'Patch Order'
    method: 'PATCH'
    urlTemplate: '/api/v3/orders/{id}'
    policyXml: loadTextContent('./configs/policies/PatchOrder.xml')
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

module opPostOrders './modules/operations/Generic.bicep' = {
  name: '${apiName}-opPostOrders'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'UpsertOrder'
    displayName: 'Post Orders'
    method: 'POST'
    urlTemplate: '/api/v3/orders'
    policyXml: loadTextContent('./configs/policies/PostOrders.xml')
    responses: [
      {
        statusCode: 201
        description: 'Created'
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

module opPostOrderLines './modules/operations/Generic.bicep' = {
  name: '${apiName}-opPostOrderLines'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'PostOrderLines'
    displayName: 'Post OrderLines'
    method: 'POST'
    urlTemplate: '/api/v3/orders/{id}/orderlines'
    policyXml: loadTextContent('./configs/policies/PostOrderLines.xml')
    templateParameters: [
      {
        name: 'id'
        required: true
        type: 'string'
      }
    ]
    responses: [
      {
        statusCode: 201
        description: 'Created'
      }
      {
        statusCode: 400
        description: 'Bad Request'
      }
      {
        statusCode: 404
        description: 'Not Found'
      }
      {
        statusCode: 409
        description: 'Conflict'
      }
    ]
  }
  dependsOn: [ api ]
}
