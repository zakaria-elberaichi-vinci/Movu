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

