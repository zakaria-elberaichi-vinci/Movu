using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  nameSuffix: 'lw-common'
  resourceGroup: 'rg-appint-qpa-we-lw-common'
  appServicePlan: {
    name: 'asp-appint-qpa-we-lw-common'
  }
  appInsights: {
    name: 'ai-appint-qpa-we-lw-common'
    workspaceId: '/subscriptions/3c8c2084-9a93-462b-aa5c-e52ff20db9bc/resourceGroups/rg-appint-qpa-we-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-qpa-we'
  }
  storageAccount: {
    name: 'staappintqpawelwcommon'
  }
}

