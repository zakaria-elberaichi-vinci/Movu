using '_main.bicep'

param environment = 'qpa'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-qpa-we-logisticswarehousing'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {}
  tags: {
    CostCenter: '1100X70301'
    Environment: 'qpa'
    Application: 'logisticswarehousing'
  }
}

param sharedSettings = {
  commonResourceGroupName: 'rg-appint-qpa-we-common'
  commonStorageAccountName: 'cdbs-appint-qpa-we-common'
  managedIdentity: {
    name: 'uami-appint-qpa-we-infra'
    resourceGroupName: 'rg-appint-qpa-we-infra'
  }
  logAnalytics: {
    workspaceName: 'log-appint-qpa-we'
    resourceGroupName: 'rg-appint-qpa-we-infra'
  }
}
