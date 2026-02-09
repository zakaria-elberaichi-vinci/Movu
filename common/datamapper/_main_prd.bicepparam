using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-prd-infra'
    resourceInfix: 'appint-prd'
    shortName: 'prd'
    resourceInfixv1: 'appint-prd-ne'
  }
  monitoring: {
    workspaceId: '/subscriptions/0d443330-d1e8-4820-9301-bbc85fd536e5/resourceGroups/rg-appint-prd-ne-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-prd-ne'
  }
}

param keyVault = {
  name: 'kv-app-integration-prd01'
  resourceGroup: 'rg-app-integration-prd-infra'
}

param userAssignedIdentityName = 'mi-app-integration-prd-uami'

param logicAppResources = {
  nameSuffix: 'lw-common'
  resourceGroup: 'rg-appint-prd-ne-lw-common'
  appServicePlan: {
    name: 'asp-appint-prd-ne-lw-common'
  }
  appInsights: {
    name: 'ai-appint-prd-ne-lw-common'
  }
  storageAccount: {
    name: 'staappintprdnelwcommon'
  }
}
