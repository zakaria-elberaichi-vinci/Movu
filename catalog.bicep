// catalog.bicep — Universal environment infrastructure catalog
// Provides IntelliSense and typed outputs for resources based on the 'env' parameter

import {
  Infra
  ServiceBus
  EventGrid
  Storage
  KeyVault
  Apim
  IntegrationAccount
  SapLogicApp
  FunctionApps
} from 'types/types.bicep'

@description('Target environment: dev | qpa | prd')
@allowed([
  'dev'
  'qpa'
  'prd'
])
param env string

var lowerEnv = toLower(env)

// ============================================================================
// Infrastructure
// ============================================================================

var infraCatalog = {
  dev: {
    environment: 'dev'
    location: {
      name: 'westeurope'
      shortName: 'we'
    }
    naming: {
      infix: 'appint-dev-we'
      legacyInfix: 'app-integration-dev'
    }
    resourceGroup: {
      name: 'rg-appint-dev-we-infra'
      legacyName: 'rg-app-integration-dev-infra'
    }
    managedIdentity: {
      primary: {
        name: 'uami-appint-dev-we-infra'
        resourceGroupName: 'rg-appint-dev-we-infra'
      }
      legacy: {
        name: 'mi-app-integration-dev-uami'
        resourceGroupName: 'rg-app-integration-dev-infra'
      }
    }
  }
  qpa: {
    environment: 'qpa'
    location: {
      name: 'westeurope'
      shortName: 'we'
    }
    naming: {
      infix: 'appint-qpa-we'
      legacyInfix: 'app-integration-qpa'
    }
    resourceGroup: {
      name: 'rg-appint-qpa-we-infra'
      legacyName: 'rg-app-integration-qpa-infra'
    }
    managedIdentity: {
      primary: {
        name: 'uami-appint-qpa-we-infra'
        resourceGroupName: 'rg-appint-qpa-we-infra'
      }
      legacy: {
        name: 'mi-app-integration-qpa-uami'
        resourceGroupName: 'rg-app-integration-qpa-infra'
      }
    }
  }
  prd: {
    environment: 'prd'
    location: {
      name: 'northeurope'
      shortName: 'ne'
    }
    naming: {
      infix: 'appint-prd-ne'
      legacyInfix: 'app-integration-prd'
    }
    resourceGroup: {
      name: 'rg-appint-prd-ne-infra'
      legacyName: 'rg-app-integration-prd-infra'
    }
    managedIdentity: {
      primary: {
        name: 'uami-appint-prd-ne-infra'
        resourceGroupName: 'rg-appint-prd-ne-infra'
      }
      legacy: {
        name: 'mi-app-integration-prd-uami'
        resourceGroupName: 'rg-app-integration-prd-infra'
      }
    }
  }
}

@description('Infrastructure settings for the selected environment')
output infra Infra = infraCatalog[lowerEnv]

// ============================================================================
// Messaging
// ============================================================================

