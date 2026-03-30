targetScope = 'resourceGroup'

param apimServiceName string
param customerName string = 'customer'
param customerDisplayName string = 'Customer'
param messageDomain string = ''
param messageAction string = 'inbound'
param messageService string = 'wmtord'
param messageVersion string = '1'
param apiName string = ''
param apiDisplayName string = ''
param apiPath string = ''
param backendName string = ''
param backendUrl string = 'http://172.28.2.22:5000'
param orchestratorLogicAppName string
param orchestratorLogicAppResourceGroupName string
param orchestratorWorkflowName string = 'orchestrator-http'
param orchestratorTriggerName string = 'manual'
param openApiSpec string = ''

var resolvedApiName = empty(apiName) ? '${customerName}-inbound' : apiName
var resolvedApiDisplayName = empty(apiDisplayName) ? '${customerDisplayName}-Inbound' : apiDisplayName
var resolvedApiPath = empty(apiPath) ? '${customerName}-inbound' : apiPath
var resolvedBackendName = empty(backendName) ? '${resolvedApiName}-backend' : backendName
var resolvedMessageDomain = empty(messageDomain) ? customerName : messageDomain
var resolvedOpenApiSpec = empty(openApiSpec)
  ? replace(
      replace(
        loadTextContent('./configs/_openapi.json'),
        '__CUSTOMER_DISPLAY_NAME__',
        customerDisplayName
      ),
      '__CUSTOMER_NAME__',
      customerName
    )
  : openApiSpec

var webhookCallbackUrl = listCallbackUrl(
  resourceId(
    orchestratorLogicAppResourceGroupName,
    'Microsoft.Web/sites/hostruntime/webhooks/api/workflows/triggers',
    orchestratorLogicAppName,
    'runtime',
    'workflow',
    'management',
    orchestratorWorkflowName,
    orchestratorTriggerName
  ),
  '2023-01-01'
).value
var parsedWebhookCallbackUrl = parseUri(webhookCallbackUrl)
var webhookCallbackBaseUrl = '${parsedWebhookCallbackUrl.scheme}://${parsedWebhookCallbackUrl.host}${parsedWebhookCallbackUrl.port == null ? '' : ':${parsedWebhookCallbackUrl.port}'}'
var webhookCallbackPath = parsedWebhookCallbackUrl.path
var webhookCallbackQuery = skip(parsedWebhookCallbackUrl.query, 1)
var webhookCallbackApiVersion = uriComponentToString(split(split(webhookCallbackQuery, 'api-version=')[1], '&')[0])
var webhookCallbackSp = uriComponentToString(split(split(webhookCallbackQuery, 'sp=')[1], '&')[0])
var webhookCallbackSv = uriComponentToString(split(split(webhookCallbackQuery, 'sv=')[1], '&')[0])
var webhookCallbackSig = uriComponentToString(split(split(webhookCallbackQuery, 'sig=')[1], '&')[0])

module backends './modules/backends.bicep' = {
  name: '${resolvedApiName}-backends'
  params: {
    apimServiceName: apimServiceName
    backendName: resolvedBackendName
    backendUrl: backendUrl
  }
}

module api './modules/api.bicep' = {
  name: '${resolvedApiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
    apiDisplayName: resolvedApiDisplayName
    apiPath: resolvedApiPath
    openApiSpec: resolvedOpenApiSpec
    defaultPolicyXml: loadTextContent('./configs/policies/default.xml')
  }
  dependsOn: [
    backends
  ]
}

module opGetOrderById './modules/operations/Generic.bicep' = {
  name: '${resolvedApiName}-opGetOrderById'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
    operationName: 'GetOrderById'
    displayName: 'Get Order By Id'
    method: 'GET'
    urlTemplate: '/api/v3/orders/{id}'
    policyXml: loadTextContent('./configs/policies/GetOrder.xml')
    templateParameters: [
      {
        name: 'id'
        required: true
        type: 'string'
      }
    ]
    responses: [
      {
        statusCode: 200
        description: 'OK'
      }
      {
        statusCode: 400
        description: 'Bad Request'
      }
      {
        statusCode: 404
        description: 'Not Found'
      }
    ]
  }
  dependsOn: [api]
}

module opWebhook './modules/operations/Generic.bicep' = {
  name: '${resolvedApiName}-opWebhook'
  params: {
    apimServiceName: apimServiceName
    apiName: resolvedApiName
    operationName: 'Webhook'
    displayName: 'Webhook'
    method: 'POST'
    urlTemplate: '/Webhook'
    policyXml: replace(
      replace(
        replace(
          replace(
            replace(
              replace(
                replace(
                  replace(
                    replace(
                      replace(
                        loadTextContent('./configs/policies/Webhook.xml'),
                        '__WEBHOOK_CALLBACK_BASE_URL__',
                        webhookCallbackBaseUrl
                      ),
                      '__WEBHOOK_CALLBACK_PATH__',
                      webhookCallbackPath
                    ),
                    '__WEBHOOK_CALLBACK_API_VERSION__',
                    webhookCallbackApiVersion
                  ),
                  '__WEBHOOK_CALLBACK_SP__',
                  webhookCallbackSp
                ),
                '__WEBHOOK_CALLBACK_SV__',
                webhookCallbackSv
              ),
              '__WEBHOOK_CALLBACK_SIG__',
              webhookCallbackSig
            ),
            '__MESSAGE_DOMAIN__',
            resolvedMessageDomain
          ),
          '__MESSAGE_ACTION__',
          messageAction
        ),
        '__MESSAGE_SERVICE__',
        messageService
      ),
      '__MESSAGE_VERSION__',
      messageVersion
    )
    templateParameters: []
    responses: [
      {
        statusCode: 202
        description: 'Accepted'
      }
    ]
  }
  dependsOn: [api]
}