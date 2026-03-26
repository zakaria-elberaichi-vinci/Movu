// _main.bicep — Movu Integration Mesh: Logic App Standard + Service Bus topics
// Deploys the Movu warehousing orchestration Logic App and required Service Bus artifacts.

param logicAppResources object
param deployServicePrincipalObjectId string = ''
param location string = resourceGroup().location

var storageBlobDataContributorRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'ba92f5b4-2d11-453d-a403-e96b0029c9fe')
var keyVaultSecretsOfficerRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7')
var serviceBusDataSenderRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39')

var cosmosGetArtifactCallbackUrl = listCallbackUrl(
  resourceId(
    logicAppResources.cosmosLogicApp.resourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    logicAppResources.cosmosLogicApp.name,
    'runtime',
    'workflow',
    'management',
    'cosmos-get-artifact',
    'manual'
  ),
  '2023-01-01'
).value
var cosmosGetInterfaceCallbackUrl = listCallbackUrl(
  resourceId(
    logicAppResources.cosmosLogicApp.resourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    logicAppResources.cosmosLogicApp.name,
    'runtime',
    'workflow',
    'management',
    'cosmos-get-interface',
    'manual'
  ),
  '2023-01-01'
).value
var mappingExecuteFunctionHostDefaultKey = listKeys(
  resourceId(
    logicAppResources.mappingFunction.resourceGroupName,
    'Microsoft.Web/sites/host',
    logicAppResources.mappingFunction.appName,
    'default'
  ),
  '2022-09-01'
).functionKeys.default
var mappingExecuteFunctionUrl = 'https://${logicAppResources.mappingFunction.appName}.azurewebsites.net/api/${logicAppResources.mappingFunction.route}?code=${mappingExecuteFunctionHostDefaultKey}'
var movuApimGatewayUrl = catalog.outputs.apim.primary.gatewayUrl

module catalog 'br:acrappintdevwe.azurecr.io/bicep/infra-catalog/catalog:3.6-preview' = {
  name: '${deployment().name}_cat'
  params: {
    env: logicAppResources.environment
  }
}

var storageAccountName = replace('sta${catalog.outputs.infra.naming.infix}${logicAppResources.nameSuffix}', '-', '')
var appInsightsName = 'appi-${catalog.outputs.infra.naming.infix}-${logicAppResources.nameSuffix}'

resource law 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: logicAppResources.logAnalytics.workspaceName
  scope: resourceGroup(logicAppResources.logAnalytics.resourceGroupName)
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
      'hidden-title': 'Movu Warehousing (streaming to: ${logicAppResources.logAnalytics.workspaceName})'
    }
    workspaceResourceId: law.id
  }
}

// Application Insights Billing — Daily Cap (0.1 GB)
module appInsightsBilling 'modules/appinsights-billing.bicep' = {
  name: '${deployment().name}_ai_billing'
  params: {
    appInsightsName: appInsightsName
  }
  dependsOn: [
    appInsights
  ]
}

module rawStorageContainers '../_modules/storage-containers.bicep' = {
  name: '${deployment().name}_rawstorage'
  scope: resourceGroup(logicAppResources.rawStorage.resourceGroupName)
  params: {
    storageSettings: {
      information: {
        name: logicAppResources.rawStorage.accountName
        BlobContainers: [
          {
            Name: logicAppResources.rawStorage.notificationContainerName
            Access: 'None'
          }
          {
            Name: logicAppResources.rawStorage.orderContainerName
            Access: 'None'
          }
        ]
      }
    }
  }
}

module rawStorageBlobDataContributor 'modules/storage-blob-role-assignment.bicep' = {
  name: '${deployment().name}_rawstorage_role'
  scope: resourceGroup(logicAppResources.rawStorage.resourceGroupName)
  params: {
    storageAccountName: logicAppResources.rawStorage.accountName
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    userAssignedIdentityResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    roleDefinitionId: storageBlobDataContributorRoleDefinitionId
  }
}

module serviceBusDataSender 'modules/servicebus-role-assignment.bicep' = {
  name: '${deployment().name}_servicebus_sender'
  scope: resourceGroup(logicAppResources.serviceBus.resourceGroupName)
  params: {
    serviceBusNamespaceName: logicAppResources.serviceBus.namespaceName
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    userAssignedIdentityResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    roleDefinitionId: serviceBusDataSenderRoleDefinitionId
  }
}

module keyVaultSecretsOfficer 'modules/keyvault-role-assignment.bicep' = if (!empty(deployServicePrincipalObjectId)) {
  name: '${deployment().name}_kv_secrets_officer'
  scope: resourceGroup(logicAppResources.logAnalytics.resourceGroupName)
  params: {
    keyVaultName: catalog.outputs.keyVault.primary.name
    principalId: deployServicePrincipalObjectId
    roleDefinitionId: keyVaultSecretsOfficerRoleDefinitionId
  }
}

// ============================================================================
// Logic App Standard
// ============================================================================

module logicApp 'la-stdrd/la-standard-movu.bicep' = {
  name: '${deployment().name}_la'
  params: {
    appInsightsName: appInsights.outputs.name
    cosmosGetArtifactCallbackUrl: cosmosGetArtifactCallbackUrl
    cosmosGetInterfaceCallbackUrl: cosmosGetInterfaceCallbackUrl
    environmentShortName: catalog.outputs.infra.environment
    legacyKeyVaultName: catalog.outputs.keyVault.legacy.name
    keyVaultName: catalog.outputs.keyVault.primary.name
    location: location
    logicAppResources: logicAppResources
    mappingExecuteFunctionUrl: mappingExecuteFunctionUrl
    movuApimGatewayUrl: movuApimGatewayUrl
    appServicePlan: {
      name: catalog.outputs.Common.appServicePlans.laStandard02.name
      resourceGroup: catalog.outputs.Common.resourceGroupName
    }
    resourceInfix: catalog.outputs.infra.naming.infix
    storageAccountName: storageAccount.outputs.name
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
    uamiResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
  }
}

module inboundConsumption 'la-consumption/logicapp-consumption-movu-inbound.bicep' = {
  name: '${deployment().name}_movu_inbound'
  params: {
    inboundTopicName: 'sbst-mesh-warehousing-inbound'
    location: location
    notificationContainerName: logicAppResources.rawStorage.notificationContainerName
    rawStorageAccountName: logicAppResources.rawStorage.accountName
    resourceInfix: catalog.outputs.infra.naming.infix
    serviceBusNamespaceName: logicAppResources.serviceBus.namespaceName
    serviceBusResourceGroupName: logicAppResources.serviceBus.resourceGroupName
    uamiResourceGroupName: catalog.outputs.infra.managedIdentity.primary.resourceGroupName
    userAssignedIdentityName: catalog.outputs.infra.managedIdentity.primary.name
  }
  dependsOn: [
    rawStorageContainers
    rawStorageBlobDataContributor
    serviceBusDataSender
    keyVaultSecretsOfficer
  ]
}

module serviceBusMesh 'modules/servicebus-mesh.bicep' = {
  name: '${deployment().name}_sbmesh'
  params: {
    orchestrationProfileId: logicAppResources.serviceBus.orchestrationProfileId
    serviceBusResourceGroupName: logicAppResources.serviceBus.resourceGroupName
    serviceBusNamespaceName: logicAppResources.serviceBus.namespaceName
    sapForwardTopicName: logicAppResources.serviceBus.sapForwardTopicName
  }
  dependsOn: [
    logicApp
  ]
}

output logicAppName string = logicApp.outputs.logicAppName
output inboundWebhookLogicAppName string = inboundConsumption.outputs.logicAppName