var serviceBusCatalog = {
  dev: {
    name: 'sbs-app-integration-dev01'
    resourceGroupName: 'rg-app-integration-dev-infra'
    topics: {
      general: 'sbst-pubsub-app-integration-dev01'
      sapFtp: 'sbst-pubsub-app-integration-sapftp-dev01'
      fileshare: 'sbst-pubsub-app-integration-fileshare-dev01'
      financeLegacy: 'sbst-pubsub-app-integration-finance-dev01'
      finance: 'sbst-pubsub-appint-dev-we-finance'
      logging: 'sbst-logging-app-integration-dev01'
    }
    pollingIntervals: {
      low: {
        frequency: 'Minute'
        interval: 1440
      }
      medium: {
        frequency: 'Minute'
        interval: 1440 // DEV: same as low to reduce costs
      }
      high: {
        frequency: 'Minute'
        interval: 1440 // DEV: same as low to reduce costs
      }
    }
  }
  qpa: {
    name: 'sbs-app-integration-qpa01'
    resourceGroupName: 'rg-app-integration-qpa-infra'
    topics: {
      general: 'sbst-pubsub-app-integration-qpa01'
      sapFtp: 'sbst-pubsub-app-integration-sapftp-qpa01'
      fileshare: 'sbst-pubsub-app-integration-fileshare-qpa01'
      financeLegacy: 'sbst-pubsub-app-integration-finance-qpa01'
      finance: 'sbst-pubsub-appint-qpa-we-finance'
      logging: 'sbst-logging-app-integration-qpa01'
    }
    pollingIntervals: {
      low: {
        frequency: 'Minute'
        interval: 1440
      }
      medium: {
        frequency: 'Minute'
        interval: 60 // once per hour
      }
      high: {
        frequency: 'Minute'
        interval: 60 // QPA: same as medium
      }
    }
  }
  prd: {
    name: 'sbs-app-integration-prd01'
    resourceGroupName: 'rg-app-integration-prd-infra'
    topics: {
      general: 'sbst-pubsub-app-integration-prd01'
      sapFtp: 'sbst-pubsub-app-integration-sapftp-prd01'
      fileshare: 'sbst-pubsub-app-integration-fileshare-prd01'
      financeLegacy: 'sbst-pubsub-app-integration-finance-prd01'
      finance: 'sbst-pubsub-appint-prd-ne-finance'
      logging: 'sbst-logging-app-integration-prd01'
    }
    pollingIntervals: {
      low: {
        frequency: 'Minute'
        interval: 1440
      }
      medium: {
        frequency: 'Minute'
        interval: 60 // once per hour
      }
      high: {
        frequency: 'Minute'
        interval: 10 // every 10 minutes
      }
    }
  }
}

@description('Service Bus settings for the selected environment')
output serviceBus ServiceBus = serviceBusCatalog[lowerEnv]

var eventGridCatalog = {
  dev: {
    name: 'eg-app-integration-dev01'
    resourceGroupName: 'rg-app-integration-dev-infra'
  }
  qpa: {
    name: 'eg-app-integration-qpa01'
    resourceGroupName: 'rg-app-integration-qpa-infra'
  }
  prd: {
    name: 'eg-app-integration-prd01'
    resourceGroupName: 'rg-app-integration-prd-infra'
  }
}

@description('Event Grid settings for the selected environment')
output eventGrid EventGrid = eventGridCatalog[lowerEnv]

// ============================================================================
// Storage
// ============================================================================

var storageCatalog = {
  dev: {
    resourceGroupName: 'rg-app-integration-dev-infra'
    accounts: {
      '01': 'staappintegrationdev01'
      '02': 'staappintegrationdev02'
      '03': 'staappintegrationdev03'
      '04': 'staappintegrationdev04'
      '05': 'staappintegrationdev05'
      '06': 'staappintegrationdev06'
    }
  }
  qpa: {
    resourceGroupName: 'rg-app-integration-qpa-infra'
    accounts: {
      '01': 'staappintegrationqpa01'
      '02': 'staappintegrationqpa02'
      '03': 'staappintegrationqpa03'
      '04': 'staappintegrationqpa04'
      '05': 'staappintegrationqpa05'
      '06': 'staappintegrationqpa06'
    }
  }
  prd: {
    resourceGroupName: 'rg-app-integration-prd-infra'
    accounts: {
      '01': 'staappintegrationprd01'
      '02': 'staappintegrationprd02'
      '03': 'staappintegrationprd03'
      '04': 'staappintegrationprd04'
      '05': 'staappintegrationprd05'
      '06': 'staappintegrationprd06'
    }
  }
}

@description('Storage accounts for the selected environment')
output storage Storage = storageCatalog[lowerEnv]

// ============================================================================
// Security
// ============================================================================

