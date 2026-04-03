targetScope = 'resourceGroup'

param serviceBusNamespaceName string
param managedIdentityName string
param managedIdentityResourceGroupName string

var serviceBusDataSenderRoleDefinitionId = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
)
var managedIdentityResourceId = extensionResourceId(
  format('/subscriptions/{0}/resourceGroups/{1}', subscription().subscriptionId, managedIdentityResourceGroupName),
  'Microsoft.ManagedIdentity/userAssignedIdentities',
  managedIdentityName
)
var managedIdentityPrincipalId = reference(managedIdentityResourceId, '2023-01-31', 'full').principalId

resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' existing = {
  name: serviceBusNamespaceName
}

resource serviceBusDataSenderAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBusNamespace.id, managedIdentityResourceId, serviceBusDataSenderRoleDefinitionId)
  scope: serviceBusNamespace
  properties: {
    principalId: managedIdentityPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: serviceBusDataSenderRoleDefinitionId
  }
}
