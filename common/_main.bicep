param infra object

// --- [ Deploy Infra Modules ] ---
module PUR_MOD_Infra 'Modules/_infra.bicep' = {
  name: '${deployment().name}_Infra'
  params: {
    Infra: Infra
    ServiceBus: ServiceBus
    StorageAccount: StorageAccount
    // StandardLogicAppResources: StandardLogicAppResources
    location: location
    KeyVault: KeyVault
    userAssignedManagedIdentityName: UserAssignedManagedIdentityName
    SapFtp: SapFtp
    Functions: Functions
    SapRFC: SapRFC
    SapStandardLogicAppResources: SapStandardRfcLogicAppResources
    SapRcvStandardLogicAppResources: SapRcvStandardLogicAppResources
    sbSubscriptions: sbSubscriptions
    LogicApps: LogicApps
    SapBiFtp: SapBiFtp
    apim: apim
  }
}

/
