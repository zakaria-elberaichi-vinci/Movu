param logicAppResources object
param location string = resourceGroup().location

var meshDisplayName = logicAppResources.displayName
var businessFlow = logicAppResources.businessFlow
var messageVersion = logicAppResources.serviceBus.messageVersion

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.8' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

var functionAppName = catalog.outputs.functionApps.logisticsWarehousing01.name
var functionAppResourceGroupName = catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
var flowInputStorageAccountName = catalog.outputs.storage.accounts['01']
var receiverBlobContainerName = 'incoming-webhooks'
var flowBlobContainerName = 'movu-flow'
var meshStorageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${logicAppResources.nameSuffix}', '-', '')
var meshAppInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logicAppResources.nameSuffix}'
var orchestratorTopicName = 'sbst-mesh-warehousing'
var engineTopicName = 'sbst-mesh-warehousing-engine'
var receiverLogicAppName = 'la-${catalog.outputs.infra.naming.infix}-rcv-${logicAppResources.nameSuffix}-partner-webhook'

module receiverBlobContainer 'modules/blob-container-existing-storage.bicep' = {
  name: '${deployment().name}_blob_container'
  scope: resourceGroup('rg-app-integration-${logicAppResources.environment}-infra')
  params: {
    containerName: receiverBlobContainerName
    storageAccountName: flowInputStorageAccountName
  }
}

module flowBlobContainer 'modules/blob-container-existing-storage.bicep' = {
  name: '${deployment().name}_blob_container'
  scope: resourceGroup('rg-app-integration-${logicAppResources.environment}-infra')
  params: {
    containerName: flowBlobContainerName
    storageAccountName: flowInputStorageAccountName
  }
}

module storageAccount 'modules/storage-account.bicep' = {
  name: '${deployment().name}_sa'
  params: {
    location: location
    name: meshStorageAccountName
  }
}

module appInsights 'modules/application-insights.bicep' = {
  name: '${deployment().name}_ai'
  params: {
    appInsightsName: meshAppInsightsName
    logAnalyticsResourceGroupName: catalog.outputs.logAnalytics.resourceGroupName
    logAnalyticsWorkspaceName: catalog.outputs.logAnalytics.workspaceName
    meshDisplayName: meshDisplayName
  }
}

module logicApp 'la-stdrd/la-standard-lw-mesh.bicep' = {
  name: '${deployment().name}_la'
  params: {
    appInsightsName: appInsights.outputs.name
    appServicePlanName: catalog.outputs.Common.appServicePlans.laStandard02.name
    appServicePlanResourceGroupName: catalog.outputs.Common.resourceGroupName
    businessFlow: businessFlow
    cosmosLogicAppName: catalog.outputs.cosmosDb.cosmosLogicApp.name
    cosmosLogicAppResourceGroupName: catalog.outputs.cosmosDb.cosmosLogicApp.resourceGroupName
    engineTopicName: engineTopicName
    environmentShortName: catalog.outputs.infra.environment
    flowInputStorageAccountName: flowInputStorageAccountName
    keyVaultName: catalog.outputs.keyVault.primary.name
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    location: location
    logicAppNameSuffix: logicAppResources.nameSuffix
    movuEngineInboundSubscriptionName: logicAppResources.serviceBus.routes.movuInbound.subscriptionName
    movuEngineOutboundSubscriptionName: logicAppResources.serviceBus.routes.movuOutbound.subscriptionName
    orchestratorSubscriptionName: logicAppResources.serviceBus.orchestrator.subscriptionName
    orchestratorTopicName: orchestratorTopicName
    flowExecuteFunctionAppName: functionAppName
    flowExecuteFunctionResourceGroupName: functionAppResourceGroupName
    flowExecuteFunctionRoute: 'flow/execute'
    wrapperFunctionAppName: functionAppName
    wrapperFunctionResourceGroupName: functionAppResourceGroupName
    wrapperFunctionRoute: 'flow/execute'
    resourceInfix: catalog.outputs.infra.naming.infix
    sapEngineInboundSubscriptionName: logicAppResources.serviceBus.routes.sapInbound.subscriptionName
    sapEngineOutboundSubscriptionName: logicAppResources.serviceBus.routes.sapOutbound.subscriptionName
    storageAccountName: storageAccount.outputs.name
    uamiResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
  }
}

module receiverLogicApp 'la-rcv/la-rcv-warehousing-partner-webhook.bicep' = {
  name: '${deployment().name}_la_rcv'
  params: {
    blobContainerName: receiverBlobContainerName
    blobStorageAccountName: flowInputStorageAccountName
    businessFlow: businessFlow
    eventGridName: catalog.outputs.eventGrid.name
    eventGridResourceGroupName: catalog.outputs.eventGrid.resourceGroupName
    location: location
    logicAppName: receiverLogicAppName
    orchestratorTopicName: orchestratorTopicName
    receiverSubject: 'rcv-warehousing-partner-webhook'
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    userAssignedIdentityResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    webhookRoutes: {
      'movu.wmtoco': {
        action: 'webhook'
        domain: 'movu'
        service: 'wmtoco'
        version: messageVersion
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
    engineTopicName: engineTopicName
    movuEngineInboundSubscriptionName: logicAppResources.serviceBus.routes.movuInbound.subscriptionName
    movuEngineOutboundSubscriptionName: logicAppResources.serviceBus.routes.movuOutbound.subscriptionName
    orchestratorSubscriptionName: logicAppResources.serviceBus.orchestrator.subscriptionName
    orchestratorTopicName: orchestratorTopicName
    sapEngineInboundSubscriptionName: logicAppResources.serviceBus.routes.sapInbound.subscriptionName
    sapEngineOutboundSubscriptionName: logicAppResources.serviceBus.routes.sapOutbound.subscriptionName
    sapForwardTopicName: logicAppResources.serviceBus.sapForwardTopicName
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
