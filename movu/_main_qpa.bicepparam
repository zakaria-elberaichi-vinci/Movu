using '_main.bicep'

param logicAppResources = {
  environment: 'qpa'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-qpa-we-lw-movu'
  appServicePlan: {
    // TODO: Replace with actual ASP resource ID once deployed and added to catalog
    resourceId: '/subscriptions/TODO/resourceGroups/rg-appint-qpa-we-lw-common/providers/Microsoft.Web/serverfarms/asp-appint-qpa-we-lw-placeholder'
  }
  appInsights: {
    name: 'ai-appint-qpa-we-movu'
    workspaceId: '/subscriptions/TODO/resourceGroups/rg-appint-qpa-we-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-qpa-we'
  }
  storageAccount: {
    name: 'staappintqpawemovu'
  }
  serviceBus: {
    // TODO: Replace RCVPRN_PLACEHOLDER with the actual RCVPRN for Movu
    sapForwardTopicName: 'sbst-pubsub-app-integration-RCVPRN_PLACEHOLDER-qpa01'
  }
}
