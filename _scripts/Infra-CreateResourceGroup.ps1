param (
    [Parameter(Mandatory=$true)][string]$ResourceGroupName = $(throw "ResourceGroupName is required"),   
    [Parameter(Mandatory=$false)][string]$ResourceGroupLocation = "West Europe",
    [Parameter(Mandatory=$false)][Hashtable]$Tag
)

Write-Host "Create Resourcegroup..."
$resourceGroup = Get-AzResourceGroup -Name $ResourceGroupName -ErrorAction SilentlyContinue
if(!$resourceGroup)
{
    Write-Host "Creating resource group '$resourceGroupName' in location '$ResourceGroupLocation'";
    New-AzResourceGroup -Name $ResourceGroupName -Location $ResourceGroupLocation -Tag $Tag
}
else
{
    Write-Host "Update resource group '$resourceGroupName' in location '$ResourceGroupLocation'";
    Set-AzResourceGroup -Name $ResourceGroupName -Tag $Tag 
}