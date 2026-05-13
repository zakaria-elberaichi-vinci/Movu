param(
    [Parameter(Mandatory = $true, HelpMessage = "The path to the folder containing JSON files to upload to Cosmos DB")]
    [string]$JsonEnvFolderPath,

    [Parameter(Mandatory = $true, HelpMessage = "The name of the Cosmos DB database")]
    [string]$CosmosDbDatabaseName,

    [Parameter(Mandatory = $true, HelpMessage = "The name of the Cosmos DB server")]
    [string]$CosmosDbServerName,
    
    [Parameter(Mandatory = $true, HelpMessage = "The name of the secret in Azure Key Vault that stores the Cosmos DB primary key")]
    [string]$CosmosDbPrimaryKeySecretName,
    
    [Parameter(Mandatory = $true, HelpMessage = "The Environment of the deploy")]
    [string]$Environment,
    
    [Parameter(Mandatory = $true, HelpMessage = "The Name of the Infra Keyvault")]
    [string]$KeyVaultName
)

# Force terminating errors
$ErrorActionPreference = "Stop"

# Grouped output for parameters
Write-Host "##[group]Starting Script with Parameters"
Write-Host "JsonEnvFolderPath: $JsonEnvFolderPath"
Write-Host "CosmosDbDatabaseName: $CosmosDbDatabaseName"
Write-Host "CosmosDbServerName: $CosmosDbServerName"
Write-Host "CosmosDbPrimaryKeySecretName: $CosmosDbPrimaryKeySecretName"
Write-Host "Environment: $Environment"
Write-Host "KeyVaultName: $KeyVaultName"
Write-Host "##[endgroup]"

# Import required modules
Import-Module Az.CosmosDB
# Uncomment the following if needed:
# Import-Module Az.KeyVault

# Retrieve the Cosmos DB primary key from Azure Key Vault
try {
    $cosmosKeySecret = Get-AzKeyVaultSecret -VaultName $KeyVaultName -Name $CosmosDbPrimaryKeySecretName
    Write-Host "Successfully retrieved the secret '$CosmosDbPrimaryKeySecretName' from Key Vault '$KeyVaultName'."
}
catch {
    Write-Host "Failed to retrieve secret '$CosmosDbPrimaryKeySecretName' from Key Vault '$KeyVaultName'. Error details: $_"
    Write-Host "##vso[task.logissue type=error]Failed to retrieve secret from Key Vault."
    exit 1
}

if (-not $cosmosKeySecret) {
    Write-Host "Secret '$CosmosDbPrimaryKeySecretName' not retrieved from Key Vault '$KeyVaultName'."
    exit 1
}

#Retrieve the secret as plain text
if ($cosmosKeySecret.SecretValueText) {
    $cosmosAccountKey = $cosmosKeySecret.SecretValueText
}
else {
    $cosmosAccountKey = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($cosmosKeySecret.SecretValue)
    )
}



Write-Host "Cosmos Account Key Type: $($cosmosAccountKey.GetType().Name)"
Write-Host "Cosmos Account Key Length: $($cosmosAccountKey.Length)"
Write-Host "Cosmos Account Key Value: $($cosmosAccountKey)"

# Set up Cosmos DB details using the key from Key Vault
$cosmosDetails = @{
    "DBName"         = $CosmosDbDatabaseName
    "Key"            = "TWBUSBO1fSyFZu7yAisJuZwmkeivw3026q37po9Lyg6S8PGmSq5e2QZeDyBtMsG9iyZFblpD8SDIACDbvYvpGg==" #$cosmosAccountKey
    "LoggingRootUrl" = "https://${CosmosDbServerName}.documents.azure.com:443"
}
Write-Host "Cosmos Details: " $($cosmosDetails | ConvertTo-Json -Depth 5)

$cosmosContainerName = "fileshares"
Write-Host "Cosmos Container Name: $cosmosContainerName"

# Define the partition key property (must match your Cosmos DB container configuration)
$defaultPartitionKeyProperty = "filePickerType"
Write-Host "Default Partition key property: $defaultPartitionKeyProperty"

# Validate the folder exists
if (-not (Test-Path $JsonEnvFolderPath)) {
    Write-Host "Folder not found: $JsonEnvFolderPath"
    Write-Host "##vso[task.logissue type=error]Folder not found."
    exit 1
}

# Get all JSON files in the folder
$JsonFiles = Get-ChildItem -Path $JsonEnvFolderPath -Filter *.json
if ($JsonFiles.Count -eq 0) {
    Write-Host "No JSON files found in folder: $JsonEnvFolderPath"
    exit 1
}

# List found files in a grouped output
Write-Host "##[group]Found JSON Files"
foreach ($jsonFile in $JsonFiles) {
    Write-Host "$($jsonFile.FullName)"
}
Write-Host "##[endgroup]"

