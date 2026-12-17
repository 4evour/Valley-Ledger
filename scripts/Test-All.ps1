[CmdletBinding()]
param(
    [string]$Dotnet,
    [string]$GamePath = 'D:\Steam\steamapps\common\Stardew Valley',
    [string]$Python = 'python',
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')
if (-not $Dotnet) {
    $portable = Join-Path $root 'work\sdk\dotnet.exe'
    $Dotnet = if (Test-Path -LiteralPath $portable) { $portable } else { (Get-Command dotnet -ErrorAction Stop).Source }
}
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root 'work\verification-latest' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$before = @(Get-TextFingerprint -Root $root -Paths @(Get-VerificationSourcePaths -Root $root))
# Invalidate the prior success marker BEFORE starting: a failed run cannot leave a reusable pass.
Write-VerificationJson (Join-Path $OutputDirectory 'verification.json') ([ordered]@{ passed = $false; stage = 'running' })
& (Join-Path $PSScriptRoot 'Test-Core.ps1') -Dotnet $Dotnet -ReportPath (Join-Path $OutputDirectory 'core-tests.json')
& (Join-Path $PSScriptRoot 'Test-GameAdapter.ps1') -Dotnet $Dotnet -GamePath $GamePath -ReportPath (Join-Path $OutputDirectory 'game-adapter-tests.json')
& (Join-Path $PSScriptRoot 'Test-NativeSync.ps1') -Dotnet $Dotnet -GamePath $GamePath -ReportPath (Join-Path $OutputDirectory 'native-sync-tests.json')
& (Join-Path $PSScriptRoot 'Test-Knowledge.ps1') -Python $Python
& (Join-Path $PSScriptRoot 'Test-KnowledgeBridge.ps1') -Dotnet $Dotnet -Python $Python -ReportPath (Join-Path $OutputDirectory 'knowledge-bridge.json')
& $Dotnet build (Join-Path $root 'src\ValleyLedger\ValleyLedger.csproj') -c Release --nologo "-p:GamePath=$GamePath" '-p:TreatWarningsAsErrors=true'
if ($LASTEXITCODE -ne 0) { throw 'Mod build failed.' }
$after = @(Get-TextFingerprint -Root $root -Paths @(Get-VerificationSourcePaths -Root $root))
if (($before | ConvertTo-Json -Depth 4 -Compress) -ne ($after | ConvertTo-Json -Depth 4 -Compress)) { throw 'Sources changed during verification; rerun against a stable checkout.' }
$corePaths = @('scripts/Test-Core.ps1', 'src/ValleyLedger/Catalog/ItemCategories.cs') + @($after | Where-Object { $_.path -match '^src/ValleyLedger/Core/' -or $_.path -match '^tests/ValleyLedger.CoreTests/' } | ForEach-Object { $_.path })
$adapterPaths = @('scripts/Test-GameAdapter.ps1', 'src/ValleyLedger/Core/Transfer.cs', 'src/ValleyLedger/Core/TransferBatch.cs', 'src/ValleyLedger/Storage/GameStacks.cs', 'src/ValleyLedger/Storage/NativeChestContainer.cs') + @($after | Where-Object { $_.path -match '^tests/ValleyLedger.GameAdapterTests/' } | ForEach-Object { $_.path })
$nativePaths = @('scripts/Test-NativeSync.ps1', 'src/ValleyLedger/Core/CreativeGate.cs', 'src/ValleyLedger/Core/PeerTransferProtocol.cs', 'src/ValleyLedger/Core/PeerTransferClient.cs', 'src/ValleyLedger/Storage/NativePeerTransfer.cs', 'src/ValleyLedger/Core/Transfer.cs', 'src/ValleyLedger/Core/TransferBatch.cs', 'src/ValleyLedger/Storage/GameStacks.cs', 'src/ValleyLedger/Storage/NativeChestContainer.cs', 'src/ValleyLedger/Storage/NativeInventorySync.cs', 'src/ValleyLedger/Runtime/PeerInventoryGuard.cs') + @($after | Where-Object { $_.path -match '^tests/ValleyLedger.NativeSyncTests/' } | ForEach-Object { $_.path })
$bridgePaths = @('scripts/Test-KnowledgeBridge.ps1', 'src/ValleyLedger/Core/Knowledge.cs', 'src/ValleyLedger/Catalog/ItemCategories.cs') + @($after | Where-Object { $_.path -match '^tests/ValleyLedger.CoreTests/' -or $_.path -match '^scripts/knowledge/' -or $_.path -match '^tests/knowledge/' } | ForEach-Object { $_.path })
foreach ($suite in @(@{name='core-tests';paths=$corePaths;scope='game-independent core only; not game or multiplayer proof'}, @{name='game-adapter-tests';paths=$adapterPaths;scope='installed game assemblies with synthetic content only; no running game, saves or transport'}, @{name='native-sync-tests';paths=$nativePaths;scope='native Farmer roots and guard patch checks in memory; four fixture-only initialization suppressions; no game process or transport'}, @{name='knowledge-bridge';paths=$bridgePaths;scope='Python DOM compiler to C# book reader with original synthetic data only; not Wiki truth, source rights or native UI proof'})) {
    Write-VerificationJson (Join-Path $OutputDirectory ($suite.name + '-provenance.json')) ([ordered]@{
        recordedDate = [DateTime]::UtcNow.ToString('yyyy-MM-dd'); report = 'docs/evidence/' + $suite.name + '.json'
        scope = $suite.scope; files = @(Get-TextFingerprint -Root $root -Paths $suite.paths)
        normalization = 'UTF-8 text without BOM; CRLF normalized to LF'
    })
}
Write-VerificationJson (Join-Path $OutputDirectory 'source-state.json') ([ordered]@{ files = $after })
# Check the evidence being recorded, not an unrelated older report left in docs/evidence.
& (Join-Path $PSScriptRoot 'Check-Docs.ps1') -EvidenceDirectory $OutputDirectory -ReportPath (Join-Path $OutputDirectory 'documentation-checks.json')
$dll = Join-Path $root 'src\ValleyLedger\bin\Release\net6.0\ValleyLedger.dll'
$core = Get-Content -LiteralPath (Join-Path $OutputDirectory 'core-tests.json') -Raw | ConvertFrom-Json
$adapter = Get-Content -LiteralPath (Join-Path $OutputDirectory 'game-adapter-tests.json') -Raw | ConvertFrom-Json
$bridge = Get-Content -LiteralPath (Join-Path $OutputDirectory 'knowledge-bridge.json') -Raw | ConvertFrom-Json
$native = Get-Content -LiteralPath (Join-Path $OutputDirectory 'native-sync-tests.json') -Raw | ConvertFrom-Json
Write-VerificationJson (Join-Path $OutputDirectory 'verification.json') ([ordered]@{
    passed = $true; recordedAtUtc = [DateTime]::UtcNow.ToString('o'); coreChecks = $core.total; coreFailures = $core.failures
    installedAssemblyChecks = $adapter.total; installedAssemblyFailures = $adapter.failures; nativeRootChecks = $native.total; nativeRootFailures = $native.failures; knowledgeChecksPassed = $true; knowledgeBridgeChecks = $bridge.total; knowledgeBridgeFailures = $bridge.failures
    modAssemblySha256 = (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant()
    gameProcessTested = $false; twoComputerTested = $false; completeEncyclopedia = $false; stableReleaseEligible = $false
    scope = 'Build, pure-core tests, installed-assembly synthetic fixtures, native Farmer-root/guard fixtures, knowledge regression/lint and document consistency only.'
})
Write-Output "Verification passed (limited scope). Evidence: $OutputDirectory"
