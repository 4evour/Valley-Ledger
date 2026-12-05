[CmdletBinding()]
param(
    [string]$Dotnet,
    [string]$GamePath = 'D:\Steam\steamapps\common\Stardew Valley',
    [string]$ReportPath
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Dotnet) {
    $portable = Join-Path $root 'work\sdk\dotnet.exe'
    $Dotnet = if (Test-Path -LiteralPath $portable) { $portable } else { (Get-Command dotnet -ErrorAction Stop).Source }
}
$GamePath = [IO.Path]::GetFullPath($GamePath)
if (-not (Test-Path -LiteralPath (Join-Path $GamePath 'Stardew Valley.dll'))) { throw 'A legal local game installation is required.' }
if (-not $ReportPath) { $ReportPath = Join-Path $root 'work\game-adapter-test-report.json' }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$project = Join-Path $root 'tests\ValleyLedger.GameAdapterTests\ValleyLedger.GameAdapterTests.csproj'
& $Dotnet build $project -c Release --nologo "-p:GamePath=$GamePath" '-p:TreatWarningsAsErrors=true'
if ($LASTEXITCODE -ne 0) { throw "Installed-assembly test build failed ($LASTEXITCODE)." }
& $Dotnet (Join-Path $root 'tests\ValleyLedger.GameAdapterTests\bin\Release\net6.0\ValleyLedger.GameAdapterTests.dll') --game-path $GamePath --report $ReportPath
if ($LASTEXITCODE -ne 0) { throw "Installed-assembly tests failed ($LASTEXITCODE); see $ReportPath." }
Write-Output "Assembly-adapter-only report: $ReportPath"
