[CmdletBinding()]
param([string]$Root, [string]$ReportPath, [string]$EvidenceDirectory)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
$Root = [IO.Path]::GetFullPath($Root)
if (-not $EvidenceDirectory) { $EvidenceDirectory = Join-Path $Root 'docs/evidence' }
$problems = [Collections.Generic.List[string]]::new()
$links = 0
$baseline = Get-Content -LiteralPath (Join-Path $Root 'docs\baseline.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$trace = Get-Content -LiteralPath (Join-Path $Root 'docs\traceability.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($baseline.baselineVersion -ne $trace.baselineVersion) { $problems.Add('Baseline/trace version mismatch.') }
if ($baseline.project.repository -ne '4evour/Valley-Ledger') { $problems.Add('Repository identity drift.') }
if ($baseline.delivery.requiresUserAlphaApprovalAtEachStage -or $baseline.delivery.requiresDocker) { $problems.Add('Delivery/environment contradict user decision.') }
if ($baseline.engineering.persistentTransitChosen -or $baseline.engineering.persistentTransitApproved) { $problems.Add('Persistent transit has not been selected or approved.') }
if (-not $baseline.scope.creativeSpawningSeparateFromTransfers) { $problems.Add('Independent creative requirement is missing.') }
$files = @((Get-Item -LiteralPath (Join-Path $Root 'AGENTS.md')), (Get-Item -LiteralPath (Join-Path $Root 'README.md')))
$files += @(Get-ChildItem -LiteralPath (Join-Path $Root 'docs') -Filter '*.md' -File -Recurse)
foreach ($file in $files) {
    $text = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    foreach ($match in [regex]::Matches($text, '\]\(([^)]+)\)')) {
        $target = $match.Groups[1].Value
        if ($target -match '^[a-zA-Z]+://' -or $target.StartsWith('#')) { continue }
        $target = ($target -split '#', 2)[0]
        $links++
        if (-not (Test-Path -LiteralPath (Join-Path $file.DirectoryName $target))) { $problems.Add("Broken local link in $($file.Name): $target") }
    }
    if ($file.DirectoryName -notlike '*\archive' -and $file.DirectoryName -notlike '*\decisions') {
        if ($text -match '待用户核定，不是已冻结方案|版本：0\.1（待核定）|设计基线待核定|原核定点（历史') { $problems.Add("Superseded active baseline wording: $($file.Name)") }
    }
}
$product = Get-Content -LiteralPath (Join-Path $Root 'docs\01-product.md') -Raw -Encoding UTF8
$verification = Get-Content -LiteralPath (Join-Path $Root 'docs\05-verification.md') -Raw -Encoding UTF8
$seen = [Collections.Generic.HashSet[string]]::new()
$tests = [Collections.Generic.HashSet[string]]::new()
foreach ($requirement in $trace.requirements) {
    if (-not $seen.Add($requirement.id)) { $problems.Add("Duplicate requirement: $($requirement.id)") }
    if (-not $product.Contains('| ' + $requirement.id + ' |')) { $problems.Add("Missing product requirement: $($requirement.id)") }
    foreach ($test in $requirement.acceptanceTests) {
        [void]$tests.Add($test)
        $pattern = '(?m)(?:^- ' + [regex]::Escape($test) + '：|^\| ' + [regex]::Escape($test) + ' \|)'
        if ($verification -notmatch $pattern) { $problems.Add("Undefined acceptance test: $test") }
    }
    foreach ($evidence in $requirement.evidence) {
        if ($evidence.path -and -not (Test-Path -LiteralPath (Join-Path $Root $evidence.path))) { $problems.Add("Missing evidence path: $($evidence.path)") }
    }
}
foreach ($match in [regex]::Matches($product, '(?m)^\| ((?:INV|MP|ENC|UI|GEN|REL)-\d+) \|')) {
    if (-not $seen.Contains($match.Groups[1].Value)) { $problems.Add("Unmapped product requirement: $($match.Groups[1].Value)") }
}
foreach ($suite in @('core-tests', 'game-adapter-tests', 'native-sync-tests', 'knowledge-bridge')) {
$testReport = Get-Content -LiteralPath (Join-Path $EvidenceDirectory ($suite + '.json')) -Raw -Encoding UTF8 | ConvertFrom-Json
if ($testReport.failures -ne 0 -or $testReport.total -lt 1) { $problems.Add("Nonpassing evidence suite: $suite") }
$provenance = Get-Content -LiteralPath (Join-Path $EvidenceDirectory ($suite + '-provenance.json')) -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($entry in $provenance.files) {
    $path = Join-Path $Root $entry.path
    if (-not (Test-Path -LiteralPath $path)) { $problems.Add("Missing evidence source: $($entry.path)"); continue }
    $text = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8).Replace("`r`n", "`n")
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { $hash = [BitConverter]::ToString($hasher.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))).Replace('-', '').ToLowerInvariant() }
    finally { $hasher.Dispose() }
    if ($hash -ne $entry.sha256) { $problems.Add("Evidence source changed; rerun tests and refresh provenance: $($entry.path)") }
}
}
$report = [ordered]@{
    evidenceScope = 'documentation consistency only; not implementation correctness'
    baselineVersion = $baseline.baselineVersion
    markdownFilesChecked = $files.Count
    localLinksChecked = $links
    requirementsChecked = $seen.Count
    acceptanceTestsReferenced = $tests.Count
    problems = @($problems.ToArray())
}
if ($ReportPath) {
    $parent = Split-Path -Parent ([IO.Path]::GetFullPath($ReportPath))
    [IO.Directory]::CreateDirectory($parent) | Out-Null
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $ReportPath -Encoding utf8
}
$report | ConvertTo-Json -Depth 6
if ($problems.Count) { throw "Documentation checks failed: $($problems.Count)." }
