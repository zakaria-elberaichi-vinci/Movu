param apimServiceName string
param keyVaultName string
param namedValues array
param identity object
param namedValuesLogicAppUrls array

resource apim 'Microsoft.ApiManagement/service@2022-09-01-preview' existing = {
  name: apimServiceName
}

resource existingKv 'Microsoft.KeyVault/vaults@2023-02-01' existing = {
  name: keyVaultName
  scope: resourceGroup(identity.userassigned.resourceGroup)
}

resource existingUserAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: identity.userassigned.name
  scope: resourceGroup(identity.userassigned.resourceGroup)
}

var namedValueSecretRefs = filter(namedValues, (value) => value.secret == true)
var namedValueTextRefs = filter(namedValues, (value) => value.secret == false)

resource namedValuesText 'Microsoft.ApiManagement/service/namedValues@2022-09-01-preview' = [
  for nv in namedValueTextRefs: {
    name: nv.name
    parent: apim
    properties: {
      displayName: nv.name
      value: nv.value
      secret: false
    }
  }
]

resource namedValuesSecret 'Microsoft.ApiManagement/service/namedValues@2022-09-01-preview' = [
  for nv in namedValueSecretRefs: {
    name: nv.name
    parent: apim
    properties: {
      displayName: nv.name
      secret: true
      keyVault: {
        secretIdentifier: '${existingKv.properties.vaultUri}secrets/${nv.value}'
        identityClientId: existingUserAssignedIdentity.properties.clientId
      }
    }
  }
]

resource infraManagedIdentityClientId 'Microsoft.ApiManagement/service/namedValues@2022-09-01-preview' = {
  name: 'infra-managed-identity-clientid'
  parent: apim
  properties: {
    displayName: 'infra-managed-identity-clientid'
    value: existingUserAssignedIdentity.properties.clientId
    secret: false
  }
}

resource namedValuesTriggerUrls 'Microsoft.ApiManagement/service/namedValues@2022-09-01-preview' = [
  for nv in namedValuesLogicAppUrls: {
    name: nv.name
    parent: apim
    properties: {
      displayName: nv.name
      secret: false
      value: replace(
        replace(
          listCallbackUrl(
            resourceId(nv.logicAppResourceGroup, 'Microsoft.Logic/workflows/triggers', nv.logicAppName, nv.triggerName),
            '2019-05-01'
          ).basePath,
          ':443',
          ''
        ),
        '/${nv.triggerName}/paths/invoke',
        ''
      )
    }
  }
]
