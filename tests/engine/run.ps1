# Builds the Python that MdPipe downloads for its users, installs MarkItDown in it the same way
# the app does, and runs check_engine.py with it. Once per version a client can have: the one this
# build pins (stableVersion) and the one before it, which the CLI still accepts without reinstalling.
# The connected features are installed too, so their checks run; markitdown-ocr needs 0.1.10.
#
#   ./tests/engine/run.ps1             # both versions
#   ./tests/engine/run.ps1 0.1.10      # just one
#   ./tests/engine/run.ps1 -Update     # rewrite tests/engine/expected with the pinned version

param(
    [string[]]$Versions,
    [switch]$Update
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")

$manifest = Get-Content (Join-Path $root "manifest\markitdown-compat.json") -Raw | ConvertFrom-Json
if (-not $Versions) {
    $stable = $manifest.stableVersion
    $index = [array]::IndexOf($manifest.compatibleVersions, $stable)
    $Versions = if ($Update -or $index -lt 1) { @($stable) } else { @($manifest.compatibleVersions[$index - 1], $stable) }
}

$cache = Join-Path ([IO.Path]::GetTempPath()) "mdpipe-engine"
$failed = @()
foreach ($version in $Versions) {
    $features = @("web", "images-azure")
    if ([version]$version -ge [version]"0.1.10") { $features += "images-llm" }

    $dir = Join-Path $cache "markitdown-$version-$($features -join '+')"
    if (-not (Test-Path (Join-Path $dir "ready"))) {
        & (Join-Path $PSScriptRoot "new-engine.ps1") -Version $version -Destination $dir -Features $features
        New-Item -ItemType File (Join-Path $dir "ready") | Out-Null
    }

    Write-Host "`n=== MarkItDown $version ===" -ForegroundColor Cyan
    $arguments = @((Join-Path $PSScriptRoot "check_engine.py"))
    if ($Update) { $arguments += "--update" }
    & (Join-Path $dir "python.exe") @arguments
    if ($LASTEXITCODE -ne 0) { $failed += $version }
}

if ($failed) {
    Write-Host "`nFailed with MarkItDown $($failed -join ', ')" -ForegroundColor Red
    exit 1
}
