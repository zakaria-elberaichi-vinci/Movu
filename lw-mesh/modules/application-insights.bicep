param appInsightsName string
param meshDisplayName string
param logAnalyticsWorkspaceName string
param logAnalyticsResourceGroupName string

resource logAnalyticsWorkspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: logAnalyticsWorkspaceName
  scope: resourceGroup(logAnalyticsResourceGroupName)
}

module appInsights 'br/public:avm/res/insights/component:0.4.1' = {
  name: '${deployment().name}_component'
  params: {
    applicationType: 'web'
    kind: 'other'
    name: appInsightsName
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
    retentionInDays: 90
    samplingPercentage: 1
    tags: {
      'hidden-title': '${meshDisplayName} Warehousing (streaming to: ${logAnalyticsWorkspaceName})'
    }
    workspaceResourceId: logAnalyticsWorkspace.id
  }
}

module appInsightsBilling 'appinsights-billing.bicep' = {
  name: '${deployment().name}_billing'
  params: {
    appInsightsName: appInsightsName
  }
  dependsOn: [
    appInsights
  ]
}

output name string = appInsights.outputs.name
