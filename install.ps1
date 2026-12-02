<#
  Builds the repro and registers it for one Revit version (per user, %APPDATA%\Autodesk\Revit\Addins\<year>).
    -Control   also registers the VendorId "eVolve" control command (diagnostic only)
    -Uninstall removes both manifests
#>
param(
    [string]$RevitVersion = '2026',
    [switch]$Control,
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
$addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$RevitVersion"
$manifests = 'EvolveVendorRepro.addin', 'EvolveVendorRepro.Control.addin' | ForEach-Object { Join-Path $addins $_ }
if ($Uninstall) { $manifests | Where-Object { Test-Path $_ } | Remove-Item; return }

$out = Join-Path $PSScriptRoot "bin\R$RevitVersion"
dotnet build (Join-Path $PSScriptRoot 'EvolveVendorRepro.csproj') -c Release -v q -clp:ErrorsOnly "-p:RevitVersion=$RevitVersion" -o $out
if ($LASTEXITCODE) { throw 'build failed' }
$dll = Join-Path $out 'EvolveVendorRepro.dll'

function Write-Manifest($path, $clientId, $cls, $text, $vendorId, $vendorDescription) {
    @"
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <AddIn Type="Command">
    <Name>$text</Name>
    <Text>$text</Text>
    <Assembly>$dll</Assembly>
    <ClientId>$clientId</ClientId>
    <FullClassName>$cls</FullClassName>
    <VendorId>$vendorId</VendorId>
    <VendorDescription>$vendorDescription</VendorDescription>
  </AddIn>
</RevitAddIns>
"@ | Set-Content -Encoding utf8 $path
}

New-Item -ItemType Directory -Force $addins | Out-Null
Write-Manifest $manifests[0] '6B1E0F7A-3C55-4E0B-9A2D-91E0A0D4C001' 'EvolveVendorRepro.ReproCommand' 'eVolve repro (customer VendorId)' 'Customer' 'Customer add-in'
if ($Control) {
    Write-Manifest $manifests[1] '6B1E0F7A-3C55-4E0B-9A2D-91E0A0D4C002' 'EvolveVendorRepro.ControlCommand' 'eVolve repro (control, VendorId eVolve)' 'eVolve' 'Control: same code, eVolve VendorId'
}
elseif (Test-Path $manifests[1]) { Remove-Item $manifests[1] }
"Registered in $addins. Run from Add-Ins > External Tools; reports go to $env:TEMP\evolve-vendor-repro-*.txt"
