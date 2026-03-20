using '_main.bicep'

param environment = 'prd'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-prd-ne-logisticswarehousing'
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
  commonResourceGroupName: 'rg-appint-prd-ne-common'
  commonStorageAccountName: 'cdbs-appint-prd-ne-common'
  managedIdentity: {
    name: 'uami-appint-prd-ne-infra'
    resourceGroupName: 'rg-appint-prd-ne-infra'
  }
  logAnalytics: {
    workspaceName: 'log-appint-prd-ne'
    resourceGroupName: 'rg-appint-prd-ne-infra'
  }
}
