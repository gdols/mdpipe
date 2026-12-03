# Builds the Python that MdPipe downloads for its users, installs MarkItDown in it the same way
# the app does, and runs check_engine.py with it. Once per version a client can have: the one this
# build pins (stableVersion) and the one before it, which the CLI still accepts without reinstalling.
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

# Read from the code and the manifest so this can't drift from what users actually get.
$manager = Get-Content (Join-Path $root "src\MdPipe.Infrastructure\Python\PythonEnvironmentManager.cs") -Raw
$python = [regex]::Match($manager, 'EmbeddedPythonVersion = "([^"]+)"').Groups[1].Value
$manifest = Get-Content (Join-Path $root "manifest\markitdown-compat.json") -Raw | ConvertFrom-Json
if (-not $Versions) {
    $stable = $manifest.stableVersion
    $index = [array]::IndexOf($manifest.compatibleVersions, $stable)
    $Versions = if ($Update -or $index -lt 1) { @($stable) } else { @($manifest.compatibleVersions[$index - 1], $stable) }
}

$cache = Join-Path ([IO.Path]::GetTempPath()) "mdpipe-engine"
New-Item -ItemType Directory -Force $cache | Out-Null
$zip = Join-Path $cache "python-$python-embed-amd64.zip"
if (-not (Test-Path $zip)) {
    Invoke-WebRequest "https://www.python.org/ftp/python/$python/python-$python-embed-amd64.zip" -OutFile $zip
}
$getPip = Join-Path $cache "get-pip.py"
if (-not (Test-Path $getPip)) {
    Invoke-WebRequest "https://bootstrap.pypa.io/get-pip.py" -OutFile $getPip
}

$failed = @()
foreach ($version in $Versions) {
    $dir = Join-Path $cache "python-$python-markitdown-$version"
    $exe = Join-Path $dir "python.exe"

    if (-not (Test-Path (Join-Path $dir "ready"))) {
        if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
        Expand-Archive $zip -DestinationPath $dir

        # The same three steps as PythonEnvironmentManager: turn site on, add site-packages, get pip.
        $pth = Get-ChildItem $dir -Filter "python*._pth" | Select-Object -First 1
        $lines = Get-Content $pth.FullName | ForEach-Object { if ($_.Trim().TrimStart('#').Trim() -eq "import site") { "import site" } else { $_ } }
        Set-Content -Path $pth.FullName -Value ($lines + "Lib\site-packages") -Encoding ascii

        & $exe $getPip --no-warn-script-location
        if ($LASTEXITCODE -ne 0) { throw "get-pip failed" }
        & $exe -m pip install "markitdown[all]==$version" --disable-pip-version-check --no-warn-script-location
        if ($LASTEXITCODE -ne 0) { throw "Installing MarkItDown $version failed" }
        New-Item -ItemType File (Join-Path $dir "ready") | Out-Null
    }

    Write-Host "`n=== MarkItDown $version ===" -ForegroundColor Cyan
    $arguments = @((Join-Path $PSScriptRoot "check_engine.py"))
    if ($Update) { $arguments += "--update" }
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { $failed += $version }
}

if ($failed) {
    Write-Host "`nFailed with MarkItDown $($failed -join ', ')" -ForegroundColor Red
    exit 1
}
