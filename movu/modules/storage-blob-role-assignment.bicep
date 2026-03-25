param storageAccountName string
param userAssignedIdentityName string
param userAssignedIdentityResourceGroupName string
param roleDefinitionId string

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' existing = {
  name: storageAccountName
}

resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup(subscription().subscriptionId, userAssignedIdentityResourceGroupName)
}

resource roleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, userAssignedIdentity.id, roleDefinitionId)
  scope: storageAccount
  properties: {
    principalId: reference(userAssignedIdentity.id, '2023-01-31', 'full').principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: roleDefinitionId
  }
}
