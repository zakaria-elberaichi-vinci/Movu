param(
    [Parameter(Mandatory = $true)]
    [string]$CosmosDbDatabaseName,

    [Parameter(Mandatory = $true)]
    [string]$CosmosDbServerName,

    [Parameter(Mandatory = $true)]
    [string]$CosmosDbPrimaryKeySecretName,

    [Parameter(Mandatory = $true)]
    [string]$KeyVaultName,

    [Parameter(Mandatory = $true)]
    [string]$DocumentsRootPath,

    [Parameter(Mandatory = $true)]
    [string[]]$TopicsToDeploy,

    [Parameter(Mandatory = $true)]
    [string]$ContainerName,

    [Parameter(Mandatory = $true)]
    [string]$PartitionKeyPropertyName
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-SecretValue {
    param(
        [Parameter(Mandatory = $true)]
        [string]$VaultName,

        [Parameter(Mandatory = $true)]
        [string]$SecretName
    )

    $secret = Get-AzKeyVaultSecret -VaultName $VaultName -Name $SecretName
    if ($secret.PSObject.Properties.Name -contains 'SecretValueText' -and $secret.SecretValueText) {
        return $secret.SecretValueText
    }

    return [Runtime.InteropServices.Marshal]::PtrToStringAuto(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret.SecretValue)
    )
}

function New-CosmosAuthToken {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Verb,

        [Parameter(Mandatory = $true)]
        [string]$ResourceType,

        [Parameter(Mandatory = $true)]
        [string]$ResourceLink,

        [Parameter(Mandatory = $true)]
        [string]$Date,

        [Parameter(Mandatory = $true)]
        [string]$AccountKey
    )

    $payload = "{0}`n{1}`n{2}`n{3}`n`n" -f $Verb.ToLower(), $ResourceType.ToLower(), $ResourceLink, $Date.ToLower()
    $hmacsha256 = [System.Security.Cryptography.HMACSHA256]::new()
    $hmacsha256.Key = [Convert]::FromBase64String($AccountKey)
    $hashBytes = $hmacsha256.ComputeHash([Text.Encoding]::UTF8.GetBytes($payload))
    $signature = [Convert]::ToBase64String($hashBytes)

    return [System.Net.WebUtility]::UrlEncode("type=master&ver=1.0&sig=$signature")
}

$resolvedDocumentsRootPath = (Resolve-Path -Path $DocumentsRootPath).Path
$topicCandidates = @(
    Get-ChildItem -Path $resolvedDocumentsRootPath -Directory |
        Where-Object {
            Test-Path -Path (Join-Path -Path $_.FullName -ChildPath $ContainerName)
        } |
        Sort-Object Name
)

$topicPathByName = @{}
foreach ($candidate in $topicCandidates) {
    $topicPathByName[$candidate.Name] = $candidate.FullName
}

$availableTopics = @($topicPathByName.Keys | Sort-Object)
$selectedTopics = @(
    $TopicsToDeploy |
        ForEach-Object { $_ -split ',' } |
        ForEach-Object { $_.Trim() } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
        Sort-Object -Unique
)

if ($availableTopics.Count -eq 0) {
    throw "No topic folders were found in '$resolvedDocumentsRootPath'. Expected '<documentsRoot>/<topic>/$ContainerName'."
}

if ($selectedTopics.Count -eq 0) {
    throw "No topics were selected for deployment."
}

foreach ($topic in $selectedTopics) {
    if ($availableTopics -notcontains $topic) {
        throw "Selected topic '$topic' was not found under '$resolvedDocumentsRootPath'."
    }
}

Import-Module Az.KeyVault

$cosmosAccountKey = Get-SecretValue -VaultName $KeyVaultName -SecretName $CosmosDbPrimaryKeySecretName
$cosmosUri = "https://${CosmosDbServerName}.documents.azure.com:443/dbs/$CosmosDbDatabaseName/colls/$ContainerName/docs"
$resourceLink = "dbs/$CosmosDbDatabaseName/colls/$ContainerName"
$resourceType = 'docs'
$verb = 'POST'
$uploadedCount = 0

Write-Host "Uploading documents to container '$ContainerName' for topics: $($selectedTopics -join ', ')"

foreach ($topic in $selectedTopics) {
    $topicFolderPath = $topicPathByName[$topic]
    $containerFolderPath = Join-Path -Path $topicFolderPath -ChildPath $ContainerName
    if (-not (Test-Path -Path $containerFolderPath)) {
        throw "Container folder '$containerFolderPath' was not found for topic '$topic'."
    }

    $jsonFiles = @(Get-ChildItem -Path $containerFolderPath -Filter *.json -File | Sort-Object Name)
    if ($jsonFiles.Count -eq 0) {
        throw "No JSON files were found in '$containerFolderPath'."
    }

    foreach ($jsonFile in $jsonFiles) {
        Write-Host "Processing '$($jsonFile.FullName)'"
        $jsonContent = Get-Content -Path $jsonFile.FullName -Raw | ConvertFrom-Json

        if ($jsonContent -isnot [System.Collections.IEnumerable] -or $jsonContent -is [string]) {
            throw "JSON file '$($jsonFile.FullName)' must contain an array of documents."
        }

        foreach ($jsonObject in @($jsonContent)) {
            if (-not $jsonObject.id) {
                throw "Document in '$($jsonFile.FullName)' is missing required property 'id'."
            }

            $partitionValue = $jsonObject.$PartitionKeyPropertyName
            if ([string]::IsNullOrWhiteSpace([string]$partitionValue)) {
                throw "Document '$($jsonObject.id)' in '$($jsonFile.FullName)' is missing partition key property '$PartitionKeyPropertyName'."
            }

            $date = (Get-Date).ToUniversalTime().ToString('r')
            $authToken = New-CosmosAuthToken `
                -Verb $verb `
                -ResourceType $resourceType `
                -ResourceLink $resourceLink `
                -Date $date `
                -AccountKey $cosmosAccountKey

            $documentBody = $jsonObject | ConvertTo-Json -Depth 20 -Compress

            Invoke-RestMethod -Uri $cosmosUri -Method $verb -Headers @{
                'x-ms-documentdb-is-upsert'    = 'true'
                'x-ms-date'                    = $date
                'x-ms-version'                 = '2018-12-31'
                'Authorization'                = $authToken
                'x-ms-documentdb-partitionkey' = "[`"$partitionValue`"]"
            } -Body $documentBody -ContentType 'application/json' | Out-Null

            $uploadedCount++
            Write-Host "Upserted document '$($jsonObject.id)' into '$ContainerName' with topic '$topic'."
        }
    }
}

Write-Host "Completed upload to '$ContainerName'. Total upserted documents: $uploadedCount"
