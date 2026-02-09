using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-qpa-infra'
    resourceInfix: 'appint-qpa'
    shortName: 'qpa'
    resourceInfixv1: 'appint-qpa-we'
  }
  monitoring: {
    workspaceId: '/subscriptions/92d506d2-3c8c-4a9c-9c03-51bd1c68f23f/resourceGroups/rg-app-integration-qpa-infra/providers/Microsoft.OperationalInsights/workspaces/log-app-integration-qpa01'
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
