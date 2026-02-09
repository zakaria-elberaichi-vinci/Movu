using '_main.bicep'

param infrastructure = {
  environment: {
    resourceGroup: 'rg-app-integration-prd-infra'
    resourceInfix: 'appint-prd'
    shortName: 'prd'
    resourceInfixv1: 'appint-prd-ne'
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
  storageAccount: {
    name: 'staappintprdnelwcommon'
  }
}
