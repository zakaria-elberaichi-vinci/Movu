using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-dev-infra'
    resourceInfix: 'appint-dev'
    shortName: 'dev'
    resourceInfixv1: 'appint-dev-we'
  }
  monitoring: {
    workspaceId: '/subscriptions/1090159d-69df-4a92-944d-5870020612c9/resourceGroups/rg-app-integration-dev-infra/providers/Microsoft.OperationalInsights/workspaces/log-app-integration-dev01'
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
