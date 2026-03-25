targetScope = 'resourceGroup'

param serviceBusNamespaceName string
param userAssignedIdentityName string
param userAssignedIdentityResourceGroupName string
param roleDefinitionId string

resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2024-01-01' existing = {
  name: serviceBusNamespaceName
}

resource userAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: userAssignedIdentityName
  scope: resourceGroup(subscription().subscriptionId, userAssignedIdentityResourceGroupName)
}

resource roleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBusNamespace.id, userAssignedIdentity.id, roleDefinitionId)
  scope: serviceBusNamespace
  properties: {
    principalId: userAssignedIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: roleDefinitionId
  }
}
