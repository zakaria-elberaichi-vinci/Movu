param receiverSettings object
param serviceBusSettings object
param eventGridSettings object
param identitySettings object
param location string = resourceGroup().location

var logicAppName = receiverSettings.logicAppName
var receiverSubject = receiverSettings.receiverSubject
var businessFlow = receiverSettings.businessFlow
var orchestratorTopicName = receiverSettings.orchestratorTopicName

resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: identitySettings.name
  scope: resourceGroup(subscription().subscriptionId, identitySettings.resourceGroupName)
}

module connections 'modules/connections.bicep' = {
  name: take('${deployment().name}-connections', 64)
  params: {
    logicAppName: logicAppName
    eventGrid: eventGridSettings
    serviceBus: serviceBusSettings
  }
}

resource existingEventGridPublishConnection 'Microsoft.Web/connections@2016-06-01' existing = {
  name: connections.outputs.information.eventGridPublishConnectionName
}

resource existingServiceBusPublishConnection 'Microsoft.Web/connections@2016-06-01' existing = {
  name: connections.outputs.information.serviceBusPublishConnectionName
}

resource receiverLogicApp 'Microsoft.Logic/workflows@2019-05-01' = {
  name: logicAppName
  location: location
  tags: {
    'hidden-title': 'LW Mesh Receiver'
  }
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${userAssignedIdentity.id}': {}
    }
  }
  properties: {
    state: 'Enabled'
    definition: {
      '$schema': 'https://schema.management.azure.com/providers/Microsoft.Logic/schemas/2016-06-01/workflowdefinition.json#'
      contentVersion: '1.0.0.0'
  parameters: {
    '$connections': {
      defaultValue: {}
      type: 'Object'
    }
  }
      triggers: {
        ReceivePartnerWebhook: {
          type: 'Request'
          kind: 'Http'
          inputs: {
            schema: {
              type: 'object'
              additionalProperties: true
              properties: {
                domain: {
                  type: 'string'
                }
                action: {
                  type: 'string'
                }
                service: {
                  type: 'string'
                }
                version: {
                  type: 'string'
                }
                correlationId: {
                  type: 'string'
                }
                label: {
                  type: 'string'
                }
                contentData: {}
                payload: {}
                userProperties: {
                  type: 'object'
                }
              }
              required: [
                'domain'
                'action'
                'service'
                'version'
                'correlationId'
              ]
            }
          }
        }
      }
      actions: {
        RunTry: {
          type: 'Scope'
          runAfter: {}
          actions: {
            ParseRequest: {
              type: 'ParseJson'
              inputs: {
                content: '@triggerBody()'
                schema: {
                  type: 'object'
                  additionalProperties: true
                  properties: {
                    domain: {
                      type: 'string'
                    }
                    action: {
                      type: 'string'
                    }
                    service: {
                      type: 'string'
                    }
                    version: {
                      type: 'string'
                    }
                    correlationId: {
                      type: 'string'
                    }
                    label: {
                      type: 'string'
                    }
                    contentData: {}
                    payload: {}
                    userProperties: {
                      type: 'object'
                    }
                  }
                  required: [
                    'domain'
                    'action'
                    'service'
                    'version'
                    'correlationId'
                  ]
                }
              }
            }
            ComposeCorrelationId: {
              type: 'Compose'
              runAfter: {
                ParseRequest: [
                  'Succeeded'
                ]
              }
              inputs: '@body(\'ParseRequest\')?[\'correlationId\']'
            }
            ComposeMessageBody: {
              type: 'Compose'
              runAfter: {
                ComposeCorrelationId: [
                  'Succeeded'
                ]
              }
              inputs: '@body(\'ParseRequest\')'
            }
            ComposeUserProperties: {
              type: 'Compose'
              runAfter: {
                ComposeMessageBody: [
                  'Succeeded'
                ]
              }
              inputs: {
                domain: '@toLower(body(\'ParseRequest\')?[\'domain\'])'
                action: '@toLower(body(\'ParseRequest\')?[\'action\'])'
                service: '@toLower(body(\'ParseRequest\')?[\'service\'])'
                version: '@string(body(\'ParseRequest\')?[\'version\'])'
              }
            }
            SendMessageToOrchestratorTopic: {
              type: 'ApiConnection'
              runAfter: {
                ComposeUserProperties: [
                  'Succeeded'
                ]
              }
              inputs: {
                host: {
                  connection: {
                    name: '@parameters(\'$connections\')[\'servicebus\'][\'connectionId\']'
                  }
                }
                method: 'post'
                body: {
                  ContentData: '@base64(string(outputs(\'ComposeMessageBody\')))'
                  ContentType: 'application/json'
                  CorrelationId: '@outputs(\'ComposeCorrelationId\')'
                  Label: '@concat(\'${receiverSubject}\', \'.\', outputs(\'ComposeUserProperties\')?[\'service\'], \'.\', outputs(\'ComposeCorrelationId\'))'
                  Properties: {
                    Domain: '@outputs(\'ComposeUserProperties\')?[\'domain\']'
                    Action: '@outputs(\'ComposeUserProperties\')?[\'action\']'
                    Service: '@outputs(\'ComposeUserProperties\')?[\'service\']'
                    Version: '@outputs(\'ComposeUserProperties\')?[\'version\']'
                  }
                }
                path: '/@{encodeURIComponent(\'${orchestratorTopicName}\')}/messages'
                queries: {
                  systemProperties: 'None'
                }
              }
            }
            PublishSuccessEvent: {
              type: 'ApiConnection'
              runAfter: {
                SendMessageToOrchestratorTopic: [
                  'Succeeded'
                ]
              }
              inputs: {
                host: {
                  connection: {
                    name: '@parameters(\'$connections\')[\'azureeventgrid\'][\'connectionId\']'
                  }
                }
                method: 'post'
                body: [
                  {
                    data: {
                      businessFlow: businessFlow
                      correlationId: '@{outputs(\'ComposeCorrelationId\')}'
                      logicAppName: logicAppName
                      resourceGroup: resourceGroup().name
                      runid: '@{workflow()[\'run\'][\'name\']}'
                      subscriptionId: subscription().subscriptionId
                      workflow: '@{workflow()[\'name\']}'
                    }
                    dataVersion: '1'
                    eventType: 'Trigger Successful'
                    id: '@{guid()}'
                    metadataVersion: '1'
                    subject: receiverSubject
                  }
                ]
                path: '/eventGrid/api/events'
              }
            }
            ResponseAccepted: {
              type: 'Response'
              kind: 'Http'
              runAfter: {
                PublishSuccessEvent: [
                  'Succeeded'
                ]
              }
              inputs: {
                statusCode: 202
                body: {
                  status: 'Accepted'
                  correlationId: '@outputs(\'ComposeCorrelationId\')'
                  receiver: receiverSubject
                }
              }
            }
          }
        }
        RunCatch: {
          type: 'Scope'
          runAfter: {
            RunTry: [
              'Failed'
              'TimedOut'
            ]
          }
          actions: {
            PublishErrorEvent: {
              type: 'ApiConnection'
              inputs: {
                host: {
                  connection: {
                    name: '@parameters(\'$connections\')[\'azureeventgrid\'][\'connectionId\']'
                  }
                }
                method: 'post'
                body: [
                  {
                    data: {
                      businessFlow: businessFlow
                      correlationId: '@{triggerBody()?[\'correlationId\']}'
                      logicAppName: logicAppName
                      resourceGroup: resourceGroup().name
                      runid: '@{workflow()[\'run\'][\'name\']}'
                      subscriptionId: subscription().subscriptionId
                      workflow: '@{workflow()[\'name\']}'
                    }
                    dataVersion: '1'
                    eventType: 'Trigger Error'
                    id: '@{guid()}'
                    metadataVersion: '1'
                    subject: receiverSubject
                  }
                ]
                path: '/eventGrid/api/events'
              }
            }
            ResponseFailed: {
              type: 'Response'
              kind: 'Http'
              runAfter: {
                PublishErrorEvent: [
                  'Succeeded'
                  'Failed'
                  'TimedOut'
                ]
              }
              inputs: {
                statusCode: 500
                body: {
                  status: 'Failed'
                  correlationId: '@{triggerBody()?[\'correlationId\']}'
                  receiver: receiverSubject
                }
              }
            }
            TerminateFailed: {
              type: 'Terminate'
              runAfter: {
                ResponseFailed: [
                  'Succeeded'
                  'Failed'
                  'TimedOut'
                ]
              }
              inputs: {
                runStatus: 'Failed'
                runError: {
                  code: 'RECEIVER_FAILED'
                  message: 'Warehousing partner receiver failed.'
                }
              }
            }
          }
        }
      }
      outputs: {}
    }
    parameters: {
      '$connections': {
        value: {
          azureeventgrid: {
            connectionId: existingEventGridPublishConnection.id
            connectionName: existingEventGridPublishConnection.name
            id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureeventgridpublish')
          }
          servicebus: {
            connectionId: existingServiceBusPublishConnection.id
            connectionName: existingServiceBusPublishConnection.name
            id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'servicebus')
            connectionProperties: {
              authentication: {
                type: 'ManagedServiceIdentity'
                identity: userAssignedIdentity.id
              }
            }
          }
        }
      }
    }
  }
}

output logicAppName string = receiverLogicApp.name
output triggerName string = 'ReceivePartnerWebhook'
