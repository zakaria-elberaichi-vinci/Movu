param logicAppResources object
param location string = resourceGroup().location

// Import shared infrastructure from ACR
module sharedInfra 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:2.4-preview' = {
  name: '${deployment().name}_shared'
  params: {
    env: logicAppResources.environment
  }
}

module catalog '../../catalog.bicep' = {
  name: '${deployment().name}_catalog'
  params: {
    env: logicAppResources.environment
  }
}

module serviceBusTopics 'modules/servicebus-topics.bicep' = {
  name: '${deployment().name}_sbtopics'
  params: {
    serviceBusNamespaceName: catalog.outputs.serviceBus.name
    serviceBusResourceGroupName: catalog.outputs.serviceBus.resourceGroupName
  }
}

// --- [ App Service Plan ] ---
module appServicePlan 'br/public:avm/res/web/serverfarm:0.2.2' = {
  name: '${deployment().name}_asp'
  params: {
    name: logicAppResources.appServicePlan.name
    skuCapacity: 1
    skuName: toLower(sharedInfra.outputs.infra.environment) == 'dev' ? 'WS1' : 'WS1'
    location: location
    kind: 'Elastic'
    maximumElasticWorkerCount: 20
    reserved: false
  }
}

// --- [ Storage Account ] ---
module storageAccount 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: '${deployment().name}_sa'
  params: {
    name: logicAppResources.storageAccount.name
    location: location
    publicNetworkAccess: 'Enabled'
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
  }
}

// --- [ Application Insights ] ---
module appInsights 'br/public:avm/res/insights/component:0.4.1' = {
  name: '${deployment().name}_ai'
  params: {
    name: logicAppResources.appInsights.name
    workspaceResourceId: logicAppResources.appInsights.workspaceId
    kind: 'other'
    applicationType: 'web'
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
    retentionInDays: 90
  }
}

// --- [ Logic App Standard ] ---
module logicApp 'la-stdrd/la-standard-lw-datamapper.bicep' = {
  name: '${deployment().name}_la'
  params: {
    location: location
    resourceInfix: sharedInfra.outputs.infra.naming.infix
    environmentShortName: sharedInfra.outputs.infra.environment
    infraResourceGroupName: sharedInfra.outputs.infra.resourceGroup.legacyName
    keyVaultName: sharedInfra.outputs.keyVault.legacy.name
    userAssignedIdentityName: sharedInfra.outputs.infra.managedIdentity.legacy.name
    blobConnectionStringSecretName: 'InfraStorage'
    logicAppResources: logicAppResources
  }
  dependsOn: [
    appServicePlan
    appInsights
    storageAccount
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
