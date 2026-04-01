targetScope = 'resourceGroup'

param apimServiceName string
param apiName string = 'movu-inbound'
param apiDisplayName string = 'Movu-Inbound'
param apiPath string = 'movu-inbound'
param orchestratorLogicAppName string
param orchestratorLogicAppResourceGroupName string
param orchestratorWorkflowName string = 'orchestrator-http'
param orchestratorTriggerName string = 'manual'
param openApiSpec string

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
var webhookPolicyXml = replace(
  replace(
    replace(
      replace(
        replace(
          replace(
            replace(
              loadTextContent('./configs/policies/Webhook.xml'),
              '__WEBHOOK_BODY_TRANSFORM__',
              loadTextContent('./configs/policy-snippets/Webhook.BodyTransform.xml')
            ),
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
)

module api './modules/api.bicep' = {
  name: '${apiName}-api'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    apiDisplayName: apiDisplayName
    apiPath: apiPath
    openApiSpec: openApiSpec
  }
}

module opGetOrderById './modules/operations/Generic.bicep' = {
  name: '${apiName}-opGetOrderById'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'GetOrderById'
    displayName: 'Get Order By Id'
    method: 'GET'
    urlTemplate: '/api/v3/orders/{id}'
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
  name: '${apiName}-opWebhook'
  params: {
    apimServiceName: apimServiceName
    apiName: apiName
    operationName: 'Webhook'
    displayName: 'Webhook'
    method: 'POST'
    urlTemplate: '/Webhook'
    policyXml: webhookPolicyXml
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
