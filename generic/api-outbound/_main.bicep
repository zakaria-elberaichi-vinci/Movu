targetScope = 'resourceGroup'

param apimServiceName string
param customerName string = 'customer'
param customerDisplayName string = 'Customer'
param apiName string = ''
param apiDisplayName string = ''
param apiPath string = ''
param backendName string = ''
param backendUrl string = 'http://172.28.2.22:5000'
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = ''
param openApiSpec string = ''

var resolvedApiName = empty(apiName) ? '${customerName}-outbound' : apiName
var resolvedApiDisplayName = empty(apiDisplayName) ? '${customerDisplayName}-Outbound' : apiDisplayName
var resolvedApiPath = empty(apiPath) ? '${customerName}-outbound' : apiPath
var resolvedBackendName = empty(backendName) ? '${resolvedApiName}-backend' : backendName
var resolvedSubscriptionKeySecretName = empty(subscriptionKeySecretName) ? '${customerName}-apim-subscription-key' : subscriptionKeySecretName
var resolvedOpenApiSpec = empty(openApiSpec)
  ? replace(
      replace(
        loadTextContent('./configs/_openapi.json'),
        '__CUSTOMER_DISPLAY_NAME__',
        customerDisplayName
      ),
      '__CUSTOMER_NAME__',
      customerName
    )
  : openApiSpec

module backends './modules/backends.bicep' = {
  name: '${resolvedApiName}-backends'
  params: {
    apimServiceName: apimServiceName
    backendName: resolvedBackendName
    backendUrl: backendUrl
  }
}

module api './modules/api.bicep' = {
  name: '${resolvedApiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
    apiDisplayName: resolvedApiDisplayName
    apiPath: resolvedApiPath
    openApiSpec: resolvedOpenApiSpec
    defaultPolicyXml: loadTextContent('./configs/policies/default.xml')
    subscriptionKeyVaultName: subscriptionKeyVaultName
    subscriptionKeySecretName: resolvedSubscriptionKeySecretName
    apiSubscriptionName: '${customerName}-subscription'
    apiSubscriptionDisplayName: '${customerDisplayName} Subscription'
  }
  dependsOn: [
    backends
  ]
}

module opGetOrders './modules/operations/Generic.bicep' = {
  name: '${resolvedApiName}-opGetOrders'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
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
  name: '${resolvedApiName}-opGetOrderById'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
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
  name: '${resolvedApiName}-opPatchOrder'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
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
  name: '${resolvedApiName}-opPostOrders'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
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
  name: '${resolvedApiName}-opPostOrderLines'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
    operationName: 'PostOrderLines'
    displayName: 'Post OrderLines'
    method: 'POST'
    urlTemplate: '/api/v3/orders/{id}/orderlines'
    policyXml: loadTextContent('./configs/policies/PostOrderlines.xml')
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