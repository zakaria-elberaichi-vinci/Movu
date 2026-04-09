param apiName string
param apimServiceName string

module getOrders 'operations/get-orders.bicep' = {
  name: '${deployment().name}_${toLower(apiName)}_getorders'
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'GetOrders'
  }
}

module getOrderById 'operations/get-order-by-id.bicep' = {
  name: '${deployment().name}_${toLower(apiName)}_getorderbyid'
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'GetOrderById'
  }
}

module patchOrder 'operations/patch-order.bicep' = {
  name: '${deployment().name}_${toLower(apiName)}_patchorder'
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'PatchOrder'
  }
}

module postOrders 'operations/post-orders.bicep' = {
  name: '${deployment().name}_${toLower(apiName)}_postorders'
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'UpsertOrder'
  }
}

module postOrderLines 'operations/post-order-lines.bicep' = {
  name: '${deployment().name}_${toLower(apiName)}_postorderlines'
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'PostOrderLines'
  }
}
