using '_main.bicep'

param environment = 'qpa'

param logisticsWarehousingSettings = {
  resourceGroupName: 'rg-appint-qpa-we-lw'
  resourceGroupNameSuffix: 'logisticswarehousing'
  functionAppEnvVar: {
    OpenApi__AuthLevel__Document: 'Anonymous'
    OpenApi__AuthLevel__UI: 'Anonymous'
  }
}

param sharedSettings = {
  logAnalytics: {
    workspaceName: 'log-appint-qpa-we'
    resourceGroupName: 'rg-appint-qpa-we-infra'
  }
}
