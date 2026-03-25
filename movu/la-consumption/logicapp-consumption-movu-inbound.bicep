param location string = resourceGroup().location
param resourceInfix string
param uamiResourceGroupName string
param userAssignedIdentityName string
param serviceBusNamespaceName string
param serviceBusResourceGroupName string
param rawStorageAccountName string
param notificationContainerName string
param inboundTopicName string

var logicAppName = 'la-${resourceInfix}-rcv-movu-inbound'
var workflowDefinition = {
  '$schema': 'https://schema.management.azure.com/providers/Microsoft.Logic/schemas/2016-06-01/workflowdefinition.json#'
  contentVersion: '1.0.0.0'
  parameters: {
    '$connections': {
      defaultValue: {}
      type: 'Object'
    }
    storageAccountName: {
      defaultValue: ''
      type: 'String'
    }
    notificationContainerName: {
      defaultValue: ''
      type: 'String'
    }
    inboundTopicName: {
      defaultValue: ''
      type: 'String'
    }
    domain: {
      defaultValue: 'movu'
      type: 'String'
    }
    service: {
      defaultValue: 'wmtord'
      type: 'String'
    }
    action: {
      defaultValue: 'inbound'
      type: 'String'
    }
    version: {
      defaultValue: '1'
      type: 'String'
    }
  }
  triggers: {
    manual: {
      type: 'Request'
      kind: 'Http'
      inputs: {
        schema: {
          type: 'object'
          properties: {
            notifications: {
              type: 'array'
              items: {
                type: 'object'
                properties: {
                  notificationType: {
                    type: 'string'
                  }
                  notificationId: {
                    type: 'string'
                  }
                  timeStamp: {
                    type: 'string'
                  }
                  contextType: {
                    type: 'string'
                  }
                  payload: {
                    type: 'object'
                  }
                }
              }
            }
          }
          required: [
            'notifications'
          ]
        }
      }
    }
  }
  actions: {
    Initialize_correlationId: {
      type: 'InitializeVariable'
      inputs: {
        variables: [
          {
            name: 'correlationId'
            type: 'string'
            value: '@coalesce(triggerOutputs()?[\'headers\']?[\'x-correlation-id\'], triggerOutputs()?[\'headers\']?[\'X-Correlation-Id\'], trigger().clientTrackingId, workflow()[\'run\'][\'name\'])'
          }
        ]
      }
      runAfter: {}
    }
    For_each_notification: {
      type: 'Foreach'
      foreach: '@triggerBody()?[\'notifications\']'
      runAfter: {
        Initialize_correlationId: [
          'SUCCEEDED'
        ]
      }
      actions: {
        Compose_orderId: {
          type: 'Compose'
          inputs: '@if(equals(items(\'For_each_notification\')?[\'notificationType\'], \'OrderLineCreated\'), items(\'For_each_notification\')?[\'payload\']?[\'order\'], items(\'For_each_notification\')?[\'payload\']?[\'id\'])'
        }
        If_supported_notification: {
          type: 'If'
          expression: '@and(or(equals(items(\'For_each_notification\')?[\'notificationType\'], \'OrderCreated\'), equals(items(\'For_each_notification\')?[\'notificationType\'], \'OrderLineCreated\')), not(empty(outputs(\'Compose_orderId\'))))'
          runAfter: {
            Compose_orderId: [
              'SUCCEEDED'
            ]
          }
          actions: {
            'Create_blob_(V2)': {
              type: 'ApiConnection'
              inputs: {
                host: {
                  connection: {
                    name: '@parameters(\'$connections\')[\'azureblob\'][\'connectionId\']'
                  }
                }
                method: 'post'
                path: '/v2/datasets/@{encodeURIComponent(encodeURIComponent(parameters(\'storageAccountName\')))}/files'
                queries: {
                  folderPath: '/@{parameters(\'notificationContainerName\')}/@{utcNow(\'yyyyMMdd\')}'
                  name: '@{concat(items(\'For_each_notification\')?[\'notificationId\'], \'.json\')}'
                  queryParametersSingleEncoded: true
                }
                body: '@string(items(\'For_each_notification\'))'
                headers: {
                  ReadFileMetadataFromServer: true
                }
              }
              runtimeConfiguration: {
                contentTransfer: {
                  transferMode: 'Chunked'
                }
              }
            }
            Send_message: {
              type: 'ApiConnection'
              runAfter: {
                'Create_blob_(V2)': [
                  'SUCCEEDED'
                ]
              }
              inputs: {
                host: {
                  connection: {
                    name: '@parameters(\'$connections\')[\'servicebus\'][\'connectionId\']'
                  }
                }
                method: 'post'
                path: '/@{encodeURIComponent(encodeURIComponent(parameters(\'inboundTopicName\')))}/messages'
                queries: {
                  systemProperties: 'None'
                }
                body: {
                  ContentData: '@{base64(concat(\'{\',\'\n\',\'"notificationType":"\',items(\'For_each_notification\')?[\'notificationType\'],\'",\',\'\n\',\'"notificationId":"\',items(\'For_each_notification\')?[\'notificationId\'],\'",\',\'\n\',\'"timeStamp":"\',items(\'For_each_notification\')?[\'timeStamp\'],\'",\',\'\n\',\'"contextType":"\',items(\'For_each_notification\')?[\'contextType\'],\'",\',\'\n\',\'"orderId":"\',outputs(\'Compose_orderId\'),\'",\',\'\n\',\'"blob-filename":"\',body(\'Create_blob_(V2)\')?[\'Name\'],\'",\',\'\n\',\'"blob-filepath":"\',body(\'Create_blob_(V2)\')?[\'Path\'],\'",\',\'\n\',\'"correlationId":"\',variables(\'correlationId\'),\'"\',\'\n\',\'}\'))}'
                  Properties: {
                    Domain: '@parameters(\'domain\')'
                    Service: '@parameters(\'service\')'
                    Action: '@parameters(\'action\')'
                    Version: '@parameters(\'version\')'
                    notificationType: '@items(\'For_each_notification\')?[\'notificationType\']'
                    orderId: '@outputs(\'Compose_orderId\')'
                    correlationId: '@variables(\'correlationId\')'
                  }
                }
              }
            }
          }
          else: {
            actions: {
              Compose_ignored_notification: {
                type: 'Compose'
                inputs: {
                  status: 'ignored'
                  notificationType: '@items(\'For_each_notification\')?[\'notificationType\']'
                  notificationId: '@items(\'For_each_notification\')?[\'notificationId\']'
                }
              }
            }
          }
        }
      }
    }
    Response: {
      type: 'Response'
      kind: 'Http'
      runAfter: {
        For_each_notification: [
          'SUCCEEDED'
        ]
      }
      inputs: {
        statusCode: 202
        body: {
          status: 'accepted'
          correlationId: '@variables(\'correlationId\')'
        }
      }
    }
  }
  outputs: {}
}

resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup(subscription().subscriptionId, uamiResourceGroupName)
}

module connections '../modules/consumption-connections.bicep' = {
  name: '${deployment().name}_consumption_connections'
  params: {
    logicAppName: logicAppName
    location: location
    serviceBusNamespaceName: serviceBusNamespaceName
    serviceBusResourceGroupName: serviceBusResourceGroupName
  }
}

resource workflow 'Microsoft.Logic/workflows@2019-05-01' = {
  name: logicAppName
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${userAssignedIdentity.id}': {}
    }
  }
  properties: {
    state: 'Enabled'
    definition: workflowDefinition
    parameters: {
      '$connections': {
        value: {
          azureblob: {
            connectionId: resourceId('Microsoft.Web/connections', connections.outputs.blobConnectionName)
            connectionName: connections.outputs.blobConnectionName
            connectionProperties: {
              authentication: {
                identity: userAssignedIdentity.id
                type: 'ManagedServiceIdentity'
              }
            }
            id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureblob')
          }
          servicebus: {
            connectionId: resourceId('Microsoft.Web/connections', connections.outputs.serviceBusConnectionName)
            connectionName: connections.outputs.serviceBusConnectionName
            id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'servicebus')
          }
        }
      }
      storageAccountName: {
        value: rawStorageAccountName
      }
      notificationContainerName: {
        value: notificationContainerName
      }
      inboundTopicName: {
        value: inboundTopicName
      }
      domain: {
        value: 'movu'
      }
      service: {
        value: 'wmtord'
      }
      action: {
        value: 'inbound'
      }
      version: {
        value: '1'
      }
    }
  }
}

output logicAppName string = workflow.name
