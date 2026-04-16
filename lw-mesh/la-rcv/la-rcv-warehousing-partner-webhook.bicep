param logicAppName string
param receiverSubject string
param businessFlow string
param orchestratorTopicName string
param webhookRoutes object
param blobStorageAccountName string
param blobContainerName string
param serviceBusNamespaceName string
param serviceBusResourceGroupName string
param eventGridName string
param eventGridResourceGroupName string
param userAssignedIdentityName string
param userAssignedIdentityResourceGroupName string
param location string = resourceGroup().location

resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup(subscription().subscriptionId, userAssignedIdentityResourceGroupName)
}

module connections 'modules/connections.bicep' = {
  name: take('${deployment().name}-connections', 64)
  params: {
    logicAppName: logicAppName
    eventGrid: {
      information: {
        name: eventGridName
        resourceGroup: eventGridResourceGroupName
      }
    }
    serviceBus: {
      information: {
        name: serviceBusNamespaceName
        resourceGroup: serviceBusResourceGroupName
      }
    }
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
    accessControl: {
      triggers: {
        openAuthenticationPolicies: {
          policies: {
            defaultOAuthPolicy: {
              type: 'AAD'
              claims: [
                {
                  name: 'iss'
                  value: 'https://sts.windows.net/230cdacd-ba73-4471-8e55-8e2ac4f7f8ad/'
                }
              ]
            }
          }
        }
      }
    }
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
                partnerKey: {
                  type: 'string'
                }
                webhookType: {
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
                'partnerKey'
                'webhookType'
                'correlationId'
              ]
            }
          }
        }
      }
      actions: {
        Try: {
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
                    partnerKey: {
                      type: 'string'
                    }
                    webhookType: {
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
                    'partnerKey'
                    'webhookType'
                    'correlationId'
                  ]
                }
              }
            }
            ComposeIngressContext: {
              type: 'Compose'
              runAfter: {
                ParseRequest: [
                  'Succeeded'
                ]
              }
              inputs: {
                correlationId: '@body(\'ParseRequest\')?[\'correlationId\']'
                partnerKey: '@toLower(body(\'ParseRequest\')?[\'partnerKey\'])'
                webhookType: '@toLower(body(\'ParseRequest\')?[\'webhookType\'])'
                routeKey: '@concat(toLower(body(\'ParseRequest\')?[\'partnerKey\']), \'.\', toLower(body(\'ParseRequest\')?[\'webhookType\']))'
                webhookRoutes: webhookRoutes
                blobContainerName: blobContainerName
                blobFileName: '@concat(body(\'ParseRequest\')?[\'correlationId\'], \'.json\')'
                blobName: '@concat(toLower(body(\'ParseRequest\')?[\'partnerKey\']), \'/\', toLower(body(\'ParseRequest\')?[\'webhookType\']), \'/\', formatDateTime(utcNow(), \'yyyyMMdd\'), \'/\', body(\'ParseRequest\')?[\'correlationId\'], \'.json\')'
                blobFilePath: '@concat(\'/${blobContainerName}/\', toLower(body(\'ParseRequest\')?[\'partnerKey\']), \'/\', toLower(body(\'ParseRequest\')?[\'webhookType\']), \'/\', formatDateTime(utcNow(), \'yyyyMMdd\'), \'/\', body(\'ParseRequest\')?[\'correlationId\'], \'.json\')'
                blobContent: '@body(\'ParseRequest\')'
                serviceBusContentData: {
                  'blob-filePath': '@concat(\'/${blobContainerName}/\', toLower(body(\'ParseRequest\')?[\'partnerKey\']), \'/\', toLower(body(\'ParseRequest\')?[\'webhookType\']), \'/\', formatDateTime(utcNow(), \'yyyyMMdd\'), \'/\', body(\'ParseRequest\')?[\'correlationId\'], \'.json\')'
                  'blob-fileName': '@concat(body(\'ParseRequest\')?[\'correlationId\'], \'.json\')'
                }
              }
            }
            ValidateWebhookRoute: {
              type: 'If'
              runAfter: {
                ComposeIngressContext: [
                  'Succeeded'
                ]
              }
              expression: {
                equals: [
                  '@empty(outputs(\'ComposeIngressContext\')?[\'webhookRoutes\']?[outputs(\'ComposeIngressContext\')?[\'routeKey\']])'
                  true
                ]
              }
              actions: {
                PublishUnknownRouteEvent: {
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
                          correlationId: '@{outputs(\'ComposeIngressContext\')?[\'correlationId\']}'
                          logicAppName: logicAppName
                          partnerKey: '@{outputs(\'ComposeIngressContext\')?[\'partnerKey\']}'
                          resourceGroup: resourceGroup().name
                          routeKey: '@{outputs(\'ComposeIngressContext\')?[\'routeKey\']}'
                          runid: '@{workflow()[\'run\'][\'name\']}'
                          subscriptionId: subscription().subscriptionId
                          webhookType: '@{outputs(\'ComposeIngressContext\')?[\'webhookType\']}'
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
                ResponseRejected: {
                  type: 'Response'
                  kind: 'Http'
                  runAfter: {
                    PublishUnknownRouteEvent: [
                      'Succeeded'
                      'Failed'
                      'TimedOut'
                    ]
                  }
                  inputs: {
                    statusCode: 400
                    body: {
                      status: 'Rejected'
                      correlationId: '@outputs(\'ComposeIngressContext\')?[\'correlationId\']'
                      receiver: receiverSubject
                      routeKey: '@outputs(\'ComposeIngressContext\')?[\'routeKey\']'
                    }
                  }
                }
                TerminateUnknownRoute: {
                  type: 'Terminate'
                  runAfter: {
                    ResponseRejected: [
                      'Succeeded'
                      'Failed'
                      'TimedOut'
                    ]
                  }
                  inputs: {
                    runStatus: 'Failed'
                    runError: {
                      code: 'UNKNOWN_WEBHOOK_ROUTE'
                      message: 'No webhook route is configured for the incoming partner and webhook type.'
                    }
                  }
                }
              }
              else: {
                actions: {
                  UploadPayloadToBlob: {
                    type: 'Http'
                    inputs: {
                      uri: '@concat(\'https://${blobStorageAccountName}.blob.core.windows.net/\', outputs(\'ComposeIngressContext\')?[\'blobContainerName\'], \'/\', outputs(\'ComposeIngressContext\')?[\'blobName\'])'
                      method: 'PUT'
                      headers: {
                        'Content-Type': 'application/json'
                        'x-ms-blob-type': 'BlockBlob'
                        'x-ms-version': '2023-11-03'
                      }
                      body: '@string(outputs(\'ComposeIngressContext\')?[\'blobContent\'])'
                      authentication: {
                        type: 'ManagedServiceIdentity'
                        audience: 'https://storage.azure.com/'
                        identity: userAssignedIdentity.id
                      }
                    }
                  }
                  SendMessageToOrchestratorTopic: {
                    type: 'ApiConnection'
                    runAfter: {
                      UploadPayloadToBlob: [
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
                        ContentData: '@base64(string(outputs(\'ComposeIngressContext\')?[\'serviceBusContentData\']))'
                        ContentType: 'application/json'
                        CorrelationId: '@outputs(\'ComposeIngressContext\')?[\'correlationId\']'
                        Label: '@concat(\'${receiverSubject}\', \'.\', outputs(\'ComposeIngressContext\')?[\'webhookRoutes\']?[outputs(\'ComposeIngressContext\')?[\'routeKey\']]?.service, \'.\', outputs(\'ComposeIngressContext\')?[\'correlationId\'])'
                        Properties: {
                          Domain: '@outputs(\'ComposeIngressContext\')?[\'webhookRoutes\']?[outputs(\'ComposeIngressContext\')?[\'routeKey\']]?.domain'
                          Action: '@outputs(\'ComposeIngressContext\')?[\'webhookRoutes\']?[outputs(\'ComposeIngressContext\')?[\'routeKey\']]?.action'
                          Service: '@outputs(\'ComposeIngressContext\')?[\'webhookRoutes\']?[outputs(\'ComposeIngressContext\')?[\'routeKey\']]?.service'
                          Version: '@outputs(\'ComposeIngressContext\')?[\'webhookRoutes\']?[outputs(\'ComposeIngressContext\')?[\'routeKey\']]?.version'
                          correlationId: '@outputs(\'ComposeIngressContext\')?[\'correlationId\']'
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
                          correlationId: '@{outputs(\'ComposeIngressContext\')?[\'correlationId\']}'
                          logicAppName: logicAppName
                          partnerKey: '@{outputs(\'ComposeIngressContext\')?[\'partnerKey\']}'
                          resourceGroup: resourceGroup().name
                          routeKey: '@{outputs(\'ComposeIngressContext\')?[\'routeKey\']}'
                          runid: '@{workflow()[\'run\'][\'name\']}'
                          subscriptionId: subscription().subscriptionId
                          webhookType: '@{outputs(\'ComposeIngressContext\')?[\'webhookType\']}'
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
                      correlationId: '@outputs(\'ComposeIngressContext\')?[\'correlationId\']'
                      receiver: receiverSubject
                      routeKey: '@outputs(\'ComposeIngressContext\')?[\'routeKey\']'
                    }
                  }
                }
                }
              }
            }
          }
        }
        Catch: {
          type: 'Scope'
          runAfter: {
            Try: [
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
                      partnerKey: '@{triggerBody()?[\'partnerKey\']}'
                      resourceGroup: resourceGroup().name
                      runid: '@{workflow()[\'run\'][\'name\']}'
                      subscriptionId: subscription().subscriptionId
                      webhookType: '@{triggerBody()?[\'webhookType\']}'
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
