targetScope = 'subscription'

param managedIdentityName string
param managedIdentityResourceGroupName string

var managedIdentityResourceId = extensionResourceId(
  format('/subscriptions/{0}/resourceGroups/{1}', subscription().subscriptionId, managedIdentityResourceGroupName),
  'Microsoft.ManagedIdentity/userAssignedIdentities',
  managedIdentityName)
var managedIdentity = reference(managedIdentityResourceId, '2023-01-31', 'full')

output resourceId string = managedIdentityResourceId
output clientId string = managedIdentity.properties.clientId
output principalId string = managedIdentity.properties.principalId
