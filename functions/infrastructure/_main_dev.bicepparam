using '_main.bicep'

param environment = 'dev'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-dev-we-logisticswarehousing'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {}
  tags: {
    CostCenter: '1100X70301'
    Environment: 'dev'
    Application: 'logisticswarehousing'
  }
}

param sharedSettings = {
  commonResourceGroupName: 'rg-appint-dev-we-common'
  commonStorageAccountName: 'cdbs-appint-dev-we-common'
  managedIdentity: {
    name: 'uami-appint-dev-we-infra'
    resourceGroupName: 'rg-appint-dev-we-infra'
  }
  logAnalytics: {
    workspaceName: 'log-appint-dev-we'
    resourceGroupName: 'rg-appint-dev-we-infra'
  }
}
