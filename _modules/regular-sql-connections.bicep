// parameters
param LaDefinition object
param location string = resourceGroup().location

// --- [ Variables ] ---
var logicAppName = LaDefinition.information.logicAppName
var sqlConnectionName = '${logicAppName}-con-sql'
resource con_sql 'Microsoft.Web/connections@2016-06-01' = {
  name: sqlConnectionName
  location: location
  properties: {
    displayName: sqlConnectionName
    customParameterValues: {}
    api: {
      id: subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'sql')
    }
    parameterValueSet: {
      name: 'oauthMI'
      values: {}
    }
  }
}

output Information object = {
  SQLConnectionName: con_sql.name
}
