using '_main.bicep'

param Infra = {
  environment: {
    resourceGroup: 'rg-app-integration-dev-infra'
    resourceGroupV2: 'rg-appint-dev-we-infra'
    shortName: 'dev'
    regionShortName: 'we'
  }
  managedIdentity: {
    name: 'mi-app-integration-dev-uami'
  }
  serviceBus: {
    name: 'sbs-app-integration-dev01'
  }
  eventGrid: {
    name: 'eg-app-integration-dev01'
  }
  storageAccount: {
    name: 'staappintegrationdev01'
  }
  keyVault: {
    name: 'kv-app-integration-dev01'
    nameV2: 'kv-appint-dev-we'
  }
  integrationAccount: {
    name: 'ia-app-integration-dev'
  }
  sql: {
    name: 'sqlsrv-app-integration-dev01'
    databaseName: 'Puratos-Integration'
    username: 'SqlServerAdmin'
  }
}

param InfraV2 = {
  environment: {
    resourceGroup: 'rg-appint-dev-we-infra'
    shortName: 'dev'
    regionShortName: 'we'
  }
  keyVault: {
    name: 'kv-appint-dev-we'
  }
}

param Common = {
  environment: {
    resourceGroup: 'rg-appint-dev-we-common'
  }
}

param CommonDatamapperLogicAppResources = {
  environment: {
    nameSuffix: 'standard-sap-rfc'
    resourceGroup: ''
    logicAppState: ''
    serverFarm: {
      name: ''
    }
    applicationInsights: {
      name: ''
    }
    storageAccount: {
      name: ''
    }
    serviceBus: {
      subscriptionName: 'dsqmlfqsj'
    }
  }
}

storageAccount: {
    name: 'staappintegrationdev01'
  }
