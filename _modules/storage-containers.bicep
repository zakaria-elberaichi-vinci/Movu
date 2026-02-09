// --- [ Parameters ] ---

param storageSettings object

// ---- [ Existing Resources ] ----

resource existing_infra_storageaccount 'Microsoft.Storage/storageAccounts@2022-09-01' existing = {
  name: storageSettings.information.name
}
resource existing_infra_blob 'Microsoft.Storage/storageAccounts/blobServices@2022-09-01' existing = {
  parent: existing_infra_storageaccount
  name: 'default'
}

// --- [ Modules ] ---
resource StorageContainerCreate 'Microsoft.Storage/storageAccounts/blobServices/containers@2022-09-01' = [
  for BlobContainer in storageSettings.information.BlobContainers: {    
    parent: existing_infra_blob
    name: BlobContainer.Name
    properties: {
      publicAccess: BlobContainer.Access
    }
  }
]


