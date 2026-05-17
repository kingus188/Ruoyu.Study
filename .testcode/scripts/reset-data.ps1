$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$DataDir = Join-Path $RepoRoot ".testcode\data"

if (Test-Path $DataDir) {
    Remove-Item -Path $DataDir -Recurse -Force
    Write-Host "Cleaned: $DataDir" -ForegroundColor Green
}

New-Item -ItemType Directory -Path (Join-Path $DataDir "sqlite") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $DataDir "oss\uploads") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $DataDir "oss\mistakes") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $DataDir "oss\questions") -Force | Out-Null

Write-Host "Data directories recreated. Next start will initialize fresh databases." -ForegroundColor Cyan
