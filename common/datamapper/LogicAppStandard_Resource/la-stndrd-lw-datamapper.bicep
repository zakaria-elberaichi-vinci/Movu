param Infra object
param KeyVault object
param Functions object
param userAssignedManagedIdentityName string
param sapRFC object
param nameSuffix string
param SapRcvStandardLogicAppResources object

param blobConnectionStringSecretName string
param serviceBusConnectionStringSecretName string
param eventGridAccessKeySecretName string
param eventGridTopicEndpointSecretName string
param sapRFCPwdSecretName string
param integrationSqlDbConnStringSecretName string

param appInsightsName string
param appServicePlanName string
param storageAccountName string
param location string = resourceGroup().location

param apim object

param infraStorageAccountName string

var logicAppName = 'la-${Infra.Environment.resourceInfixv1}-${nameSuffix}'
var vNetResourceId = resourceId(
  subscription().subscriptionId,
  'rg-${Infra.environment.resourceInfix}${Infra.network.RgPostfix}',
  'Microsoft.Network/virtualNetworks',
  Infra.network.VnetName
)

// --- [ EXISTING RESOURCES ] ---
resource existing_mi_userassigned 'Microsoft.ManagedIdentity/userAssignedIdentities@2018-11-30' existing = {
  name: userAssignedManagedIdentityName
  scope: resourceGroup('${subscription().subscriptionId}', Infra.environment.resourceGroup)
}
resource existing_appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}
resource existing_laAppServicePlan 'Microsoft.Web/serverfarms@2022-09-01' existing = {
  name: appServicePlanName
}
resource existing_storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' existing = {
  name: storageAccountName
}
resource existing_apim 'Microsoft.ApiManagement/service@2022-08-01' existing = {
  name: apim.v2.Name
  scope: resourceGroup(apim.v2.ResourceGroup)
  resource apis 'apis' existing = {
    name: 'router-rfc-inbound'
  }
}

// Reference to the existing Function App
resource functionAppCommon01 'Microsoft.Web/sites@2022-03-01' existing = {
  name: 'func-${Infra.environment.resourceInfixv1}-common01'
  scope: resourceGroup('rg-${Infra.environment.resourceInfixv1}-common')
}

// --- [ RESOURCES TO BE DEPLOYED ] ---

