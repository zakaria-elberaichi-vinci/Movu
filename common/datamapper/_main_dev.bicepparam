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
  nameSuffix: 'lw-common'
  resourceGroup: 'rg-appint-dev-we-lw-common'
  appServicePlan: {
    name: 'asp-appint-dev-we-lw-common'
  }
  appInsights: {
    name: 'ai-appint-dev-we-lw-common'
  }
  storageAccount: {
    name: 'staappintdevwelwcommon'
  }
}
