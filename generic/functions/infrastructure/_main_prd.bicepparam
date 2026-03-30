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

