using '_main.bicep'

param environment = 'prd'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-prd-ne-lw'
  resourceGroupNameSuffix: 'logisticswarehousing'
  functionAppEnvVar: {
    OpenApi__AuthLevel__Document: 'Anonymous'
    OpenApi__AuthLevel__UI: 'Anonymous'
  }
}

param sharedSettings = {
  logAnalytics: {
    workspaceName: 'log-appint-prd-ne'
    resourceGroupName: 'rg-appint-prd-ne-infra'
  }
}
