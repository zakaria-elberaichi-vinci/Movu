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
        ProcessPartnerWebhook: {
          type: 'Scope'
          runAfter: {}
          actions: {
            ParseIncomingWebhookRequest: {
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
            ComposeIncomingRequestContext: {
              type: 'Compose'
              description: 'Normaliseert de inkomende webhook naar een vaste context met routeKey, bloblocatie en Service Bus payload.'
              runAfter: {
                ParseIncomingWebhookRequest: [
                  'Succeeded'
                ]
              }
              inputs: {
                correlationId: '@body(\'ParseIncomingWebhookRequest\')?[\'correlationId\']'
                partnerKey: '@toLower(body(\'ParseIncomingWebhookRequest\')?[\'partnerKey\'])'
                webhookType: '@toLower(body(\'ParseIncomingWebhookRequest\')?[\'webhookType\'])'
                routeKey: '@concat(toLower(body(\'ParseIncomingWebhookRequest\')?[\'partnerKey\']), \'.\', toLower(body(\'ParseIncomingWebhookRequest\')?[\'webhookType\']))'
                blobContainerName: blobContainerName
                blobFileName: '@concat(body(\'ParseIncomingWebhookRequest\')?[\'correlationId\'], \'.json\')'
                blobName: '@concat(toLower(body(\'ParseIncomingWebhookRequest\')?[\'partnerKey\']), \'/\', toLower(body(\'ParseIncomingWebhookRequest\')?[\'webhookType\']), \'/\', formatDateTime(utcNow(), \'yyyyMMdd\'), \'/\', body(\'ParseIncomingWebhookRequest\')?[\'correlationId\'], \'.json\')'
                blobFilePath: '@concat(\'/${blobContainerName}/\', toLower(body(\'ParseIncomingWebhookRequest\')?[\'partnerKey\']), \'/\', toLower(body(\'ParseIncomingWebhookRequest\')?[\'webhookType\']), \'/\', formatDateTime(utcNow(), \'yyyyMMdd\'), \'/\', body(\'ParseIncomingWebhookRequest\')?[\'correlationId\'], \'.json\')'
                blobContent: '@body(\'ParseIncomingWebhookRequest\')'
                serviceBusContentData: {
                  'blob-filePath': '@concat(\'/${blobContainerName}/\', toLower(body(\'ParseIncomingWebhookRequest\')?[\'partnerKey\']), \'/\', toLower(body(\'ParseIncomingWebhookRequest\')?[\'webhookType\']), \'/\', formatDateTime(utcNow(), \'yyyyMMdd\'), \'/\', body(\'ParseIncomingWebhookRequest\')?[\'correlationId\'], \'.json\')'
                  'blob-fileName': '@concat(body(\'ParseIncomingWebhookRequest\')?[\'correlationId\'], \'.json\')'
                }
              }
            }
            ComposeAvailableWebhookRoutes: {
              type: 'Compose'
              description: 'Laadt de configureerde webhookroutes zodat route-validatie en routering in aparte acties blijven.'
              runAfter: {
                ComposeIncomingRequestContext: [
                  'Succeeded'
                ]
              }
              inputs: webhookRoutes
            }
            ValidateWebhookRouteExists: {
              type: 'If'
              description: 'Valideert of er een routeconfiguratie bestaat voor partnerKey.webhookType voordat we blob + orchestrator dispatch uitvoeren.'
              runAfter: {
                ComposeAvailableWebhookRoutes: [
                  'Succeeded'
                ]
              }
              expression: {
                equals: [
                  '@empty(outputs(\'ComposeAvailableWebhookRoutes\')?[outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']])'
                  true
                ]
              }
              actions: {
                PublishUnknownRouteErrorEvent: {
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
                          correlationId: '@{outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\']}'
                          logicAppName: logicAppName
                          partnerKey: '@{outputs(\'ComposeIncomingRequestContext\')?[\'partnerKey\']}'
                          resourceGroup: resourceGroup().name
                          routeKey: '@{outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']}'
                          runid: '@{workflow()[\'run\'][\'name\']}'
                          subscriptionId: subscription().subscriptionId
                          webhookType: '@{outputs(\'ComposeIncomingRequestContext\')?[\'webhookType\']}'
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
                ReturnRejectedResponse: {
                  type: 'Response'
                  kind: 'Http'
                  runAfter: {
                    PublishUnknownRouteErrorEvent: [
                      'Succeeded'
                      'Failed'
                      'TimedOut'
                    ]
                  }
                  inputs: {
                    statusCode: 400
                    body: {
                      status: 'Rejected'
                      correlationId: '@outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\']'
                      receiver: receiverSubject
                      routeKey: '@outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']'
                    }
                  }
                }
                TerminateUnknownWebhookRoute: {
                  type: 'Terminate'
                  runAfter: {
                    ReturnRejectedResponse: [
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
                  StoreWebhookPayloadInBlob: {
                    type: 'Http'
                    description: 'Slaat de originele webhook payload op in blob storage zodat downstream stappen met claim-check referentie kunnen werken.'
                    inputs: {
                      uri: '@concat(\'https://${blobStorageAccountName}.blob.core.windows.net/\', outputs(\'ComposeIncomingRequestContext\')?[\'blobContainerName\'], \'/\', outputs(\'ComposeIncomingRequestContext\')?[\'blobName\'])'
                      method: 'PUT'
                      headers: {
                        'Content-Type': 'application/json'
                        'x-ms-blob-type': 'BlockBlob'
                        'x-ms-version': '2023-11-03'
                      }
                      body: '@string(outputs(\'ComposeIncomingRequestContext\')?[\'blobContent\'])'
                      authentication: {
                        type: 'ManagedServiceIdentity'
                        audience: 'https://storage.azure.com/'
                        identity: userAssignedIdentity.id
                      }
                    }
                  }
                  SendWebhookRouteMessageToOrchestrator: {
                    type: 'ApiConnection'
                    description: 'Publiceert een orchestratormessage met domain/action/service/version uit de routeconfig, zodat de orchestrator de juiste flow kan resolven.'
                    runAfter: {
                      StoreWebhookPayloadInBlob: [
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
                        ContentData: '@base64(string(outputs(\'ComposeIncomingRequestContext\')?[\'serviceBusContentData\']))'
                        ContentType: 'application/json'
                        CorrelationId: '@outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\']'
                        Label: '@concat(\'${receiverSubject}\', \'.\', outputs(\'ComposeAvailableWebhookRoutes\')?[outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']]?.service, \'.\', outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\'])'
                        Properties: {
                          Domain: '@outputs(\'ComposeAvailableWebhookRoutes\')?[outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']]?.domain'
                          Action: '@outputs(\'ComposeAvailableWebhookRoutes\')?[outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']]?.action'
                          Service: '@outputs(\'ComposeAvailableWebhookRoutes\')?[outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']]?.service'
                          Version: '@outputs(\'ComposeAvailableWebhookRoutes\')?[outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']]?.version'
                          correlationId: '@outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\']'
                        }
                      }
                      path: '/@{encodeURIComponent(\'${orchestratorTopicName}\')}/messages'
                      queries: {
                        systemProperties: 'None'
                      }
                    }
                  }
                  PublishWebhookAcceptedEvent: {
                    type: 'ApiConnection'
                    runAfter: {
                      SendWebhookRouteMessageToOrchestrator: [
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
                            correlationId: '@{outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\']}'
                            logicAppName: logicAppName
                            partnerKey: '@{outputs(\'ComposeIncomingRequestContext\')?[\'partnerKey\']}'
                            resourceGroup: resourceGroup().name
                            routeKey: '@{outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']}'
                            runid: '@{workflow()[\'run\'][\'name\']}'
                            subscriptionId: subscription().subscriptionId
                            webhookType: '@{outputs(\'ComposeIncomingRequestContext\')?[\'webhookType\']}'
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
                  ReturnAcceptedResponse: {
                    type: 'Response'
                    kind: 'Http'
                    runAfter: {
                      PublishWebhookAcceptedEvent: [
                        'Succeeded'
                      ]
                    }
                    inputs: {
                      statusCode: 202
                      body: {
                        status: 'Accepted'
                        correlationId: '@outputs(\'ComposeIncomingRequestContext\')?[\'correlationId\']'
                        receiver: receiverSubject
                        routeKey: '@outputs(\'ComposeIncomingRequestContext\')?[\'routeKey\']'
                      }
                    }
                  }
                }
              }
            }
          }
        }
        HandleReceiverFailure: {
          type: 'Scope'
          runAfter: {
            ProcessPartnerWebhook: [
              'Failed'
              'TimedOut'
            ]
          }
          actions: {
            PublishReceiverErrorEvent: {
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
            ReturnFailedResponse: {
              type: 'Response'
              kind: 'Http'
              runAfter: {
                PublishReceiverErrorEvent: [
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
            TerminateReceiverFailure: {
              type: 'Terminate'
              runAfter: {
                ReturnFailedResponse: [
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
