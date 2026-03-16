using '_main.bicep'

param logicAppResources = {
  environment: 'dev'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-dev-we-lw-movu'
  appServicePlan: {
    // TODO: Replace with actual ASP resource ID once deployed and added to catalog
    resourceId: '/subscriptions/69a1daaf-34db-4105-9a3d-4d2a46fd6800/resourceGroups/rg-appint-dev-we-lw-common/providers/Microsoft.Web/serverfarms/asp-appint-dev-we-lw-placeholder'
  }
  appInsights: {
    name: 'ai-appint-dev-we-movu'
    workspaceId: '/subscriptions/69a1daaf-34db-4105-9a3d-4d2a46fd6800/resourceGroups/rg-appint-dev-we-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-dev-we'
  }
  storageAccount: {
    name: 'staappintdevwemovu'
  }
  serviceBus: {
    // TODO: Replace RCVPRN_PLACEHOLDER with the actual RCVPRN for Movu (e.g., 'BEMOVU1120')
    sapForwardTopicName: 'sbst-pubsub-app-integration-RCVPRN_PLACEHOLDER-dev01'
  }
}
