# Backward-compatible entry point. alpha.5 packages include offline knowledge.
[CmdletBinding()]
param(
    [string]$Dotnet,
    [string]$GamePath = 'D:\Steam\steamapps\common\Stardew Valley',
    [string]$Python,
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Build-Distribution.ps1') -Dotnet $Dotnet -GamePath $GamePath -OutputDirectory $OutputDirectory
