targetScope = 'resourceGroup'

param apimServiceName string
param apiName string = 'movu-inbound'
param apiDisplayName string = 'Movu-Inbound'
param apiPath string = 'movu-inbound'
param receiverLogicAppName string
param receiverLogicAppResourceGroupName string
param receiverTriggerName string = 'ReceivePartnerWebhook'
param openApiSpec string

resource receiverTrigger 'Microsoft.Logic/workflows/triggers@2019-05-01' existing = {
  name: '${receiverLogicAppName}/${receiverTriggerName}'
  scope: resourceGroup(receiverLogicAppResourceGroupName)
}

var webhookCallbackUrl = listCallbackUrl(receiverTrigger.id, '2019-05-01').value
var parsedWebhookCallbackUrl = parseUri(webhookCallbackUrl)
var webhookCallbackBaseUrl = '${parsedWebhookCallbackUrl.scheme}://${parsedWebhookCallbackUrl.host}${parsedWebhookCallbackUrl.port == null ? '' : ':${parsedWebhookCallbackUrl.port}'}'
var webhookCallbackPath = parsedWebhookCallbackUrl.path
var webhookCallbackQuery = skip(parsedWebhookCallbackUrl.query, 1)
var webhookCallbackApiVersion = uriComponentToString(split(split(webhookCallbackQuery, 'api-version=')[1], '&')[0])
var webhookCallbackSp = uriComponentToString(split(split(webhookCallbackQuery, 'sp=')[1], '&')[0])
var webhookCallbackSv = uriComponentToString(split(split(webhookCallbackQuery, 'sv=')[1], '&')[0])
var webhookCallbackSig = uriComponentToString(split(split(webhookCallbackQuery, 'sig=')[1], '&')[0])
var webhookBodyTransform = loadTextContent('./configs/policy-snippets/Webhook.BodyTransform.xml')
var webhookPolicyXml = format(
  '<policies>\n    <inbound>\n        <base />\n        <set-backend-service base-url="{0}" />\n        <set-method>POST</set-method>\n        <rewrite-uri template="{1}" copy-unmatched-params="false" />\n        <set-query-parameter name="api-version" exists-action="override">\n            <value>{2}</value>\n        </set-query-parameter>\n        <set-query-parameter name="sp" exists-action="override">\n            <value>{3}</value>\n        </set-query-parameter>\n        <set-query-parameter name="sv" exists-action="override">\n            <value>{4}</value>\n        </set-query-parameter>\n        <set-query-parameter name="sig" exists-action="override">\n            <value>{5}</value>\n        </set-query-parameter>\n        <set-header name="Content-Type" exists-action="override">\n            <value>application/json</value>\n        </set-header>\n        <set-body>{6}</set-body>\n    </inbound>\n    <backend>\n        <base />\n    </backend>\n    <outbound>\n        <base />\n    </outbound>\n    <on-error>\n        <base />\n    </on-error>\n</policies>',
  webhookCallbackBaseUrl,
  webhookCallbackPath,
  webhookCallbackApiVersion,
  webhookCallbackSp,
  webhookCallbackSv,
  webhookCallbackSig,
  webhookBodyTransform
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
