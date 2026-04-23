param environment string

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.7-preview' = {
  name: '${deployment().name}_shared'
  params: {
    env: environment
  }
}

module serviceBusTopics 'modules/servicebus-mesh.bicep' = {
  name: '${deployment().name}_sbt'
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
  }
}
