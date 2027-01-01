[CmdletBinding()]
param(
    [string]$Dotnet,
    [string]$GamePath = 'D:\Steam\steamapps\common\Stardew Valley',
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
if (-not $Dotnet) { $Dotnet = Join-Path $root 'work/sdk/dotnet.exe' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root 'artifacts/distribution' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$book = Join-Path $root 'src/ValleyLedger/assets/knowledge/ledger.json'
if (-not (Test-Path -LiteralPath $book)) { throw 'The one-piece distribution requires bundled offline knowledge.' }
# A build and one actual dataset-reader smoke check; no repeated full test matrix.
& $Dotnet build (Join-Path $root 'src/ValleyLedger/ValleyLedger.csproj') -c Release --nologo "-p:GamePath=$GamePath" '-p:TreatWarningsAsErrors=true'
if ($LASTEXITCODE -ne 0) { throw 'Mod build failed.' }
& $Dotnet build (Join-Path $root 'tests/ValleyLedger.CoreTests/ValleyLedger.CoreTests.csproj') -c Release --nologo '-p:TreatWarningsAsErrors=true'
if ($LASTEXITCODE -ne 0) { throw 'Knowledge reader build failed.' }
$readerOutput = & $Dotnet (Join-Path $root 'tests/ValleyLedger.CoreTests/bin/Release/net6.0/ValleyLedger.CoreTests.dll') --validate-book $book
if ($LASTEXITCODE -ne 0) { throw "Bundled knowledge was rejected: $readerOutput" }
$reader = $readerOutput | ConvertFrom-Json
$coverage = Get-Content -LiteralPath (Join-Path $root 'docs/evidence/knowledge-coverage.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$bookHash = (Get-FileHash -LiteralPath $book -Algorithm SHA256).Hash.ToLowerInvariant()
if ($coverage.items -ne $reader.ItemCount -or $coverage.dataVersion -ne $reader.Version -or $coverage.dataSha256 -ne $bookHash) { throw 'Bundled knowledge and coverage report are out of sync.' }
$categoryAudit = Get-Content -LiteralPath (Join-Path $root 'docs/evidence/item-category-audit.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$classifierHash = (Get-FileHash -LiteralPath (Join-Path $root 'src/ValleyLedger/Catalog/ItemCategories.cs') -Algorithm SHA256).Hash.ToLowerInvariant()
if ($categoryAudit.productionClassifierSha256 -ne $classifierHash) { throw 'Item category audit is out of sync with the classifier.' }
$runtimeEvidence = Get-Content -LiteralPath (Join-Path $root 'docs/evidence/box-workspace-localhost.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$runtimeSourcesMatch = $true
foreach ($source in $runtimeEvidence.sourceSha256.PSObject.Properties) {
    $path = Join-Path $root $source.Name
    if (-not (Test-Path -LiteralPath $path)) { $runtimeSourcesMatch = $false; break }
    $text = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8).Replace("`r`n", "`n")
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { $hash = [BitConverter]::ToString($hasher.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))).Replace('-', '').ToLowerInvariant() }
    finally { $hasher.Dispose() }
    if ($hash -ne $source.Value) { $runtimeSourcesMatch = $false; break }
}
$builtDllHash = (Get-FileHash -LiteralPath (Join-Path $root 'src/ValleyLedger/bin/Release/net6.0/ValleyLedger.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
$testedDllMatches = $runtimeEvidence.testedDllSha256 -eq $builtDllHash
$manifest = Get-Content -LiteralPath (Join-Path $root 'src/ValleyLedger/manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($manifest.EntryDll -ne 'ValleyLedger.dll' -or $manifest.Version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') { throw 'Invalid entry DLL or semantic version.' }
$zip = Join-Path $OutputDirectory ("ValleyLedger-" + $manifest.Version + '-zh-CN.zip')
if (Test-Path -LiteralPath $zip) { throw "Refusing to overwrite: $zip" }
$stage = Join-Path $root ('work/distribution-' + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $stage 'ValleyLedger'
[IO.Directory]::CreateDirectory($package) | Out-Null
$files = [ordered]@{
    'ValleyLedger.dll' = 'src/ValleyLedger/bin/Release/net6.0/ValleyLedger.dll'
    'manifest.json' = 'src/ValleyLedger/manifest.json'
    'assets/knowledge/ledger.json' = 'src/ValleyLedger/assets/knowledge/ledger.json'
    'LICENSE' = 'LICENSE'
    'THIRD-PARTY-NOTICES.md' = 'THIRD-PARTY-NOTICES.md'
    '先读我.txt' = 'docs/QUICKSTART.zh-CN.txt'
    '物品分类与覆盖.md' = 'docs/11-item-categories.md'
    'evidence/item-category-audit.json' = 'docs/evidence/item-category-audit.json'
    'evidence/knowledge-priority-alpha12.json' = 'docs/evidence/knowledge-priority-alpha12.json'
    '安装与使用.md' = 'docs/INSTALL.zh-CN.md'
    'KNOWLEDGE-LICENSE.md' = 'docs/KNOWLEDGE-LICENSE.md'
    'KNOWLEDGE-COVERAGE.json' = 'docs/evidence/knowledge-coverage.json'
    'KNOWLEDGE-SOURCE-REVIEW.json' = 'docs/evidence/official-zh-text-review.json'
    'LOCAL-MULTIPLAYER-SMOKE.json' = 'docs/evidence/box-workspace-localhost.json'
}
foreach ($pair in $files.GetEnumerator()) {
    $destination = Join-Path $package $pair.Key
    [IO.Directory]::CreateDirectory((Split-Path -Parent $destination)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $root $pair.Value) -Destination $destination
}
$commit = & git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot identify source commit.' }
$dirty = @(& git -C $root status --porcelain --untracked-files=normal).Count -gt 0
$hashes = [ordered]@{}
foreach ($name in $files.Keys) { $hashes[$name] = (Get-FileHash -LiteralPath (Join-Path $package $name) -Algorithm SHA256).Hash.ToLowerInvariant() }
[ordered]@{
    version=$manifest.Version; sourceBaseCommit=$commit; sourceTreeDirty=$dirty
    builtAtUtc=[DateTime]::UtcNow.ToString('o'); knowledgeItems=$reader.ItemCount; knowledgeVersion=$reader.Version
    stableRelease=$false; releaseDesignation=if ($manifest.Version -notmatch '-') { 'official_version' } else { 'prerelease_version' }; completeEncyclopedia=$false; twoComputerTested=$false
    checks=@('Release build', 'Bundled dataset accepted by production C# reader', 'ZIP allowlist and file hashes')
    localMultiplayerEvidence='LOCAL-MULTIPLAYER-SMOKE.json'
    localMultiplayerSourcesMatch=$runtimeSourcesMatch
    localMultiplayerEvidenceScope=if ($runtimeSourcesMatch -and $testedDllMatches) { 'Current-source two-process localhost targeted and automatic box-transfer smoke passed; the packaged DLL hash matches the runtime-tested DLL, while the ZIP itself was not separately installed or relaunched.' } elseif ($runtimeSourcesMatch) { 'Two-process localhost smoke passed for matching C# source; this release binary was built from the same clean commit but was not itself relaunched.' } else { 'Historical two-process localhost source evidence; current C# source differs and was not relaunched.' }
    knownLimits=@('Real transfers are always enabled; native safety guard and same-version peer handshake are still required.', 'Two-computer concurrency, disconnect/save/reconnect and physical input are untested.', 'Per-box targets are token-bound to a live chest and never fall back to automatic cross-box movement when stale.', 'Empty encyclopedia columns show a short no-data label; provenance and coverage states are in Sources.')
    files=$hashes
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $package 'BUILD-INFO.json') -Encoding utf8
Compress-Archive -LiteralPath $package -DestinationPath $zip
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entries = @($archive.Entries | Where-Object { $_.Name.Length -gt 0 })
    $allowed = @($files.Keys) + @('BUILD-INFO.json')
    $expected = @($allowed | ForEach-Object { 'ValleyLedger/' + $_ })
    $actual = @($entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    if ($entries.Count -ne $expected.Count -or @(Compare-Object $expected $actual).Count) { throw 'Unexpected ZIP content.' }
    foreach ($entry in $entries) {
        $relative = $entry.FullName.Replace('\', '/').Substring('ValleyLedger/'.Length)
        $stream = $entry.Open(); $hasher = [Security.Cryptography.SHA256]::Create()
        try { $hash = [BitConverter]::ToString($hasher.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
        finally { $stream.Dispose(); $hasher.Dispose() }
        $sourceHash = (Get-FileHash -LiteralPath (Join-Path $package $relative) -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hash -ne $sourceHash) { throw "ZIP hash mismatch: $relative" }
    }
} finally { $archive.Dispose() }
$zipHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($zip + '.sha256', $zipHash + '  ' + [IO.Path]::GetFileName($zip) + [Environment]::NewLine)
Write-Output "Distribution: $zip"
Write-Output "Offline encyclopedia: $($reader.ItemCount) items; SHA-256: $zipHash"