# Loop over each JSON file found in the folder
foreach ($jsonFile in $JsonFiles) {
    Write-Host "##[group]Processing File: $($jsonFile.FullName)"
    
    # Read and convert the JSON file to an object
    try {
        $jsonContent = Get-Content -Path $jsonFile.FullName -Raw | ConvertFrom-Json
        Write-Host "Successfully parsed JSON file: $($jsonFile.Name)"
    }
    catch {
        Write-Host "Failed to parse JSON file $($jsonFile.FullName). Error details: $_"
        Write-Host "##vso[task.logissue type=error]Failed to parse JSON file: $($jsonFile.FullName)"
        Write-Host "##[endgroup]"
        continue
    }
    
    # Ensure the JSON content is an array
    if (-not ($jsonContent -is [System.Collections.IEnumerable])) {
        Write-Host "The JSON file $($jsonFile.Name) does not contain an array of objects."
        Write-Host "##[endgroup]"
        continue
    }
    
    # Loop over each JSON object in the array
    foreach ($jsonObject in $jsonContent) {
        Write-Host "##[group]Processing Document: $($jsonObject.id)"
        
        # Convert the individual object back to a JSON string
        $jsonString = $jsonObject | ConvertTo-Json -Depth 10
        Write-Host "JSON to upsert:" 
        Write-Host $jsonString

        # Extract the partition key value from the current JSON object
        $partitionValue = $jsonObject.$defaultPartitionKeyProperty
        if (-not $partitionValue) {
            Write-Host "Partition key property '$defaultPartitionKeyProperty' not found in document."
            Write-Host "##vso[task.logissue type=warning]Missing partition key in document: $($jsonObject.id)"
            Write-Host "##[endgroup]"
            continue
        }
        Write-Host "Partition key value: $partitionValue"

        # Prepare details for Cosmos DB upsert
        $date = (Get-Date).ToUniversalTime().ToString('r')
        $verb = 'POST'
        $resourceType = 'docs'
        $resourceLink = "dbs/$CosmosDbDatabaseName/colls/$cosmosContainerName"
        $cosmosUri = "$($cosmosDetails["LoggingRootUrl"])/dbs/$CosmosDbDatabaseName/colls/$cosmosContainerName/docs"

        Write-Host "Date: $date"
        Write-Host "HTTP Verb: $verb"
        Write-Host "Resource Type: $resourceType"
        Write-Host "Resource Link: $resourceLink"
        Write-Host "Cosmos URI: $cosmosUri"
        $cosmosAccountKey = "TWBUSBO1fSyFZu7yAisJuZwmkeivw3026q37po9Lyg6S8PGmSq5e2QZeDyBtMsG9iyZFblpD8SDIACDbvYvpGg=="
        # Construct the authorization token for Cosmos DB
        try {
            $hmacsha256 = New-Object System.Security.Cryptography.HMACSHA256
            $hmacsha256.Key = [Convert]::FromBase64String($cosmosAccountKey)
            $payload = "$($verb.ToLower())`n$($resourceType.ToLower())`n$($resourceLink)`n$($date.ToLower())`n`n"
            Write-Host "Payload for token generation:" 
            Write-Host $payload
            $hashBytes = $hmacsha256.ComputeHash([Text.Encoding]::UTF8.GetBytes($payload))
            $signature = [Convert]::ToBase64String($hashBytes)
            $token = [System.Web.HttpUtility]::UrlEncode("type=master&ver=1.0&sig=$signature")
            Write-Host "Authorization Token (encoded): $token"
        }
        catch {
            Write-Host "Failed to construct Cosmos DB token. Error details: $_"
            Write-Host "##vso[task.logissue type=error]Token generation failed for document: $($jsonObject.id)"
            Write-Host "##[endgroup]"
            continue
        }

        # Upsert the document into Cosmos DB
        try {
            $response = Invoke-RestMethod -Uri $cosmosUri -Method $verb -Headers @{
                'x-ms-documentdb-is-upsert'    = 'true'
                'x-ms-date'                    = $date
                'x-ms-version'                 = '2018-12-31'
                'Authorization'                = $token
                'x-ms-documentdb-partitionkey' = "[`"$partitionValue`"]"
            } -Body $jsonString -ContentType 'application/json'

            if ($response) {
                Write-Host "Successfully upserted document: $($jsonObject.id)"
            }
        }
        catch {
            Write-Host "Failed upserting document: $($jsonObject.id). Error details: $_"
            Write-Host "##vso[task.logissue type=error]Failed upsert for document: $($jsonObject.id)"
            Write-Host "##[endgroup]"
            continue
        }
        
        Write-Host "##[endgroup]"  # End document group
    }
    
    Write-Host "##[endgroup]"  # End file group
}
