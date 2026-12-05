[CmdletBinding()]
param([string]$Dotnet, [string]$ReportPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Dotnet) {
    $portable = Join-Path $root 'work\sdk\dotnet.exe'
    if (Test-Path -LiteralPath $portable) { $Dotnet = $portable }
    else { $Dotnet = (Get-Command dotnet -ErrorAction Stop).Source }
}
if (-not $ReportPath) { $ReportPath = Join-Path $root 'work\core-test-report.json' }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_NOLOGO = '1'
$project = Join-Path $root 'tests\ValleyLedger.CoreTests\ValleyLedger.CoreTests.csproj'
& $Dotnet build $project --configuration Release --nologo '-p:TreatWarningsAsErrors=true'
if ($LASTEXITCODE -ne 0) { throw "Core test build failed ($LASTEXITCODE)." }
& $Dotnet (Join-Path $root 'tests\ValleyLedger.CoreTests\bin\Release\net6.0\ValleyLedger.CoreTests.dll') --report $ReportPath
if ($LASTEXITCODE -ne 0) { throw "Core tests failed ($LASTEXITCODE); inspect $ReportPath." }
Write-Output "Core-only report: $ReportPath"
