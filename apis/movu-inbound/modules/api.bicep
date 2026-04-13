param apimServiceName string
param apiDisplayName string
param apiPath string

resource api 'Microsoft.ApiManagement/service/apis@2024-06-01-preview' = {
  name: '${apimServiceName}/${toLower(replace(apiDisplayName, ' ', ''))}'
  properties: {
    displayName: apiDisplayName
    format: 'openapi+json'
    isCurrent: true
    path: apiPath
    subscriptionRequired: false
    value: loadTextContent('../configs/_openapi.json')
  }
}

resource apiAllOperationsPolicy 'Microsoft.ApiManagement/service/apis/policies@2021-08-01' = {
  name: 'policy'
  parent: api
  properties: {
    format: 'rawxml'
    value: loadTextContent('../configs/policies/default.xml')
  }
}

output apiName string = toLower(replace(apiDisplayName, ' ', ''))
