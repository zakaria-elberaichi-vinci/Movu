/*param ServiceBus object




// param StandardLogicAppResources object
param location string = resourceGroup().location
param SapFtp object
param SapBiFtp object
param SapRFC object
param SapStandardLogicAppResources object
param Functions object
param sbSubscriptions array
param LogicApps object
param SapRcvStandardLogicAppResources object
param apim object
*/
param Infra object
param KeyVault object
param CommonDatamapperLogicAppResources object
param location string = resourceGroup().location
param userAssignedManagedIdentityName string
param StorageAccount object

/*resource existing_keyvault 'Microsoft.KeyVault/vaults@2019-09-01' existing = {
  name: KeyVault.information.name
  scope: resourceGroup('${subscription().subscriptionId}', KeyVault.information.resourceGroup)
}*/

//Create App Service Plan (asp-appint-dev-la-standard-sap01)
module asp_la_standard_sap01 'br/public:avm/res/web/serverfarm:0.2.2' = {
  name: '${deployment().name}_asp_sap01'
  params: {
    name: CommonDatamapperLogicAppResources.information.serverFarm.name
    skuCapacity: 1
    skuName: toLower(Infra.environment.shortName) == 'dev' ? 'WS1' : 'WS2'
    location: location
    kind: 'Elastic'
    maximumElasticWorkerCount: 20
  }
}

//Create application insights (appInsights-appint-dev-la-standard-sap01)
module appInsights_la_standard_sap01 'br/public:avm/res/insights/component:0.4.1' = {
  name: '${deployment().name}_ai_sap01'
  params: {
    name: CommonDatamapperLogicAppResources.information.applicationInsights.name
    workspaceResourceId: Infra.monitoring.workspaceid
    kind: 'other'
    applicationType: 'web'
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
    retentionInDays: 90
  }
}

//Create storage account (staappintdevlastdsap01)
module sta_la_standard_sap01 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: '${deployment().name}_sta_sap01'
  params: {
    name: CommonDatamapperLogicAppResources.information.storageAccount.name
    location: location
    publicNetworkAccess: 'Enabled'
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
  }
}

module PUR_MOD_La_Standard_SAP 'datamapper/LogicAppStandard_Resource/la-stndrd-lw-datamapper.bicep' = {
  name: '${deployment().name}_stndrd_sap'
  params: {
    nameSuffix: CommonDatamapperLogicAppResources.information.nameSuffix
    location: location
    Infra: Infra
    KeyVault: KeyVault
    userAssignedManagedIdentityName: userAssignedManagedIdentityName
    blobConnectionStringSecretName: 'InfraStorage'
    serviceBusConnectionStringSecretName: 'InfraServiceBusConnection'
    eventGridAccessKeySecretName: 'eventGridPublisher-accessKey'
    eventGridTopicEndpointSecretName: 'eventGridPublisher-topicEndpoint'
    integrationSqlDbConnStringSecretName: 'InfraSqlConnection'
    StndrdSndGenericIDocSAPSubscriptionName: CommonDatamapperLogicAppResources.environment.serviceBus.subscriptionName
     appInsightsName: appInsights_la_standard_sap01.outputs.name
    appServicePlanName: asp_la_standard_sap01.outputs.name
    storageAccountName: sta_la_standard_sap01.outputs.name
    StorageAccount: StorageAccount
  }
}

module PUR_MOD_La_Standard_SAP_Rcv 'LogicAppStandard_Resource/la-stndrd-sap-rcv.bicep' = {
  name: '${deployment().name}_stndrd_sap_rcv'
  params: {
    nameSuffix: SapRcvStandardLogicAppResources.information.nameSuffix
    location: location
    Infra: Infra
    KeyVault: KeyVault
    Functions: Functions
    userAssignedManagedIdentityName: userAssignedManagedIdentityName
    blobConnectionStringSecretName: 'InfraStorage'
    serviceBusConnectionStringSecretName: 'InfraServiceBusConnection'
    eventGridAccessKeySecretName: 'eventGridPublisher-accessKey'
    eventGridTopicEndpointSecretName: 'eventGridPublisher-topicEndpoint'
    integrationSqlDbConnStringSecretName: 'InfraSqlConnection'
    sapRFCPwdSecretName: SapRFC.authentication.secretName
    sapRFC: SapRFC
    SapRcvStandardLogicAppResources: SapRcvStandardLogicAppResources
    appInsightsName: appInsights_la_standard_sap02.outputs.name
    appServicePlanName: asp_la_standard_sap01.outputs.name
    storageAccountName: sta_la_standard_sap02.outputs.name
    infraStorageAccountName: StorageAccount.information.name
    apim: apim
  }
}

