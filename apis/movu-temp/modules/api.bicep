targetScope = 'resourceGroup'

param apimServiceName string
param apiName string
param apiDisplayName string
param apiPath string
param openApiSpec string
param defaultPolicyXml string

resource apim 'Microsoft.ApiManagement/service@2022-08-01' existing = {
  name: apimServiceName
}

resource api 'Microsoft.ApiManagement/service/apis@2022-08-01' = {
  parent: apim
  name: apiName
  properties: {
    displayName: apiDisplayName
    path: apiPath
    protocols: [
      'https'
    ]
    subscriptionRequired: true

    // Import OpenAPI
    format: 'openapi+json'
    value: openApiSpec
  }
}

resource apiPolicy 'Microsoft.ApiManagement/service/apis/policies@2022-08-01' = {
  parent: api
  name: 'policy'
  properties: {
    format: 'rawxml'
    value: defaultPolicyXml
  }
}

output apiNameOut string = api.name
