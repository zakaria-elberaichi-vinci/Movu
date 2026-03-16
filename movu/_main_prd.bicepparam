using '_main.bicep'

param logicAppResources = {
  environment: 'prd'
  nameSuffix: 'movu'
  resourceGroup: 'rg-appint-prd-ne-lw-movu'
  appServicePlan: {
    // TODO: Replace with actual ASP resource ID once deployed and added to catalog
    resourceId: '/subscriptions/TODO/resourceGroups/rg-appint-prd-ne-lw-common/providers/Microsoft.Web/serverfarms/asp-appint-prd-ne-lw-placeholder'
  }
  appInsights: {
    name: 'ai-appint-prd-ne-movu'
    workspaceId: '/subscriptions/TODO/resourceGroups/rg-appint-prd-ne-infra/providers/Microsoft.OperationalInsights/workspaces/log-appint-prd-ne'
  }
  storageAccount: {
    name: 'staappintprdnemovu'
  }
  serviceBus: {
    // TODO: Replace RCVPRN_PLACEHOLDER with the actual RCVPRN for Movu
    sapForwardTopicName: 'sbst-pubsub-app-integration-RCVPRN_PLACEHOLDER-prd01'
  }
}
