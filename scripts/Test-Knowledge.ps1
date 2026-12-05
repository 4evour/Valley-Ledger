[CmdletBinding()]
param([string]$Python)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Python) { $Python = (Get-Command python -ErrorAction Stop).Source }
$targets = @((Join-Path $root 'scripts\knowledge'), (Join-Path $root 'tests\knowledge'))
& $Python -m ruff check @targets
if ($LASTEXITCODE -ne 0) { throw 'Knowledge lint failed.' }
& $Python -m ruff format --check @targets
if ($LASTEXITCODE -ne 0) { throw 'Knowledge formatting check failed.' }
& $Python -m unittest discover -s (Join-Path $root 'tests\knowledge') -v
if ($LASTEXITCODE -ne 0) { throw 'Knowledge regression tests failed.' }
