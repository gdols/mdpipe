# Builds the embedded Python that MdPipe downloads for its users and installs MarkItDown in it the
# way the app does, from packages.json: the private install, plus any connected features asked for.
# Used by run.ps1 for the engine tests and by the release workflow for the engine pack.
#
#   ./tests/engine/new-engine.ps1 -Version 0.1.10 -Destination C:\temp\engine
#   ./tests/engine/new-engine.ps1 -Version 0.1.10 -Destination C:\temp\engine -Features web,images-llm

param(
    [Parameter(Mandatory)] [string]$Version,
    [Parameter(Mandatory)] [string]$Destination,
    [string[]]$Features = @()
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")

# Read from the code so this can't drift from what users actually get.
$manager = Get-Content (Join-Path $root "src\MdPipe.Infrastructure\Python\PythonEnvironmentManager.cs") -Raw
$python = [regex]::Match($manager, 'EmbeddedPythonVersion = "([^"]+)"').Groups[1].Value
$packages = Get-Content (Join-Path $root "src\MdPipe.Infrastructure\Python\packages.json") -Raw | ConvertFrom-Json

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

if (Test-Path $Destination) { Remove-Item -Recurse -Force $Destination }
Expand-Archive $zip -DestinationPath $Destination
$exe = Join-Path $Destination "python.exe"

# The same three steps as PythonEnvironmentManager: turn site on, add site-packages, get pip.
$pth = Get-ChildItem $Destination -Filter "python*._pth" | Select-Object -First 1
$lines = Get-Content $pth.FullName | ForEach-Object { if ($_.Trim().TrimStart('#').Trim() -eq "import site") { "import site" } else { $_ } }
Set-Content -Path $pth.FullName -Value ($lines + "Lib\site-packages") -Encoding ascii

& $exe $getPip --no-warn-script-location
if ($LASTEXITCODE -ne 0) { throw "get-pip failed" }

# @() around all of it: with a single package PowerShell would hand back a plain string, and
# splatting a string passes it to pip one character at a time.
$specs = @(@($packages.base) + @($Features | ForEach-Object { $packages.features.$_.install }) |
    ForEach-Object { $_ -replace '\{markitdown\}', $Version })
"Installing: $($specs -join ' ')"
& $exe -m pip install @specs --disable-pip-version-check --no-warn-script-location
if ($LASTEXITCODE -ne 0) { throw "Installing MarkItDown $Version failed" }
