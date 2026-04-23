param apiName string
param apimServiceName string

module getOrders 'operations/get-orders.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_getorders', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'GetOrders'
  }
}

module getOrderById 'operations/get-order-by-id.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_getorderbyid', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'GetOrderById'
  }
}

module patchOrder 'operations/patch-order.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_patchorder', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'PatchOrder'
  }
}

module postOrders 'operations/post-orders.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_postorders', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'UpsertOrder'
  }
}

module postOrderLines 'operations/post-order-lines.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_postorderlines', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'PostOrderLines'
  }
}

module cancelOrderLine 'operations/cancel-order-line.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_cancelorderline', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'CancelOrderLine'
  }
}

module patchHandlingUnitStorageProfile 'operations/patch-handling-unit-storage-profile.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_patchhandlingunitstorageprofile', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'PatchHandlingUnitStorageProfile'
  }
}

module getHandlingUnits 'operations/get-handling-units.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_gethandlingunits', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'GetHandlingUnits'
  }
}

module getHandlingUnitById 'operations/get-handling-unit-by-id.bicep' = {
  name: take('${deployment().name}_${toLower(apiName)}_gethandlingunitbyid', 64)
  params: {
    apiName: apiName
    apimServiceName: apimServiceName
    operationId: 'GetHandlingUnitById'
  }
}
