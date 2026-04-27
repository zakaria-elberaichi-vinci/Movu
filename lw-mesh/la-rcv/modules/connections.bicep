param logicAppName string
param eventGrid object
param serviceBus object
param location string = resourceGroup().location

var eventGridPublishConnectionName = '${logicAppName}-con-eg-publish'
var serviceBusPublishConnectionName = '${logicAppName}-con-sb-publish'
var blobStorageConnectionName = '${logicAppName}-con-blob'

resource existingEventGridTopic 'Microsoft.EventGrid/topics@2022-06-15' existing = {
  name: eventGrid.information.name
  scope: resourceGroup(eventGrid.information.resourceGroup)
}

resource eventGridPublishConnection 'Microsoft.Web/connections@2016-06-01' = {
  name: eventGridPublishConnectionName
  location: location
  properties: {
    displayName: eventGridPublishConnectionName
    customParameterValues: {}
    parameterValues: {
      endpoint: existingEventGridTopic.properties.endpoint
      api_key: existingEventGridTopic.listKeys().key1
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureeventgridpublish')
      type: 'Microsoft.Web/locations/managedApis'
    }
    testLinks: []
  }
}

resource serviceBusPublishConnection 'Microsoft.Web/connections@2016-06-01' = {
  name: serviceBusPublishConnectionName
  location: location
  properties: {
    displayName: serviceBusPublishConnectionName
    customParameterValues: {}
    parameterValueSet: {
      name: 'managedIdentityAuth'
      values: {
        namespaceEndpoint: {
          value: 'sb://${serviceBus.information.name}.servicebus.windows.net/'
        }
      }
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'servicebus')
    }
    testLinks: []
  }
}

resource blobStorageConnection 'Microsoft.Web/connections@2016-06-01' = {
  name: blobStorageConnectionName
  location: location
  properties: {
    displayName: blobStorageConnectionName
    customParameterValues: {}
    parameterValueSet: {
      name: 'managedIdentityAuth'
      values: {}
    }
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureblob')
    }
    testLinks: []
  }
}

output information object = {
  eventGridPublishConnectionName: eventGridPublishConnection.name
  serviceBusPublishConnectionName: serviceBusPublishConnection.name
  blobStorageConnectionName: blobStorageConnection.name
}
