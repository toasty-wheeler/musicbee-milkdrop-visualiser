# Builds the plugin and the installer (MilkDrop 3 bundled).
#   .\installer\build.ps1 -MilkDrop "C:\path\to\MilkDrop 3.37"
param([Parameter(Mandatory = $true)][string]$MilkDrop)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path (Join-Path $MilkDrop 'MilkDrop 3.exe'))) { throw "'MilkDrop 3.exe' not found in $MilkDrop" }
dotnet build (Join-Path $root 'plugin\RetroVis.csproj') -c Release -nologo -v q
if ($LASTEXITCODE) { throw 'plugin build failed' }
$iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source
if (-not $iscc) { $iscc = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' }
& $iscc "/DMilkDropDir=$MilkDrop" (Join-Path $PSScriptRoot 'Setup.iss')
if ($LASTEXITCODE) { throw 'installer build failed' }
