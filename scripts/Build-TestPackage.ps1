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
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root 'artifacts' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$job = Join-Path $root ('work\package-' + [Guid]::NewGuid().ToString('N'))
$evidence = Join-Path $job 'evidence'
& (Join-Path $PSScriptRoot 'Test-All.ps1') -Dotnet $Dotnet -GamePath $GamePath -Python $Python -OutputDirectory $evidence
$verification = Get-Content -LiteralPath (Join-Path $evidence 'verification.json') -Raw | ConvertFrom-Json
if ($verification.passed -ne $true -or $verification.coreFailures -ne 0 -or $verification.installedAssemblyFailures -ne 0 -or $verification.nativeRootFailures -ne 0 -or $verification.knowledgeBridgeFailures -ne 0) { throw 'Fresh verification did not pass.' }
$recorded = (Get-Content -LiteralPath (Join-Path $evidence 'source-state.json') -Raw | ConvertFrom-Json).files
$current = @(Get-TextFingerprint -Root $root -Paths @(Get-VerificationSourcePaths -Root $root))
if (($recorded | ConvertTo-Json -Depth 4 -Compress) -ne ($current | ConvertTo-Json -Depth 4 -Compress)) { throw 'Sources changed after verification.' }
$manifestPath = Join-Path $root 'src\ValleyLedger\manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.Version -notmatch '^[0-9]+[.][0-9]+[.][0-9]+-alpha[.][0-9]+$') { throw 'This packager only creates explicitly marked technical alpha packages.' }
$dll = Join-Path $root 'src\ValleyLedger\bin\Release\net6.0\ValleyLedger.dll'
if ((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant() -ne $verification.modAssemblySha256) { throw 'Built assembly changed after tests.' }
$package = Join-Path $job 'ValleyLedger'
[IO.Directory]::CreateDirectory($package) | Out-Null
Copy-Item -LiteralPath $dll -Destination (Join-Path $package 'ValleyLedger.dll')
Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $package 'manifest.json')
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $package 'LICENSE')
Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination (Join-Path $package 'THIRD-PARTY-NOTICES.md')
Copy-Item -LiteralPath (Join-Path $root 'docs\TEST-PACKAGE.md') -Destination (Join-Path $package 'TEST-PACKAGE.md')
$commit = & git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Unable to identify source revision.' }
$dirty = @(& git -C $root status --porcelain --untracked-files=normal).Count -gt 0
Write-VerificationJson (Join-Path $package 'BUILD-INFO.json') ([ordered]@{
    version = $manifest.Version; createdAtUtc = [DateTime]::UtcNow.ToString('o'); sourceBaseCommit = $commit; sourceTreeDirty = $dirty
    modAssemblySha256 = $verification.modAssemblySha256; coreChecks = $verification.coreChecks
    installedAssemblyChecks = $verification.installedAssemblyChecks; nativeRootChecks = $verification.nativeRootChecks; knowledgeBridgeChecks = $verification.knowledgeBridgeChecks; knowledgeChecksPassed = $verification.knowledgeChecksPassed
    gameAssemblyVersion = (Get-Content -LiteralPath (Join-Path $evidence 'game-adapter-tests.json') -Raw | ConvertFrom-Json).gameAssemblyVersion
    gameProcessTested = $false; twoComputerTested = $false; completeEncyclopedia = $false; stableReleaseEligible = $false
    limitations = @('Client full-world snapshot path has not been transport-tested.', 'Client real transfers are experimental and default off; both peers must explicitly opt in. Real SMAPI ordering, disconnect/save/reconnect and observer delivery remain untested.', 'Native rendering/input and creative spawning have not been tested in a running game.', 'No distributable Wiki knowledge dataset is bundled.')
})
# Strict allowlist: no recursive copy of bin/, game assemblies, saves, configs, images or Wiki caches.
$allowed = @('ValleyLedger.dll', 'manifest.json', 'LICENSE', 'TEST-PACKAGE.md', 'BUILD-INFO.json', 'THIRD-PARTY-NOTICES.md')
$zip = Join-Path $OutputDirectory ('ValleyLedger-' + $manifest.Version + '-test.zip')
if (Test-Path -LiteralPath $zip) { throw "Refusing to overwrite existing package: $zip" }
Compress-Archive -LiteralPath $package -DestinationPath $zip
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entries = @($archive.Entries | Where-Object { $_.Name.Length -gt 0 })
    $expected = @($allowed | ForEach-Object { 'ValleyLedger/' + $_ })
    $actual = @($entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    if ($entries.Count -ne $allowed.Count -or @(Compare-Object $expected $actual).Count) { throw 'Package ZIP entry allowlist failed.' }
    foreach ($entry in $entries) {
        $name = $entry.FullName.Replace('\', '/').Substring('ValleyLedger/'.Length)
        $stream = $entry.Open(); $sha = [Security.Cryptography.SHA256]::Create()
        try { $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
        finally { $sha.Dispose(); $stream.Dispose() }
        if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $package $name) -Algorithm SHA256).Hash.ToLowerInvariant()) { throw "ZIP content mismatch: $name" }
    }
}
finally { $archive.Dispose() }
$zipHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$zipHash  $([IO.Path]::GetFileName($zip))" | Set-Content -LiteralPath ($zip + '.sha256') -Encoding ascii
Write-VerificationJson (Join-Path $OutputDirectory ('ValleyLedger-' + $manifest.Version + '-package-check.json')) ([ordered]@{
    passed = $true; scope = 'Fresh automated checks and ZIP allowlist/content hash inspection only; not game installation or runtime validation.'
    zipFile = [IO.Path]::GetFileName($zip); sha256 = $zipHash; entries = $actual; sourceFiles = $current
})
Write-Output "Technical test package only: $zip"
