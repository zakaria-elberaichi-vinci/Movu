using '_main.bicep'

param environment = 'prd'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-prd-ne-lw-common'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {}
  tags: {
    CostCenter: '1100X70301'
    Environment: 'prd'
    Application: 'logisticswarehousing'
  }
}

param sharedSettings = {
  commonStorageAccountName: 'cdbs-appint-prd-ne-common'
  logAnalytics: {
    workspaceName: 'log-appint-prd-ne'
    resourceGroupName: 'rg-appint-prd-ne-infra'
  }
}
