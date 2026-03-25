param serviceBusNamespaceName string
param logicAppName string
param location string = resourceGroup().location

var serviceBusConnectionName = '${logicAppName}-con-sb'
var blobConnectionName = '${logicAppName}-con-blob'

resource blobConnection 'Microsoft.Web/connections@2016-06-01' = {
  name: blobConnectionName
  location: location
  properties: {
    displayName: blobConnectionName
    customParameterValues: {}
    parameterValueSet: {
      name: 'managedIdentityAuth'
      values: {}
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureblob')
    }
  }
}

resource serviceBusConnection 'Microsoft.Web/connections@2016-06-01' = {
  name: serviceBusConnectionName
  location: location
  properties: {
    displayName: serviceBusConnectionName
    customParameterValues: {}
    parameterValueSet: {
      name: 'managedIdentityAuth'
      values: {
        namespaceEndpoint: {
          value: 'sb://${serviceBusNamespaceName}.servicebus.windows.net/'
        }
      }
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'servicebus')
    }
    testLinks: []
  }
}

output blobConnectionName string = blobConnection.name
output serviceBusConnectionName string = serviceBusConnection.name
