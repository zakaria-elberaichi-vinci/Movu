param (
    [string]$jsonFilePath,
    [string]$appConfigEndpoint
)

# Ensure Az.AppConfiguration module is installed (uncomment if needed)
# Install-Module -Name Az.AppConfiguration -Force -AllowClobber

# Read JSON file
if (!(Test-Path $jsonFilePath)) {
    Write-Error "File not found: $jsonFilePath"
    exit 1
}

$jsonContent = Get-Content -Raw -Path $jsonFilePath | ConvertFrom-Json


$featureFlags = $jsonContent.featureFlags

if (!$appConfigEndpoint -or !$featureFlags) {
    Write-Error "Invalid JSON format. Make sure to include appConfigurationName and featureFlags."
    exit 1
}

Write-Output "App Configuration: $appConfigurationName"
Write-Output "Feature Flags to Check/Create: $($featureFlags -join ', ')"

foreach ($featureFlagName in $featureFlags) {
    Write-Output "Checking feature flag: $featureFlagName"

    # Check if the feature flag exists
    $existingFlag = Get-AzAppConfigurationKeyValue -Endpoint $appConfigEndpoint -Key ".appconfig.featureflag/$featureFlagName" -ErrorAction SilentlyContinue

    if (-not $existingFlag) {
        Write-Output "Feature flag '$featureFlagName' does not exist. Creating it..."
        
        $featureFlagValue = @{
            id         = $featureFlagName
            enabled    = $false
            conditions = @{
                client_filters = @()
            }
        }

        # Convert the feature flag value to JSON
        $featureFlagJson = $featureFlagValue | ConvertTo-Json -Depth 10

        # Create the feature flag
        Set-AzAppConfigurationKeyValue `
            -Endpoint $appConfigEndpoint `
            -Key ".appconfig.featureflag/$featureFlagName" `
            -Value $featureFlagJson `
            -ContentType "application/vnd.microsoft.appconfig.ff+json;charset=utf-8"

        Write-Output "Feature flag '$featureFlagName' created."
    }
    else {
        Write-Output "Feature flag '$featureFlagName' already exists. No changes made."
    }
}

Write-Output "Feature flag creation process completed."