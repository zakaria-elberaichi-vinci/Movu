using '_main.bicep'

param logicAppResources = {
  environment: 'prd'
  nameSuffix: 'lw-common'
  resourceGroup: 'rg-appint-prd-ne-lw-common'
  appServicePlan: {
    name: 'asp-appint-prd-ne-lw-common'
  }
  appInsights: {
    name: 'ai-appint-prd-ne-lw-common'
    workspaceId: '/subscriptions/0d443330-d1e8-4820-9301-bbc85fd536e5/resourceGroups/rg-appint-prd-ne-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-prd-ne'
  }
  storageAccount: {
    name: 'staappintprdnelwcommon'
  }
}
