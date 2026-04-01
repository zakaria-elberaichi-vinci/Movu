targetScope = 'resourceGroup'

param apimServiceName string
param customerName string = 'customer'
param customerDisplayName string = 'Customer'
param apiName string = ''
param apiDisplayName string = ''
param apiPath string = ''
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = ''
param openApiSpec string = ''

var resolvedApiName = empty(apiName) ? '${customerName}-outbound' : apiName
var resolvedApiDisplayName = empty(apiDisplayName) ? '${customerDisplayName}-Outbound' : apiDisplayName
var resolvedApiPath = empty(apiPath) ? '${customerName}-outbound' : apiPath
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

module api './modules/api.bicep' = {
  name: '${resolvedApiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
    apiDisplayName: resolvedApiDisplayName
    apiPath: resolvedApiPath
    openApiSpec: resolvedOpenApiSpec
    subscriptionKeyVaultName: subscriptionKeyVaultName
    subscriptionKeySecretName: resolvedSubscriptionKeySecretName
    apiSubscriptionName: '${customerName}-subscription'
    apiSubscriptionDisplayName: '${customerDisplayName} Subscription'
  }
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
    ]
  }
  dependsOn: [ api ]
}
