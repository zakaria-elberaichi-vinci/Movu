// parameters
param EventGrid object
param ServiceBus object
param LaDefinition object
param KeyVault object
param createSqlConnection bool = false

param location string = resourceGroup().location

// --- [ Variables ] ---
var logicAppName = LaDefinition.information.logicAppName
var eventGridPublishConnectionName = '${logicAppName}-con-eg-publish'
var serviceBusConnectionName = '${logicAppName}-sb-con-send'
var blobConnectionName = '${logicAppName}-con-blob'
var keyVaultConnectionName = '${logicAppName}-con-kv'
var sqlConnectionName = '${logicAppName}-con-sql'

// --- [ Existing Resources ] ---
resource existing_infra_eventgrid 'Microsoft.EventGrid/topics@2022-06-15' existing = {
  name: EventGrid.information.name
  scope: resourceGroup(EventGrid.information.resourceGroup)
}

resource con_blob_storage 'Microsoft.Web/connections@2016-06-01' = {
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

resource con_eventgrid_publish 'Microsoft.Web/connections@2016-06-01' = {
  name: eventGridPublishConnectionName
  location: location
  properties: {
    displayName: eventGridPublishConnectionName
    customParameterValues: {}
    parameterValues: {
      endpoint: reference(existing_infra_eventgrid.id, '2018-01-01').endpoint
      api_key: listKeys(existing_infra_eventgrid.id, '2018-01-01').key1
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureeventgridpublish')
      type: 'Microsoft.Web/locations/managedApis'
    }
    testLinks: []
  }
}

resource con_servicebus_publish 'Microsoft.Web/connections@2016-06-01' = {
  name: serviceBusConnectionName
  location: location
  properties: {
    displayName: serviceBusConnectionName
    customParameterValues: {}
    parameterValueSet: {
      name: 'managedIdentityAuth'
      values: {
        namespaceEndpoint: {
          value: 'sb://${ServiceBus.information.name}.servicebus.windows.net/'
        }
      }
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'servicebus')
    }
    testLinks: []
  }
}
resource con_keyvault 'Microsoft.Web/connections@2016-06-01' = {
  name: keyVaultConnectionName
  location: location
  properties: {
    displayName: keyVaultConnectionName
    authenticatedUser: {}
    parameterValueSet: {
      name: 'oauthMI'
      values: {
        vaultName: {
          value: KeyVault.information.name
        }
      }
    }
    customParameterValues: {}
    api: {
      name: 'keyvault'
      displayName: keyVaultConnectionName
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'keyvault')
      type: 'Microsoft.Web/locations/managedApis'
    }
    testLinks: []
  }
}

resource con_sql 'Microsoft.Web/connections@2016-06-01' = if (createSqlConnection) {
  name: sqlConnectionName
  location: location
  properties: {
    displayName: sqlConnectionName
    customParameterValues: {}
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'sql')
      type: 'Microsoft.Web/locations/managedApis'
    }
    parameterValueSet: {
      name: 'oauthMI'
      values: {}
    }
  }
}

output Information object = {
  EventGridPublishName: con_eventgrid_publish.name
  ServiceBusPublishName: con_servicebus_publish.name
  KeyVaultName: con_keyvault.name
  BlobStorageName: con_blob_storage.name
  SqlName: createSqlConnection ? con_sql.name : 'Not created'
}
