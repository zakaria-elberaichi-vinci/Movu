using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-dev-infra'
    resourceInfix: 'appint-dev'
    shortName: 'dev'
    resourceInfixv1: 'appint-dev-we'
  }
}

param keyVault = {
  name: 'kv-app-integration-dev01'
  resourceGroup: 'rg-app-integration-dev-infra'
}

param userAssignedIdentityName = 'mi-app-integration-dev-uami'

param logicAppResources = {
  nameSuffix: 'common'
  resourceGroup: 'rg-appint-dev-we-common'
  appServicePlan: {
    name: 'asp-appint-dev-la-std-common'
  }
  appInsights: {
    name: 'ai-appint-dev-la-std-common'
  }
  storageAccount: {
    name: 'staappintdevlastdcommon'
  }
}
