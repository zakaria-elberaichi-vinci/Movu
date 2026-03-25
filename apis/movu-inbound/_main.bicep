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

