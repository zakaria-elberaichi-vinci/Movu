// types.bicep — Standardized type definitions for Azure infrastructure catalog
// All resources follow a consistent pattern with ResourceReference as base
// @description annotations show PRD values as examples

// ============================================================================
// Base Types
// ============================================================================

@export()
@description('Base reference for any Azure resource')
type ResourceReference = {
  @description('Azure resource name')
  name: string

  @description('Resource group containing this resource')
  resourceGroupName: string
}

@export()
@description('Polling configuration for triggers and subscriptions')
type PollingConfig = {
  @description('Polling frequency unit')
  frequency: 'Minute' | 'Hour' | 'Day'

  @description('Interval between polls')
  interval: int
}

// ============================================================================
// Infrastructure
// ============================================================================

@export()
@description('Environment and location metadata')
type Infra = {
  @description('dev | qpa | prd')
  environment: string

  @description('Azure region settings')
  location: {
    @description('northeurope')
    name: string

    @description('ne')
    shortName: string
  }

  @description('Resource naming conventions')
  naming: {
    @description('appint-prd-ne')
    infix: string

    @description('app-integration-prd')
    legacyInfix: string
  }

  @description('Infrastructure resource group')
  resourceGroup: {
    @description('rg-appint-prd-ne-infra')
    name: string

    @description('rg-app-integration-prd-infra')
    legacyName: string
  }

  @description('Managed identity settings')
  managedIdentity: {
    @description('Current managed identity')
    primary: {
      @description('uami-appint-prd-ne-infra')
      name: string

      @description('rg-appint-prd-ne-infra')
      resourceGroupName: string
    }

    @description('Legacy managed identity')
    legacy: {
      @description('mi-app-integration-prd-uami')
      name: string

      @description('rg-app-integration-prd-infra')
      resourceGroupName: string
    }
  }
}

// ============================================================================
// Messaging
// ============================================================================

@export()
@description('Azure Service Bus namespace and topics')
type ServiceBus = {
  @description('sbs-app-integration-prd01')
  name: string

  @description('rg-app-integration-prd-infra')
  resourceGroupName: string

  @description('Available topics')
  topics: {
    @description('sbst-pubsub-app-integration-prd01')
    general: string

    @description('sbst-pubsub-app-integration-sapftp-prd01')
    sapFtp: string

    @description('sbst-pubsub-app-integration-fileshare-prd01')
    fileshare: string

    @description('sbst-pubsub-app-integration-finance-prd01')
    financeLegacy: string

    @description('sbst-pubsub-appint-prd-ne-finance')
    finance: string

    @description('sbst-logging-app-integration-prd01')
    logging: string
  }

  @description('Polling intervals for different priority levels')
  pollingIntervals: {
    @description('1440 minutes')
    low: PollingConfig

    @description('60 minutes')
    medium: PollingConfig

    @description('10 minutes')
    high: PollingConfig
  }
}

@export()
@description('eg-app-integration-prd01')
type EventGrid = ResourceReference

// ============================================================================
// Storage
// ============================================================================

@export()
@description('Azure Storage accounts')
type Storage = {
  @description('rg-app-integration-prd-infra')
  resourceGroupName: string

  @description('Storage accounts by purpose')
  accounts: {
    @description('staappintegrationprd01')
    '01': string

    @description('staappintegrationprd02')
    '02': string

    @description('staappintegrationprd03')
    '03': string

    @description('staappintegrationprd04')
    '04': string

    @description('staappintegrationprd05')
    '05': string

    @description('staappintegrationprd06')
    '06': string
  }
}

// ============================================================================
// Security
// ============================================================================

@export()
@description('Azure Key Vault instances')
type KeyVault = {
  @description('Primary Key Vault - current')
  primary: {
    @description('kv-appint-prd-ne')
    name: string

    @description('rg-appint-prd-ne-infra')
    resourceGroupName: string
  }

  @description('Legacy Key Vault')
  legacy: {
    @description('kv-app-integration-prd01')
    name: string

    @description('rg-app-integration-prd-infra')
    resourceGroupName: string
  }

  @description('Customer-specific Key Vault')
  customers: {
    @description('kv-appint-prd-customers')
    name: string

    @description('rg-appint-prd-ne-infra')
    resourceGroupName: string
  }
}

// ============================================================================
// API Management
// ============================================================================

@export()
@description('Azure API Management service')
type Apim = {
  @description('Primary APIM instance - current')
  primary: {
    @description('apim-appint-prd-ne')
    name: string

    @description('rg-appint-prd-ne-infra')
    resourceGroupName: string

    @description('https://api.puratos.com')
    gatewayUrl: string
  }

  @description('Legacy APIM instance')
  legacy: {
    @description('apim-app-integration-prd')
    name: string

    @description('rg-app-integration-prd-infra')
    resourceGroupName: string
  }
}

// ============================================================================
// Integration
// ============================================================================

@export()
@description('Azure Integration Account')
type IntegrationAccount = {
  @description('ia-app-integration-prd')
  name: string

  @description('rg-app-integration-prd-infra')
  resourceGroupName: string
}

@export()
@description('SAP integration Logic Apps')
type SapLogicApp = {
  @description('rg-app-integration-prd-sap')
  resourceGroupName: string

  @description('Receiver Logic App - inbound from SAP')
  receiver: {
    @description('la-appint-prd-ne-standard-sap-rcv')
    name: string

    @description('Receiver workflows')
    workflows: {
      @description('rcv-idoclob-sap-async')
      idocLobAsync: string

      @description('rcv-idocraw-sap-async')
      idocRawAsync: string

      @description('rcv-rfc-sap-sync')
      rfcSync: string
    }
  }

  @description('RFC Logic App - outbound to SAP')
  rfc: {
    @description('la-appint-prd-ne-standard-sap-rfc')
    name: string

    @description('RFC workflows')
    workflows: {
      @description('rcv-ftp-sap-async')
      rcvFtp: string

      @description('snd-bapi-sap-sync')
      sndBapiSync: string

      @description('snd-ftp-sap-async')
      sndFtpAsync: string

      @description('snd-ftp-sap-sync')
      sndFtpSync: string

      @description('snd-idoc-rfc-sync')
      sndIdocRfcSync: string

      @description('snd-idoc-sap-async')
      sndIdocAsync: string

      @description('snd-rfc-sap-sync')
      sndRfcSync: string
    }
  }
}

// ============================================================================
// Compute
// ============================================================================

@export()
@description('Azure Function App with functions')
type FunctionAppInstance = {
  @description('Function App resource name')
  name: string

  @description('Resource group containing the Function App')
  resourceGroupName: string

  @description('Available functions - keys are camelCase function aliases, values are actual Azure function names')
  functions: object
}

@export()
@description('Collection of Function Apps organized by purpose')
type FunctionApps = {
  @description('func-appint-prd-ne-common01')
  sql: FunctionAppInstance

  @description('func-appint-prd-ne-common02')
  ftp: FunctionAppInstance

  @description('func-appint-prd-ne-common03')
  xml: FunctionAppInstance

  @description('func-appint-prd-ne-tools')
  tools: FunctionAppInstance
}
