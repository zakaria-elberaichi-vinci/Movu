param(
    [parameter(Mandatory = $true)][string] $workingDirectory,
    [Parameter(Mandatory = $true)][string[]] $customersToDeploy,
    [Parameter(Mandatory = $true)][string] $IntegrationAccountName,
    [Parameter(Mandatory = $true)][string] $InfraResourceGroupName,
    [Parameter(Mandatory = $true)][string] $InfraResourceGroupLocation
)

# Initialize an empty array to store customer folder paths
$customerFolders = @()

# Import-Module Az.LogicApp -Force -ErrorAction SilentlyContinue

try {
    Write-Host "$InfraResourceGroupName"
    Write-Host "$IntegrationAccountName"
    Write-Host "$InfraResourceGroupLocation"
    # Loop through each customer in the $customersToDeploy array
    foreach ($customer in $customersToDeploy) {
        # Define the folder path for the current customer
        $customerFolders += Join-Path -Path $workingDirectory -ChildPath $customer
    }
    
    # Iterate through each customer folder for schemas
    foreach ($customerFolder in $customerFolders) {
        Write-Host "Current Customer Folder: $customerFolder"

        # Define the path to the schemas files
        $customerSchemasFolder = Join-Path -Path $customerFolder -ChildPath "schemas"
        Write-Host $customerSchemasFolder

        $schemas = @(Get-ChildItem $customerSchemasFolder -Filter *.xsd)
        Write-Host "Found $(@($schemas).Count) schemas in $customerSchemasFolder"

        foreach ($schema in $schemas) {
            $schemaFilePath = $schema.FullName
            $schemaName = $schema.BaseName
            $schemaContents = [IO.File]::ReadAllText($schemaFilePath)

            $PropertiesObject = @{
                schemaType   = "Xml"
                content      = "$schemaContents"
                contentType  = "application/xml"
            }

            Write-Host "Checking schema $schemaName in IntegrationAccount $IntegrationAccountName in ResourceGroup $InfraResourceGroupName"
            $schema = Get-AzIntegrationAccountSchema -name $IntegrationAccountName -resourcegroupname $InfraResourceGroupName -SchemaName $schemaName -ErrorAction SilentlyContinue

            if ($schema) {
                # Update the schema
                Write-Host "Updating schema $schemaName in IntegrationAccount $IntegrationAccountName in ResourceGroup $InfraResourceGroupName"
                Set-AzResource -PropertyObject $PropertiesObject -ResourceGroupName $InfraResourceGroupName -ResourceType Microsoft.Logic/integrationAccounts/schemas -ResourceName "$IntegrationAccountName/$schemaName" -ApiVersion 2016-06-01 -Force
            }
            else {
                # Create the schema
                Write-Host "Creating schema $schemaName in IntegrationAccount $IntegrationAccountName in ResourceGroup $InfraResourceGroupName"
                New-AzResource -Location $InfraResourceGroupLocation -PropertyObject $PropertiesObject -ResourceGroupName $InfraResourceGroupName -ResourceType Microsoft.Logic/integrationAccounts/schemas -ResourceName "$IntegrationAccountName/$schemaName" -ApiVersion 2016-06-01 -Force
            }
        }
    }
}
catch {
    Write-Host "Exception occurred while executing the script: $_"
    throw $_
}
