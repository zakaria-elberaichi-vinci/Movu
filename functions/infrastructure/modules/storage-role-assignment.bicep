targetScope = 'subscription'

param resourceGroupName string
param storageAccountName string
param principalId string
param principalResourceId string
param roleDefinitionId string

module storageRoleAssignment 'storage-role-assignment-rg.bicep' = {
  name: 'storage-role-assignment'
  scope: resourceGroup(resourceGroupName)
  params: {
    storageAccountName: storageAccountName
    principalId: principalId
    principalResourceId: principalResourceId
    roleDefinitionId: roleDefinitionId
  }
}