resource LaStandardLogicApp 'Microsoft.Web/sites@2021-03-01' = {
  name: logicAppName
  location: location
  tags: {
    'hidden-link: /app-insights-resource-id': existing_appInsights.id
  }
  kind: 'functionapp,workflowapp'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${existing_mi_userassigned.id}': {}
    }
  }
  properties: {
    enabled: true
    hostNameSslStates: [
      {
        name: '${logicAppName}.azurewebsites.net'
        sslState: 'Disabled'
        hostType: 'Standard'
      }
      {
        name: '${logicAppName}.scm.azurewebsites.net'
        sslState: 'Disabled'
        hostType: 'Repository'
      }
    ]
    serverFarmId: existing_laAppServicePlan.id
    reserved: false
    isXenon: false
    hyperV: false
    siteConfig: {
      numberOfWorkers: 1
      acrUseManagedIdentityCreds: false
      alwaysOn: false
      http20Enabled: false
      functionAppScaleLimit: 0
      minimumElasticInstanceCount: 1
      appSettings: [
        {
          name: 'APPINSIGHTS_INSTRUMENTATIONKEY'
          value: reference(existing_appInsights.id, '2015-05-01').InstrumentationKey
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: existing_appInsights.properties.ConnectionString
        }
        {
          name: 'APP_KIND'
          value: 'workflowApp'
        }
        {
          name: 'AzureFunctionsJobHost__extensionBundle__id'
          value: 'Microsoft.Azure.Functions.ExtensionBundle.Workflows'
        }
        {
          name: 'AzureFunctionsJobHost__extensionBundle__version'
          value: '[1.*, 2.0.0)'
        }
        {
          name: 'AzureWebJobsStorage'
          value: 'DefaultEndpointsProtocol=https;AccountName=${existing_storageAccount.name};AccountKey=${listKeys(existing_storageAccount.id, '2019-04-01').keys[0].value};EndpointSuffix=core.windows.net'
        }
        {
          name: 'FUNCTIONS_EXTENSION_VERSION'
          value: '~4'
        }
        {
          name: 'AzureFunctionsWebHost__hostid'
          value: replace(guid(logicAppName), '-', '')
        }
        {
          name: 'FUNCTIONS_WORKER_RUNTIME'
          value: 'node'
        }
        {
          name: 'WEBSITE_CONTENTAZUREFILECONNECTIONSTRING'
          value: 'DefaultEndpointsProtocol=https;AccountName=${existing_storageAccount.name};AccountKey=${listKeys(existing_storageAccount.id, '2019-04-01').keys[0].value};EndpointSuffix=core.windows.net'
        }
        {
          name: 'environment'
          value: Infra.environment.shortName
        }
        {
          name: 'WEBSITE_NODE_DEFAULT_VERSION'
          value: '~14'
        }
        {
          name: 'blob_connectionString'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${blobConnectionStringSecretName})'
        }
        {
          name: 'servicebus_connectionString'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${serviceBusConnectionStringSecretName})'
        }
        {
          name: 'eventGridPublisher_accessKey'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${eventGridAccessKeySecretName})'
        }
        {
          name: 'eventGridPublisher_topicEndpoint'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${eventGridTopicEndpointSecretName})'
        }
        {
          name: 'integration_sqldb_connectionString'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${integrationSqlDbConnStringSecretName})'
        }
        {
          name: 'functionToolsHostName'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${Functions.Tools.HostNameSecretName})'
        }
        {
          name: 'sap_appServer_host'
          value: sapRFC.applicationServer.host
        }
        {
          name: 'sap_appServer_service'
          value: sapRFC.applicationServer.service
        }
        {
          name: 'sap_appServer_systemNumber'
          value: sapRFC.applicationServer.systemNumber
        }
        {
          name: 'sap_appServer_client'
          value: sapRFC.applicationServer.client
        }
        {
          name: 'sap_appServer2_host'
          value: sapRFC.applicationServer2.host
        }
        {
          name: 'sap_appServer2_service'
          value: sapRFC.applicationServer2.service
        }
        {
          name: 'sap_appServer2_systemNumber'
          value: sapRFC.applicationServer2.systemNumber
        }
        {
          name: 'sap_appServer2_client'
          value: sapRFC.applicationServer2.client
        }
        {
          name: 'sap_rfc_userName'
          value: sapRFC.authentication.Username
        }
        {
          name: 'sap_rfc_password'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${sapRFCPwdSecretName})'
        }
        {
          name: 'WEBSITE_DNS_SERVER'
          value: Infra.network.dnsPrimaryServerName
        }
        {
          name: 'WEBSITE_DNS_ALT_SERVER'
          value: Infra.network.dnsAlternateServerName
        }
        {
          name: 'facommon01code'
          value: '@Microsoft.KeyVault(SecretUri=https://${KeyVault.information.name}.vault.azure.net/secrets/${functionAppCommon01.name}-code)'
        }
        {
          name: 'parsedc40url'
          value: 'https://${functionAppCommon01.properties.defaultHostName}/api/ParseDC40'
        }
        {
          name: 'sap_programid_raw'
          value: sapRFC.programId.raw
        }
        {
          name: 'sap_programid_lob'
          value: sapRFC.programId.lob
        }
        {
          name: 'storage_account_name'
          value: infraStorageAccountName
        }
        {
          name: 'apim_api_id'
          value: existing_apim::apis.id
        }
        {
          name: 'apim_base_url'
          value: '${existing_apim.properties.gatewayUrl}/router-rfc-inbound'
        }
        {
          name: 'apim_subscription_key'
          value: 'Ocp-Apim-Subscription-Key'
        }
        {
          name: 'Workflows.rcv-rfc-sap-sync2.FlowState'
          value: (sapRFC.applicationServer.host == sapRFC.applicationServer2.host) ? 'Disabled' : 'Enabled'
        }
      ]
      vnetPrivatePortsCount: int('${SapRcvStandardLogicAppResources.information.vnet.privatePortsCount}')
    }
    scmSiteAlsoStopped: false
    clientAffinityEnabled: false
    clientCertEnabled: false
    clientCertMode: 'Required'
    hostNamesDisabled: false
    containerSize: 1536
    dailyMemoryTimeQuota: 0
    httpsOnly: false
    redundancyMode: 'None'
    storageAccountRequired: false
    virtualNetworkSubnetId: '${vNetResourceId}/subnets/${Infra.network.SapSubnetName}'
    keyVaultReferenceIdentity: existing_mi_userassigned.id
  }
}

output La_Standard_SAPRcvLogicApp_Name string = logicAppName
