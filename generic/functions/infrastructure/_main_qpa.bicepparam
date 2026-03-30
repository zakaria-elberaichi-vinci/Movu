using '_main.bicep'

param environment = 'qpa'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-qpa-we-logisticswarehousing'
  resourceGroupNameSuffix: 'logisticswarehousing'
  contractVersion: '1.0.0'
  functionAppEnvVar: {}
}

