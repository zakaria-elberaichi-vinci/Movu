param logicAppResources object
param location string = resourceGroup().location

var meshDisplayName = logicAppResources.displayName
var businessFlow = logicAppResources.businessFlow
var messageVersion = logicAppResources.serviceBus.messageVersion

module catalog 'br:acrappintprdne.azurecr.io/bicep/infra-catalog/catalog:3.8' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

// Set variables of Resource Names etc .. by using the catalog naming convention.
var functionAppName = catalog.outputs.functionApps.logisticsWarehousing01.name
var functionAppResourceGroupName = catalog.outputs.functionApps.logisticsWarehousing01.resourceGroupName
var flowInputStorageAccountName = catalog.outputs.storage.accounts['01']
var receiverBlobContainerName = 'incoming-webhooks'
var flowBlobContainerName = 'movu-flow'
var artifactBlobContainerName = 'artifacts'
var meshStorageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${logicAppResources.nameSuffix}', '-', '')
var meshAppInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logicAppResources.nameSuffix}'
var receiverLogicAppName = 'la-${catalog.outputs.infra.naming.infix}-rcv-${logicAppResources.nameSuffix}-partner-webhook'

module receiverBlobContainer 'modules/blob-container-existing-storage.bicep' = {
  name: '${deployment().name}_blobc1'
  scope: resourceGroup('rg-app-integration-${logicAppResources.environment}-infra')
  params: {
    containerName: receiverBlobContainerName
    storageAccountName: flowInputStorageAccountName
  }
}

module flowBlobContainer 'modules/blob-container-existing-storage.bicep' = {
  name: '${deployment().name}_blobc2'
  scope: resourceGroup('rg-app-integration-${logicAppResources.environment}-infra')
  params: {
    containerName: flowBlobContainerName
    storageAccountName: flowInputStorageAccountName
  }
}

module artifactBlobContainer 'modules/blob-container-existing-storage.bicep' = {
  name: '${deployment().name}_blobc3'
  scope: resourceGroup('rg-app-integration-${logicAppResources.environment}-infra')
  params: {
    containerName: artifactBlobContainerName
    publicAccess: 'Blob'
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

module serviceBusMesh 'modules/servicebus.bicep' = {
  name: '${deployment().name}_sb'
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
    environment: logicAppResources.environment
    sapForwardTopicName: logicAppResources.serviceBus.orchestrator.sapForwardTopicName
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
    flowInputStorageAccountName: flowInputStorageAccountName
    keyVaultName: catalog.outputs.keyVault.primary.name
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    location: location
    logicAppNameSuffix: logicAppResources.nameSuffix
    movuEngineInboundQueueName: serviceBusMesh.outputs.movuEngineInboundQueueName
    movuEngineOutboundQueueName: serviceBusMesh.outputs.movuEngineOutboundQueueName
    sapEngineOutboundQueueName: serviceBusMesh.outputs.sapEngineOutboundQueueName
    orchestratorSubscriptionName: serviceBusMesh.outputs.orchestratorSubscriptionName
    orchestratorTopicName: serviceBusMesh.outputs.orchestratorTopicName
    flowExecuteFunctionAppName: functionAppName
    flowExecuteFunctionResourceGroupName: functionAppResourceGroupName
    flowExecuteFunctionName: 'ExecuteFlowFunction'
    flowExecuteFunctionRoute: 'flows/execute'
    resourceInfix: catalog.outputs.infra.naming.infix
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
    orchestratorTopicName: serviceBusMesh.outputs.orchestratorTopicName
    receiverSubject: 'rcv-warehousing-partner-webhook'
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    userAssignedIdentityResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    webhookRoutes: {
      'movu-inbound': {
        partnerKey: 'movu-inbound'
        domain: 'movuInbound'
        action: 'notificationReceived'
        service: 'webhookNotification'
        version: messageVersion
      }
    }
  }
  dependsOn: [
    receiverBlobContainer
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
output receiverLogicAppName string = receiverLogicApp.outputs.logicAppName
