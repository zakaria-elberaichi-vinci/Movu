param storageAccountName string
param managedIdentity object
param roleDefinitionId string
param commonResourceGroupName string

module roleAssignment 'role-assignment.bicep' = {
  name: 'ra'
  scope: resourceGroup(commonResourceGroupName)
  params: {
    roleDefinitionId: roleDefinitionId
    storageAccountName: storageAccountName
    managedIdentity: managedIdentity
    resourceGroupName: commonResourceGroupName
  }
}
