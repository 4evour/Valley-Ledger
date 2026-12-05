[CmdletBinding()]
param([string]$Dotnet, [string]$Python, [string]$ReportPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Dotnet) { $portable=Join-Path $root 'work/sdk/dotnet.exe'; if(Test-Path -LiteralPath $portable){$Dotnet=$portable}else{$Dotnet=(Get-Command dotnet -ErrorAction Stop).Source} }
if (-not $Python) { $Python=(Get-Command python -ErrorAction Stop).Source }
if (-not $ReportPath) { $ReportPath=Join-Path $root 'work/knowledge-bridge-report.json' }
$ReportPath=[IO.Path]::GetFullPath($ReportPath)
[IO.Directory]::CreateDirectory((Split-Path -Parent $ReportPath))|Out-Null
@{passed=$false;stage='running'}|ConvertTo-Json|Set-Content -LiteralPath $ReportPath -Encoding utf8
$fixtures=Join-Path $root ('work/knowledge-bridge-'+[Guid]::NewGuid().ToString('N'))
& $Python (Join-Path $root 'tests/knowledge/write_bridge_fixture.py') $fixtures
if($LASTEXITCODE -ne 0){throw 'Python bridge fixture compilation failed'}
& $Dotnet build (Join-Path $root 'tests/ValleyLedger.CoreTests/ValleyLedger.CoreTests.csproj') -c Release --nologo '-p:TreatWarningsAsErrors=true'
if($LASTEXITCODE -ne 0){throw 'C# knowledge reader build failed'}
$checks=@()
foreach($case in @(@{name='valid';code=0},@{name='conflict';code=0},@{name='unreviewed';code=2},@{name='missing-column';code=2})){
    $response=& $Dotnet (Join-Path $root 'tests/ValleyLedger.CoreTests/bin/Release/net6.0/ValleyLedger.CoreTests.dll') --validate-book (Join-Path $fixtures ($case.name+'.json'))
    $code=$LASTEXITCODE
    if($code -ne $case.code){throw "Bridge case $($case.name) returned $code instead of $($case.code): $response"}
    $result=$response|ConvertFrom-Json
    if(($code -eq 0) -ne [bool]$result.valid){throw 'Reader output and status disagree'}
    $checks+=@{name=$case.name;passed=$true;expectedExitCode=$case.code;actualExitCode=$code}
    Write-Output "PASS Python-to-C# book bridge: $($case.name)"
}
[ordered]@{
    suite='ValleyLedger.KnowledgeBridge';passed=$true;total=$checks.Count;failures=0;checks=$checks
    evidenceScope='Same Python DOM compiler and C# offline book reader, original synthetic fixtures only. Not Wiki fact truth, source license permission, native menu rendering, game or transport validation.'
}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $ReportPath -Encoding utf8
$global:LASTEXITCODE=0
