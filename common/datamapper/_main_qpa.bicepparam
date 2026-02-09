using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-qpa-infra'
    resourceInfix: 'appint-qpa'
    shortName: 'qpa'
    resourceInfixv1: 'appint-qpa-we'
  }
  monitoring: {
    workspaceId: '/subscriptions/3c8c2084-9a93-462b-aa5c-e52ff20db9bc/resourceGroups/rg-appint-qpa-we-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-qpa-we'
  }
}

param keyVault = {
  name: 'kv-app-integration-qpa01'
  resourceGroup: 'rg-app-integration-qpa-infra'
}

param userAssignedIdentityName = 'mi-app-integration-qpa-uami'

param logicAppResources = {
  nameSuffix: 'lw-common'
  resourceGroup: 'rg-appint-qpa-we-lw-common'
  appServicePlan: {
    name: 'asp-appint-qpa-we-lw-common'
  }
  appInsights: {
    name: 'ai-appint-qpa-we-lw-common'
  }
  storageAccount: {
    name: 'staappintqpawelwcommon'
  }
}