var keyVaultCatalog = {
  dev: {
    primary: {
      name: 'kv-appint-dev-we'
      resourceGroupName: 'rg-appint-dev-we-infra'
    }
    legacy: {
      name: 'kv-app-integration-dev01'
      resourceGroupName: 'rg-app-integration-dev-infra'
    }
    customers: {
      name: 'kv-appint-dev-customers'
      resourceGroupName: 'rg-appint-dev-we-customers'
    }
  }
  qpa: {
    primary: {
      name: 'kv-appint-qpa-we'
      resourceGroupName: 'rg-appint-qpa-we-infra'
    }
    legacy: {
      name: 'kv-app-integration-qpa01'
      resourceGroupName: 'rg-app-integration-qpa-infra'
    }
    customers: {
      name: 'kv-appint-qpa-customers'
      resourceGroupName: 'rg-appint-qpa-we-infra'
    }
  }
  prd: {
    primary: {
      name: 'kv-appint-prd-ne'
      resourceGroupName: 'rg-appint-prd-ne-infra'
    }
    legacy: {
      name: 'kv-app-integration-prd01'
      resourceGroupName: 'rg-app-integration-prd-infra'
    }
    customers: {
      name: 'kv-appint-prd-customers'
      resourceGroupName: 'rg-appint-prd-ne-infra'
    }
  }
}

@description('Key Vault settings for the selected environment')
output keyVault KeyVault = keyVaultCatalog[lowerEnv]

// ============================================================================
// API Management
// ============================================================================

var apimCatalog = {
  dev: {
    primary: {
      name: 'apim-appint-dev-we'
      resourceGroupName: 'rg-appint-dev-we-infra'
      gatewayUrl: 'https://api-dev.puratos.com'
    }
    legacy: {
      name: 'apim-app-integration-dev'
      resourceGroupName: 'rg-app-integration-dev-infra'
    }
  }
  qpa: {
    primary: {
      name: 'apim-appint-qpa-we'
      resourceGroupName: 'rg-appint-qpa-we-infra'
      gatewayUrl: 'https://api-qpa.puratos.com'
    }
    legacy: {
      name: 'apim-app-integration-qpa'
      resourceGroupName: 'rg-app-integration-qpa-infra'
    }
  }
  prd: {
    primary: {
      name: 'apim-appint-prd-ne'
      resourceGroupName: 'rg-appint-prd-ne-infra'
      gatewayUrl: 'https://api.puratos.com'
    }
    legacy: {
      name: 'apim-app-integration-prd'
      resourceGroupName: 'rg-app-integration-prd-infra'
    }
  }
}

@description('APIM settings for the selected environment')
output apim Apim = apimCatalog[lowerEnv]

// ============================================================================
// Integration
// ============================================================================

var integrationAccountCatalog = {
  dev: {
    name: 'ia-app-integration-dev'
    resourceGroupName: 'rg-app-integration-dev-infra'
  }
  qpa: {
    name: 'ia-app-integration-qpa'
    resourceGroupName: 'rg-app-integration-qpa-infra'
  }
  prd: {
    name: 'ia-app-integration-prd'
    resourceGroupName: 'rg-app-integration-prd-infra'
  }
}

@description('Integration Account settings for the selected environment')
output integrationAccount IntegrationAccount = integrationAccountCatalog[lowerEnv]

