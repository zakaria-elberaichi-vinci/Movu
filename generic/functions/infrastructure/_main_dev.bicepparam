using '_main.bicep'

param environment = 'dev'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-dev-we-logisticswarehousing'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {}
}

