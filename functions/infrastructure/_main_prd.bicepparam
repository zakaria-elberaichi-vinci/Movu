using '_main.bicep'

param environment = 'prd'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-prd-ne-lw'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {
    MapperPlatform__Storage__DefaultAccountName: 'staappintegrationprd01'
  }
}

param sharedSettings = {
  logAnalytics: {
    workspaceName: 'log-appint-prd-ne'
    resourceGroupName: 'rg-appint-prd-ne-infra'
  }
}
