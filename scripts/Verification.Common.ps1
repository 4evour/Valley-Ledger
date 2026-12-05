# Shared source fingerprint helpers. These hashes detect stale local evidence, not authenticity.
function Get-TextFingerprint {
    param([string]$Root, [string[]]$Paths)
    foreach ($relative in ($Paths | Sort-Object -Unique)) {
        $text = [IO.File]::ReadAllText((Join-Path $Root $relative)).Replace("`r`n", "`n")
        if ($text.Length -and $text[0] -eq [char]0xFEFF) { $text = $text.Substring(1) }
        $hasher = [Security.Cryptography.SHA256]::Create()
        try { $hash = [BitConverter]::ToString($hasher.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))).Replace('-', '').ToLowerInvariant() }
        finally { $hasher.Dispose() }
        [ordered]@{ path = $relative.Replace('\', '/'); sha256 = $hash }
    }
}
function Get-VerificationSourcePaths {
    param([string]$Root)
    foreach ($folder in @('src', 'tests', 'scripts')) {
        Get-ChildItem -LiteralPath (Join-Path $Root $folder) -File -Recurse |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj|__pycache__|[.]ruff_cache)[\\/]' -and $_.Extension -in @('.cs', '.csproj', '.py', '.ps1', '.json') } |
            ForEach-Object { $_.FullName.Substring($Root.Length + 1).Replace('\', '/') }
    }
}
function Write-VerificationJson {
    param([string]$Path, $Value)
    $Value | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $Path -Encoding utf8
}
