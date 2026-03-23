using '_main.bicep'

param environment = 'dev'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-dev-we-lw-common'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {
    MapperPlatform__Storage__DefaultAccountName: 'staappintegrationdev01'
  }
  tags: {
    CostCenter: '1100X70301'
    Environment: 'dev'
    Application: 'logisticswarehousing'
  }
}

param sharedSettings = {
  commonStorageAccountName: 'staappintdevwefacommon03'
  logAnalytics: {
    workspaceName: 'log-appint-dev-we'
    resourceGroupName: 'rg-appint-dev-we-infra'
  }
}