var sapLogicAppCatalog = {
  dev: {
    resourceGroupName: 'rg-app-integration-dev-sap'
    receiver: {
      name: 'la-appint-dev-we-standard-sap-rcv'
      workflows: {
        idocLobAsync: 'rcv-idoclob-sap-async'
        idocRawAsync: 'rcv-idocraw-sap-async'
        rfcSync: 'rcv-rfc-sap-sync'
      }
    }
    rfc: {
      name: 'la-appint-dev-we-standard-sap-rfc'
      workflows: {
        rcvFtp: 'rcv-ftp-sap-async'
        sndBapiSync: 'snd-bapi-sap-sync'
        sndFtpAsync: 'snd-ftp-sap-async'
        sndFtpSync: 'snd-ftp-sap-sync'
        sndIdocRfcSync: 'snd-idoc-rfc-sync'
        sndIdocAsync: 'snd-idoc-sap-async'
        sndRfcSync: 'snd-rfc-sap-sync'
      }
    }
  }
  qpa: {
    resourceGroupName: 'rg-app-integration-qpa-sap'
    receiver: {
      name: 'la-appint-qpa-we-standard-sap-rcv'
      workflows: {
        idocLobAsync: 'rcv-idoclob-sap-async'
        idocRawAsync: 'rcv-idocraw-sap-async'
        rfcSync: 'rcv-rfc-sap-sync'
      }
    }
    rfc: {
      name: 'la-appint-qpa-we-standard-sap-rfc'
      workflows: {
        rcvFtp: 'rcv-ftp-sap-async'
        sndBapiSync: 'snd-bapi-sap-sync'
        sndFtpAsync: 'snd-ftp-sap-async'
        sndFtpSync: 'snd-ftp-sap-sync'
        sndIdocRfcSync: 'snd-idoc-rfc-sync'
        sndIdocAsync: 'snd-idoc-sap-async'
        sndRfcSync: 'snd-rfc-sap-sync'
      }
    }
  }
  prd: {
    resourceGroupName: 'rg-app-integration-prd-sap'
    receiver: {
      name: 'la-appint-prd-ne-standard-sap-rcv'
      workflows: {
        idocLobAsync: 'rcv-idoclob-sap-async'
        idocRawAsync: 'rcv-idocraw-sap-async'
        rfcSync: 'rcv-rfc-sap-sync'
      }
    }
    rfc: {
      name: 'la-appint-prd-ne-standard-sap-rfc'
      workflows: {
        rcvFtp: 'rcv-ftp-sap-async'
        sndBapiSync: 'snd-bapi-sap-sync'
        sndFtpAsync: 'snd-ftp-sap-async'
        sndFtpSync: 'snd-ftp-sap-sync'
        sndIdocRfcSync: 'snd-idoc-rfc-sync'
        sndIdocAsync: 'snd-idoc-sap-async'
        sndRfcSync: 'snd-rfc-sap-sync'
      }
    }
  }
}

@description('SAP Logic App settings for the selected environment')
output sapLogicApp SapLogicApp = sapLogicAppCatalog[lowerEnv]

// ============================================================================
// Compute
// ============================================================================

