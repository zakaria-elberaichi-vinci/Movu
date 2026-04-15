param logicAppResources object
param location string = resourceGroup().location

var meshDisplayName = contains(logicAppResources, 'displayName') ? logicAppResources.displayName : 'LW Mesh'
var businessFlow = contains(logicAppResources, 'businessFlow') ? logicAppResources.businessFlow : 'lw-mesh'
var messageVersion = contains(logicAppResources.serviceBus, 'messageVersion') ? logicAppResources.serviceBus.messageVersion : '1.0'

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.8-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

var cosmosLogicApp = {
  name: catalog.outputs.cosmosDb.cosmosLogicApp.name
  resourceGroupName: catalog.outputs.cosmosDb.cosmosLogicApp.resourceGroupName
}
var processorFunction = {
  appName: catalog.outputs.functionApps.logisticsWarehousing01.name
  resourceGroupName: catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
  route: catalog.outputs.functionApps.logisticsWarehousing01.functions.mappingsExecute
}
var flowExecuteFunction = {
  appName: catalog.outputs.functionApps.logisticsWarehousing01.name
  resourceGroupName: catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
  route: 'flows/execute'
}
var flowInputStorageAccountName = catalog.outputs.storage.accounts['01']
var receiverBlobContainerName = 'incoming-webhooks'
var wrapperFunction = {
  appName: catalog.outputs.functionApps.logisticsWarehousing01.name
  resourceGroupName: catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
  route: 'wrapperFunction'
}
var serviceBusNames = {
  orchestratorTopicName: 'sbst-mesh-warehousing'
  orchestratorSubscriptionName: logicAppResources.serviceBus.orchestrator.subscriptionName
  engineTopicName: 'sbst-mesh-warehousing-engine'
  movuEngineOutboundSubscriptionName: logicAppResources.serviceBus.routes.movuOutbound.subscriptionName
  movuEngineInboundSubscriptionName: logicAppResources.serviceBus.routes.movuInbound.subscriptionName
  sapEngineInboundSubscriptionName: logicAppResources.serviceBus.routes.sapInbound.subscriptionName
  sapEngineOutboundSubscriptionName: logicAppResources.serviceBus.routes.sapOutbound.subscriptionName
}
var logAnalyticsWorkspaceName = catalog.outputs.logAnalytics.workspaceName
var logAnalyticsResourceGroupName = catalog.outputs.logAnalytics.resourceGroupName
var storageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${logicAppResources.nameSuffix}', '-', '')
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logicAppResources.nameSuffix}'

resource law 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: logAnalyticsWorkspaceName
  scope: resourceGroup(logAnalyticsResourceGroupName)
}

module receiverBlobContainer 'modules/blob-container-existing-storage.bicep' = {
  name: '${deployment().name}_blob_container'
  scope: resourceGroup(logicAppResources.commonResourceGroupName)
  params: {
    containerName: receiverBlobContainerName
    storageAccountName: flowInputStorageAccountName
  }
}

module storageAccount 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: '${deployment().name}_sa'
  params: {
    name: storageAccountName
    location: location
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
    publicNetworkAccess: 'Enabled'
  }
}

module appInsights 'br/public:avm/res/insights/component:0.4.1' = {
  name: '${deployment().name}_ai'
  params: {
    applicationType: 'web'
    kind: 'other'
    name: appInsightsName
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
    retentionInDays: 90
    samplingPercentage: 1
    tags: {
      'hidden-title': '${meshDisplayName} Warehousing (streaming to: ${logAnalyticsWorkspaceName})'
    }
    workspaceResourceId: law.id
  }
}

module appInsightsBilling 'modules/appinsights-billing.bicep' = {
  name: '${deployment().name}_ai_billing'
  params: {
    appInsightsName: appInsightsName
  }
  dependsOn: [
    appInsights
  ]
}

module logicApp 'la-stdrd/la-standard-lw-mesh.bicep' = {
  name: '${deployment().name}_la'
  params: {
    appInsightsName: appInsights.outputs.name
    businessFlow: businessFlow
    cosmosLogicApp: cosmosLogicApp
    environmentShortName: catalog.outputs.infra.environment
    keyVaultName: catalog.outputs.keyVault.primary.name
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    location: location
    logicAppResources: logicAppResources
    messageVersion: messageVersion
    flowExecuteFunction: flowExecuteFunction
    flowInputStorageAccountName: flowInputStorageAccountName
    processorFunction: processorFunction
    wrapperFunction: wrapperFunction
    appServicePlan: {
      name: catalog.outputs.Common.appServicePlans.laStandard02.name
      resourceGroup: catalog.outputs.Common.resourceGroupName
    }
    resourceInfix: catalog.outputs.infra.naming.infix
    serviceBusNames: serviceBusNames
    storageAccountName: storageAccount.outputs.name
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    uamiResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
  }
}

module receiverLogicApp 'la-rcv/la-rcv-warehousing-partner-webhook.bicep' = {
  name: '${deployment().name}_la_rcv'
  params: {
    eventGridSettings: {
      information: {
        name: catalog.outputs.eventGrid.name
        resourceGroup: catalog.outputs.eventGrid.resourceGroupName
      }
    }
    identitySettings: {
      name: catalog.outputs.infra.managedIdentity.primary.name
      resourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    }
    location: location
    receiverSettings: {
      businessFlow: businessFlow
      blobStorage: {
        accountName: flowInputStorageAccountName
        containerName: receiverBlobContainerName
      }
      logicAppName: 'la-${catalog.outputs.infra.naming.infix}-rcv-${logicAppResources.nameSuffix}-partner-webhook'
      orchestratorTopicName: serviceBusNames.orchestratorTopicName
      receiverSubject: 'rcv-warehousing-partner-webhook'
      webhookRoutes: {
        'movu.wmtoco': {
          domain: 'movu'
          action: 'webhook'
          service: 'wmtoco'
          version: messageVersion
        }
      }
    }
    serviceBusSettings: {
      information: {
        name: catalog.outputs.serviceBus.name
        resourceGroup: catalog.outputs.serviceBus.resourceGroupName
      }
    }
  }
  dependsOn: [
    receiverBlobContainer
  ]
}

module serviceBusMesh 'modules/servicebus-mesh.bicep' = {
  name: '${deployment().name}_sbmesh'
  params: {
    sapForwardTopicName: logicAppResources.serviceBus.sapForwardTopicName
    serviceBusNames: serviceBusNames
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
    serviceBusRoutes: logicAppResources.serviceBus.routes
  }
  dependsOn: [
    logicApp
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
output receiverLogicAppName string = receiverLogicApp.outputs.logicAppName
