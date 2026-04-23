param name string
param location string

module storageAccount 'br/public:avm/res/storage/storage-account:0.13.2' = {
  name: '${deployment().name}_account'
  params: {
    name: name
    location: location
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
    publicNetworkAccess: 'Enabled'
  }
}

output name string = storageAccount.outputs.name
