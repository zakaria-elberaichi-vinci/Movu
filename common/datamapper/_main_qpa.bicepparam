using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-qpa-infra'
    resourceInfix: 'appint-qpa'
    shortName: 'qpa'
    resourceInfixv1: 'appint-qpa-we'
  }
}

param keyVault = {
  name: 'kv-app-integration-qpa01'
  resourceGroup: 'rg-app-integration-qpa-infra'
}

param userAssignedIdentityName = 'mi-app-integration-qpa-uami'

param logicAppResources = {
  nameSuffix: 'common'
  resourceGroup: 'rg-appint-qpa-we-common'
  appServicePlan: {
    name: 'asp-appint-qpa-la-std-common'
  }
  appInsights: {
    name: 'ai-appint-qpa-la-std-common'
  }
  storageAccount: {
    name: 'staappintqpalastdcommon'
  }
}
