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

// 4 opérations
module opGetOrder './modules/operations/GetOrder.bicep' = {
  name: 'opGetOrder'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'get-order'
    displayName: 'Get Order'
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
  }
  dependsOn: [ api ]
}

module opPatchOrder './modules/operations/patchorder.bicep' = {
  name: 'opPatchOrder'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'patch-order'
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
  }
  dependsOn: [ api ]
}

module opPostOrders './modules/operations/postorder.bicep' = {
  name: 'opPostOrders'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'post-orders'
    displayName: 'Post Orders'
    method: 'POST'
    urlTemplate: '/api/v3/orders'
    policyXml: loadTextContent('./configs/policies/PostOrders.xml')
    templateParameters: []
  }
  dependsOn: [ api ]
}

module opPostOrderLines './modules/operations/PostOrderLines.bicep' = {
  name: 'opPostOrderLines'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'post-orderlines'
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
  }
  dependsOn: [ api ]
}
