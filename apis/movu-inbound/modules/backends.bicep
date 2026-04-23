param apimServiceName string
param backendsConfig array

resource existingApimService 'Microsoft.ApiManagement/service@2021-04-01-preview' existing = {
  name: apimServiceName
}

resource backend 'Microsoft.ApiManagement/service/backends@2021-08-01' = [for backend in backendsConfig: {
  parent: existingApimService
  name: backend.name
  properties: {
    url: backend.url
    protocol: backend.protocol
  }
}]
