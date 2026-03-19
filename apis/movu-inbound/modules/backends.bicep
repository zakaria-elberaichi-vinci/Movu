targetScope = 'resourceGroup'

param apimServiceName string
param backendName string
param backendUrl string

resource apim 'Microsoft.ApiManagement/service@2022-08-01' existing = {
  name: apimServiceName
}

resource backend 'Microsoft.ApiManagement/service/backends@2022-08-01' = {
  parent: apim
  name: backendName
  properties: {
    protocol: 'http'
    url: backendUrl
  }
}
