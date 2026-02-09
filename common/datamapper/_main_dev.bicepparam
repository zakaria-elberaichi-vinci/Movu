using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  nameSuffix: 'lw-common'
  resourceGroup: 'rg-appint-dev-we-lw-common'
  appServicePlan: {
    name: 'asp-appint-dev-we-lw-common'
  }
  appInsights: {
    name: 'ai-appint-dev-we-lw-common'
    workspaceId: '/subscriptions/69a1daaf-34db-4105-9a3d-4d2a46fd6800/resourceGroups/rg-appint-dev-we-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-dev-we'
  }
  storageAccount: {
    name: 'staappintdevwelwcommon'
  }
}
