# Builds MdPipe-engine-<version>.zip, the pack that sets MdPipe up on a computer with no internet:
# the embedded Python with the private install of the MarkItDown version the manifest pins. Put next
# to MdPipe.exe, the app installs from it instead of downloading anything.
#
#   ./.github/scripts/make_engine_pack.ps1 -Out dist

param([string]$Out = "dist")

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$version = (Get-Content (Join-Path $root "manifest\markitdown-compat.json") -Raw | ConvertFrom-Json).stableVersion

$dir = Join-Path ([IO.Path]::GetTempPath()) "mdpipe-pack-$version"
& (Join-Path $root "tests\engine\new-engine.ps1") -Version $version -Destination $dir

# Compiled files are rebuilt on the first run; leaving them out makes the pack noticeably smaller.
Get-ChildItem $dir -Recurse -Directory -Filter "__pycache__" | Remove-Item -Recurse -Force

New-Item -ItemType Directory -Force $Out | Out-Null
$zip = Join-Path (Resolve-Path $Out) "MdPipe-engine-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($dir, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
"$hash  MdPipe-engine-$version.zip" | Out-File "$zip.sha256" -Encoding ascii -NoNewline
"{0}  {1:N0} MB  SHA256 {2}" -f (Split-Path $zip -Leaf), ((Get-Item $zip).Length / 1MB), $hash
