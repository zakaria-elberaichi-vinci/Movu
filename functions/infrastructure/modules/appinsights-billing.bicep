param appInsightsName string

// Application Insights Billing - Daily Cap (0.1 GB)
resource appiBilling 'Microsoft.Insights/components/CurrentBillingFeatures@2015-05-01' = {
  name: '${appInsightsName}/basic'
  properties: {
    CurrentBillingFeatures: 'Basic'
    DataVolumeCap: {
      Cap: json('0.1')
      WarningThreshold: 90
      ResetTime: 24
      StopSendNotificationWhenHitCap: true
    }
  }
}
