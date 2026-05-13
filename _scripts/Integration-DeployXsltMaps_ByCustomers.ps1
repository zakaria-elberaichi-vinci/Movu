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
    # Loop through each customer in the $customersToDeploy array
    foreach ($customer in $customersToDeploy) {
        # Define the folder path for the current customer
        $customerFolders += Join-Path -Path $workingDirectory -ChildPath $customer
    }
    
    # Iterate through each customer folder
    foreach ($customerFolder in $customerFolders) {
        Write-Host "Current Customer Folder: $customerFolder"

        # Define the path to the maps files
        $customerMapsFolder = Join-Path -Path $customerFolder -ChildPath "maps"
        Write-Host $customerMapsFolder

        $maps = @(Get-ChildItem $customerMapsFolder -Filter *.xsl*)
        Write-Host "Found $(@($maps).Count) maps in $customerMapsFolder"

        foreach ($map in $maps) {
            $mapFilePath = $map.FullName
            $mapName = $map.BaseName
            $mapContents = [IO.File]::ReadAllText($mapFilePath)

            $PropertiesObject = @{
                mapType     = "Xslt"
                content     = "$mapContents"
                contentType = "application/xml"
            }

            Write-Host "Checking map $mapName in IntegrationAccount $IntegrationAccountName in ResourceGroup $InfraResourceGroupName"
            $map = Get-AzIntegrationAccountMap -name $IntegrationAccountName -resourcegroupname $InfraResourceGroupName -MapName $mapName -ErrorAction SilentlyContinue

            if ($map) {
                # Update the map
                Write-Host "Updating map $mapName in IntegrationAccount $IntegrationAccountName in ResourceGroup $InfraResourceGroupName"
                Set-AzResource -PropertyObject $PropertiesObject -ResourceGroupName $InfraResourceGroupName -ResourceType Microsoft.Logic/integrationAccounts/maps -ResourceName "$IntegrationAccountName/$mapName" -ApiVersion 2016-06-01 -Force
            }
            else {
                # Create the map
                Write-Host "Creating map $mapName in IntegrationAccount $IntegrationAccountName in ResourceGroup $InfraResourceGroupName"
                New-AzResource -Location $InfraResourceGroupLocation -PropertyObject $PropertiesObject -ResourceGroupName $InfraResourceGroupName -ResourceType Microsoft.Logic/integrationAccounts/maps -ResourceName "$IntegrationAccountName/$mapName" -ApiVersion 2016-06-01 -Force
            }
        }
    }
}
catch {
    Write-Host "Exception occurred while executing the script: $_"
    throw $_
}