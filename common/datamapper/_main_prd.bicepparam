using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-prd-infra'
    resourceInfix: 'appint-prd'
    shortName: 'prd'
    resourceInfixv1: 'appint-prd-ne'
  }
  monitoring: {
    workspaceId: '/subscriptions/1eb20dec-737c-4029-9e8c-5735c05d7629/resourceGroups/rg-app-integration-prd-infra/providers/Microsoft.OperationalInsights/workspaces/log-app-integration-prd01'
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
