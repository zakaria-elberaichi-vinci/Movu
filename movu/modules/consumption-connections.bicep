param serviceBusNamespaceName string
param serviceBusResourceGroupName string
param logicAppName string
param location string = resourceGroup().location

var serviceBusConnectionName = '${logicAppName}-con-sb'
var blobConnectionName = '${logicAppName}-con-blob'

resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2024-01-01' existing = {
  name: serviceBusNamespaceName
  scope: resourceGroup(subscription().subscriptionId, serviceBusResourceGroupName)
}

resource serviceBusRootManageSharedAccessKey 'Microsoft.ServiceBus/namespaces/AuthorizationRules@2024-01-01' existing = {
  name: 'RootManageSharedAccessKey'
  parent: serviceBusNamespace
}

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
      name: 'connectionstringauth'
      values: {
        connectionString: {
          value: serviceBusRootManageSharedAccessKey.listKeys().primaryConnectionString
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