var functionAppsCatalog = {
  dev: {
    archiving: {
      name: 'func-app-integration-dev-archiving06'
      resourceGroupName: 'rg-app-integration-dev-functions'
      functions: {
        archiveOrchestrator: 'ArchiveOrchestrator_ServiceBusTrigger'
        functionArchiveOrchestrator: 'FunctionArchiveOrchestrator'
        functionGetCosmosDBLogicAppConfiguration: 'FunctionGetCosmosDBLogicAppConfiguration'
        functionGetLogicAppActionContent: 'FunctionGetLogicAppActionContent'
        functionGetLogicAppRunDetails: 'FunctionGetLogicAppRunDetails'
        functionSharePointUploadActionContent: 'FunctionSharePointUploadActionContent'
      }
    }
    consumption05: {
      name: 'func-app-integration-dev-consumption05'
      resourceGroupName: 'rg-app-integration-dev-functions'
      functions: {
        fixContentType: 'FixContentType'
        batchMergeXML: 'BatchMergeXML'
        generateCosmosAuthorization: 'GenerateCosmosAuthorization'
        getSHA256Hash: 'GetSHA256Hash'
        map: 'Map'
        readAndProcessEmails: 'ReadAndProcessEmailsFunction'
        sendEmail: 'SendEMail'
        unzipper: 'UnzipperFunction'
        verifySmimeRaw: 'VerifySmimeRaw'
        zipper: 'ZipperFunction'
        zipperMultipleFiles: 'ZipperFunctionMultipleFiles'
      }
    }
    common01: {
      name: 'func-appint-dev-we-common01'
      resourceGroupName: 'rg-appint-dev-we-common'
      functions: {
        executeSql: 'ExecuteSql'
        executeSqlAsync: 'ExecuteSqlAsyncFunction'
        executeSqlXml: 'ExecuteSqlXml'
        executeSqlXmlWebhook: 'ExecuteSqlXmlWebhook'
        executeSqlWebhook: 'ExecuteSqlWebhook'
        downloadFromFtp: 'DownloadFromFtp'
        deleteFromFtp: 'DeleteFromFtp'
        listFromFtp: 'ListFromFtp'
        mxWeighBridgeRead: 'MXWeighBridgeRead'
        parseDc40: 'ParseDC40'
        uploadToFtp: 'UploadToFtp'
      }
    }
    common02: {
      name: 'func-appint-dev-we-common02'
      resourceGroupName: 'rg-appint-dev-we-common'
      functions: {
        downloadFromFtp: 'DownloadFromFtp'
        deleteFromFtp: 'DeleteFromFtp'
        uploadToFtp: 'UploadToFtp'
      }
    }
    common03: {
      name: 'func-appint-dev-we-common03'
      resourceGroupName: 'rg-appint-dev-we-common'
      functions: {
        xmlTransformer: 'XmlTransformer'
        xmlValueMapper: 'XmlValueMapper'
      }
    }
    powersteering: {
      name: 'func-appint-dev-we-powersteering01'
      resourceGroupName: 'rg-appint-dev-we-powersteering'
      functions: {
        actualToIntermediate: 'ActualToIntermediate'
        commitToIntermediate: 'CommitToIntermediate'
        generateSapOrderXml: 'GenerateSapOrderXml'
        metricDetails: 'MetricDetails'
        metricTransformation: 'MetricTransformation'
        portfolio: 'Portfolio'
        project: 'Project'
        projectMetrics: 'ProjectMetrics'
        transformToOrderData: 'TransformToOrderData'
        updateMetricDetails: 'UpdateMetricDetails'
        updateMetricsData: 'UpdateMetricsData'
        updateProjectMetrics: 'UpdateProjectMetrics'
      }
    }
    tools: {
      name: 'func-appint-dev-we-tools'
      resourceGroupName: 'rg-app-integration-dev-functions'
      functions: {
        aesDecrypt: 'AESDecrypt'
        aesEncrypt: 'AESEncrypt'
        createMD5: 'CreateMD5'
        ediValueChanger: 'EdifactValueChanger'
        edifactValueChanger: 'EdifactValueChanger'
        encodingConverter: 'EncodingConverter'
        excelConverter: 'ExcelConverter'
        xPathValueChanger: 'XPathValueChanger'
      }
    }
  }
  qpa: {
    archiving: {
      name: 'func-app-integration-qpa-archiving06'
      resourceGroupName: 'rg-app-integration-qpa-functions'
      functions: {
        archiveOrchestrator: 'ArchiveOrchestrator_ServiceBusTrigger'
        functionArchiveOrchestrator: 'FunctionArchiveOrchestrator'
        functionGetCosmosDBLogicAppConfiguration: 'FunctionGetCosmosDBLogicAppConfiguration'
        functionGetLogicAppActionContent: 'FunctionGetLogicAppActionContent'
        functionGetLogicAppRunDetails: 'FunctionGetLogicAppRunDetails'
        functionSharePointUploadActionContent: 'FunctionSharePointUploadActionContent'
      }
    }
    consumption05: {
      name: 'func-app-integration-qpa-consumption05'
      resourceGroupName: 'rg-app-integration-qpa-functions'
      functions: {
        fixContentType: 'FixContentType'
        batchMergeXML: 'BatchMergeXML'
        generateCosmosAuthorization: 'GenerateCosmosAuthorization'
        getSHA256Hash: 'GetSHA256Hash'
        map: 'Map'
        readAndProcessEmails: 'ReadAndProcessEmailsFunction'
        sendEmail: 'SendEMail'
        unzipper: 'UnzipperFunction'
        verifySmimeRaw: 'VerifySmimeRaw'
        zipper: 'ZipperFunction'
        zipperMultipleFiles: 'ZipperFunctionMultipleFiles'
      }
    }
    common01: {
      name: 'func-appint-qpa-we-common01'
      resourceGroupName: 'rg-appint-qpa-we-common'
      functions: {
        executeSql: 'ExecuteSql'
        executeSqlAsync: 'ExecuteSqlAsyncFunction'
        executeSqlXml: 'ExecuteSqlXml'
        executeSqlXmlWebhook: 'ExecuteSqlXmlWebhook'
        executeSqlWebhook: 'ExecuteSqlWebhook'
        downloadFromFtp: 'DownloadFromFtp'
        deleteFromFtp: 'DeleteFromFtp'
        listFromFtp: 'ListFromFtp'
        mxWeighBridgeRead: 'MXWeighBridgeRead'
        parseDc40: 'ParseDC40'
        uploadToFtp: 'UploadToFtp'
      }
    }
    common02: {
      name: 'func-appint-qpa-we-common02'
      resourceGroupName: 'rg-appint-qpa-we-common'
      functions: {
        downloadFromFtp: 'DownloadFromFtp'
        deleteFromFtp: 'DeleteFromFtp'
        uploadToFtp: 'UploadToFtp'
      }
    }
    common03: {
      name: 'func-appint-qpa-we-common03'
      resourceGroupName: 'rg-appint-qpa-we-common'
      functions: {
        xmlTransformer: 'XmlTransformer'
        xmlValueMapper: 'XmlValueMapper'
      }
    }
    powersteering: {
      name: 'func-appint-qpa-we-powersteering01'
      resourceGroupName: 'rg-appint-qpa-we-powersteering'
      functions: {
        actualToIntermediate: 'ActualToIntermediate'
        commitToIntermediate: 'CommitToIntermediate'
        generateSapOrderXml: 'GenerateSapOrderXml'
        metricDetails: 'MetricDetails'
        metricTransformation: 'MetricTransformation'
        portfolio: 'Portfolio'
        project: 'Project'
        projectMetrics: 'ProjectMetrics'
        transformToOrderData: 'TransformToOrderData'
        updateMetricDetails: 'UpdateMetricDetails'
        updateMetricsData: 'UpdateMetricsData'
        updateProjectMetrics: 'UpdateProjectMetrics'
      }
    }
    tools: {
      name: 'func-appint-qpa-we-tools'
      resourceGroupName: 'rg-app-integration-qpa-functions'
      functions: {
        aesDecrypt: 'AESDecrypt'
        aesEncrypt: 'AESEncrypt'
        createMD5: 'CreateMD5'
        ediValueChanger: 'EdifactValueChanger'
        edifactValueChanger: 'EdifactValueChanger'
        encodingConverter: 'EncodingConverter'
        excelConverter: 'ExcelConverter'
        xPathValueChanger: 'XPathValueChanger'
      }
    }
  }
  prd: {
    archiving: {
      name: 'func-app-integration-prd-archiving06'
      resourceGroupName: 'rg-app-integration-prd-functions'
      functions: {
        archiveOrchestrator: 'ArchiveOrchestrator_ServiceBusTrigger'
        functionArchiveOrchestrator: 'FunctionArchiveOrchestrator'
        functionGetCosmosDBLogicAppConfiguration: 'FunctionGetCosmosDBLogicAppConfiguration'
        functionGetLogicAppActionContent: 'FunctionGetLogicAppActionContent'
        functionGetLogicAppRunDetails: 'FunctionGetLogicAppRunDetails'
        functionSharePointUploadActionContent: 'FunctionSharePointUploadActionContent'
      }
    }
    consumption05: {
      name: 'func-app-integration-prd-consumption05'
      resourceGroupName: 'rg-app-integration-prd-functions'
      functions: {
        fixContentType: 'FixContentType'
        batchMergeXML: 'BatchMergeXML'
        generateCosmosAuthorization: 'GenerateCosmosAuthorization'
        getSHA256Hash: 'GetSHA256Hash'
        map: 'Map'
        readAndProcessEmails: 'ReadAndProcessEmailsFunction'
        sendEmail: 'SendEMail'
        unzipper: 'UnzipperFunction'
        verifySmimeRaw: 'VerifySmimeRaw'
        zipper: 'ZipperFunction'
        zipperMultipleFiles: 'ZipperFunctionMultipleFiles'
      }
    }
    common01: {
      name: 'func-appint-prd-ne-common01'
      resourceGroupName: 'rg-appint-prd-ne-common'
      functions: {
        executeSql: 'ExecuteSql'
        executeSqlAsync: 'ExecuteSqlAsyncFunction'
        executeSqlXml: 'ExecuteSqlXml'
        executeSqlXmlWebhook: 'ExecuteSqlXmlWebhook'
        executeSqlWebhook: 'ExecuteSqlWebhook'
        downloadFromFtp: 'DownloadFromFtp'
        deleteFromFtp: 'DeleteFromFtp'
        listFromFtp: 'ListFromFtp'
        mxWeighBridgeRead: 'MXWeighBridgeRead'
        parseDc40: 'ParseDC40'
        uploadToFtp: 'UploadToFtp'
      }
    }
    common02: {
      name: 'func-appint-prd-ne-common02'
      resourceGroupName: 'rg-appint-prd-ne-common'
      functions: {
        downloadFromFtp: 'DownloadFromFtp'
        deleteFromFtp: 'DeleteFromFtp'
        uploadToFtp: 'UploadToFtp'
      }
    }
    common03: {
      name: 'func-appint-prd-ne-common03'
      resourceGroupName: 'rg-appint-prd-ne-common'
      functions: {
        xmlTransformer: 'XmlTransformer'
        xmlValueMapper: 'XmlValueMapper'
      }
    }
    powersteering: {
      name: 'func-appint-prd-ne-powersteering01'
      resourceGroupName: 'rg-appint-prd-ne-powersteering'
      functions: {
        actualToIntermediate: 'ActualToIntermediate'
        commitToIntermediate: 'CommitToIntermediate'
        generateSapOrderXml: 'GenerateSapOrderXml'
        metricDetails: 'MetricDetails'
        metricTransformation: 'MetricTransformation'
        portfolio: 'Portfolio'
        project: 'Project'
        projectMetrics: 'ProjectMetrics'
        transformToOrderData: 'TransformToOrderData'
        updateMetricDetails: 'UpdateMetricDetails'
        updateMetricsData: 'UpdateMetricsData'
        updateProjectMetrics: 'UpdateProjectMetrics'
      }
    }
    tools: {
      name: 'func-appint-prd-ne-tools'
      resourceGroupName: 'rg-app-integration-prd-functions'
      functions: {
        aesDecrypt: 'AESDecrypt'
        aesEncrypt: 'AESEncrypt'
        createMD5: 'CreateMD5'
        ediValueChanger: 'EdifactValueChanger'
        edifactValueChanger: 'EdifactValueChanger'
        encodingConverter: 'EncodingConverter'
        excelConverter: 'ExcelConverter'
        xPathValueChanger: 'XPathValueChanger'
      }
    }
  }
}

@description('Function Apps for the selected environment')
output functionApps FunctionApps = functionAppsCatalog[lowerEnv]
