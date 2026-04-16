using '_main.bicep'

param logicAppResources = {
  environment: 'prd'
  nameSuffix: 'lw-mesh'
  displayName: 'LW Mesh'
  businessFlow: 'lw-mesh'
  resourceGroup: 'rg-appint-prd-ne-lw'
  commonResourceGroupName: 'rg-appint-prd-ne-common'
  infraResourceGroupName: 'rg-appint-prd-ne-infra'
  serviceBus: {
    messageVersion: '1.0'
    sapForwardTopicName: 'sbst-pubsub-app-integration-bemovu1120-prd01'
    orchestrator: {
      subscriptionName: 'orchestrator-servicebus'
    }
    routes: {
      movuOutbound: {
        subscriptionName: 'movu-engine-outbound'
        filter: {
          domain: 'movu'
          action: 'outbound'
          service: 'wmtoid01'
          version: '1.0'
        }
      }
      movuInbound: {
        subscriptionName: 'movu-engine-inbound'
        filter: {
          domain: 'movu'
          action: 'inbound'
          service: 'wmtord'
          version: '1.0'
        }
      }
      sapInbound: {
        subscriptionName: 'sap-engine-inbound'
        filter: {
          domain: 'sap'
          action: 'inbound'
          service: 'wmtoco'
          version: '1.0'
        }
      }
      sapOutbound: {
        subscriptionName: 'sap-engine-outbound'
        filter: {
          domain: 'sap'
          action: 'outbound'
          service: 'wmtord'
          version: '1.0'
        }
      }
    }
  }
}
