# Builds the mod into 1.6\Assemblies. Needs the .NET 8 SDK and a RimWorld 1.6 install to compile against.
param([Parameter(Mandatory)][string]$RimWorldDir)
$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet-sdk8\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }
& $dotnet build (Join-Path $PSScriptRoot '..\Source\CaravanPriceTags.csproj') -c Release -nologo "-p:RimWorldDir=$RimWorldDir"
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
