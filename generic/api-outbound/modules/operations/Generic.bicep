targetScope = 'resourceGroup'

param apimServiceName string
param apiName string
param operationName string
param displayName string
param method string
param urlTemplate string
param policyXml string = ''
param templateParameters array = []
param responses array = []

resource apim 'Microsoft.ApiManagement/service@2022-08-01' existing = {
  name: apimServiceName
}

resource api 'Microsoft.ApiManagement/service/apis@2022-08-01' existing = {
  parent: apim
  name: apiName
}

resource operation 'Microsoft.ApiManagement/service/apis/operations@2022-08-01' = {
  parent: api
  name: operationName
  properties: {
    displayName: displayName
    method: method
    urlTemplate: urlTemplate
    templateParameters: templateParameters
    responses: responses
  }
}

resource operationPolicy 'Microsoft.ApiManagement/service/apis/operations/policies@2022-08-01' = if (!empty(policyXml)) {
  parent: operation
  name: 'policy'
  properties: {
    format: 'rawxml'
    value: policyXml
  }
}

