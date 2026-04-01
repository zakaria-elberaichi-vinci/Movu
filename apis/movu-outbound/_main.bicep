targetScope = 'resourceGroup'

param apimServiceName string
param apiName string = 'movu-outbound'
param apiDisplayName string = 'Movu-Outbound'
param apiPath string = 'movu-outbound'
param subscriptionKeyVaultName string = ''
param subscriptionKeySecretName string = 'movu-apim-subscription-key'
param openApiSpec string

var patchOrderPolicyXml = replace(
  replace(
    loadTextContent('./configs/policies/PatchOrder.xml'),
    '__PATCH_ORDER_NOT_FOUND_BODY__',
    loadTextContent('./configs/policy-snippets/PatchOrder.NotFoundBody.xml')
  ),
  '__PATCH_ORDER_OUTBOUND_BODY__',
  loadTextContent('./configs/policy-snippets/PatchOrder.OutboundBody.xml')
)

var postOrdersPolicyXml = replace(
  loadTextContent('./configs/policies/PostOrders.xml'),
  '__POST_ORDERS_OUTBOUND_BODY__',
  loadTextContent('./configs/policy-snippets/PostOrders.OutboundBody.xml')
)

module api './modules/api.bicep' = {
  name: '${apiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    apiDisplayName: apiDisplayName
    apiPath: apiPath
    openApiSpec: openApiSpec
    subscriptionKeyVaultName: subscriptionKeyVaultName
    subscriptionKeySecretName: subscriptionKeySecretName
  }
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
    policyXml: patchOrderPolicyXml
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
    policyXml: postOrdersPolicyXml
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
