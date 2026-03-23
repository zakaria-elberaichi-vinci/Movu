using '_main.bicep'

param environment = 'qpa'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-qpa-we-lw-common'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {
    MapperPlatform__Storage__DefaultAccountName: 'staappintegrationqpa01'
  }
  tags: {
    CostCenter: '1100X70301'
    Environment: 'qpa'
    Application: 'logisticswarehousing'
  }
}

param sharedSettings = {
  commonStorageAccountName: 'staappintqpawefacommon03'
  logAnalytics: {
    workspaceName: 'log-appint-qpa-we'
    resourceGroupName: 'rg-appint-qpa-we-infra'
  }
}
