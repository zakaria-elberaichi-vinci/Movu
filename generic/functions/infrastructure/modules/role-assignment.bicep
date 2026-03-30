param storageAccountName string
param resourceGroupName string
param managedIdentity object
param roleDefinitionId string

var managedIdentityResourceId = extensionResourceId(
  format('/subscriptions/{0}/resourceGroups/{1}', subscription().subscriptionId, managedIdentity.resourceGroupName),
  'Microsoft.ManagedIdentity/userAssignedIdentities',
  managedIdentity.name)
var managedIdentityPrincipalId = reference(managedIdentityResourceId, '2023-01-31', 'full').principalId

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' existing = {
  name: storageAccountName
  scope: resourceGroup(resourceGroupName)
}

resource roleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, managedIdentityResourceId, roleDefinitionId)
  properties: {
    principalId: managedIdentityPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: roleDefinitionId
  }
}
