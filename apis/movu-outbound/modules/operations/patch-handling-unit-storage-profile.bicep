param apiName string
param apimServiceName string
param operationId string

resource existingApimService 'Microsoft.ApiManagement/service@2021-04-01-preview' existing = {
  name: apimServiceName
}

resource api 'Microsoft.ApiManagement/service/apis@2021-04-01-preview' existing = {
  name: apiName
  parent: existingApimService
}

resource operation 'Microsoft.ApiManagement/service/apis/operations@2021-04-01-preview' existing = {
  name: operationId
  parent: api
}

resource operationPolicy 'Microsoft.ApiManagement/service/apis/operations/policies@2021-04-01-preview' = {
  name: 'policy'
  parent: operation
  properties: {
    format: 'rawxml'
    value: loadTextContent('../../configs/policies/PatchHandlingUnitStorageProfile.xml')
  }
}
