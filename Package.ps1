param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $SkipBuild) { & (Join-Path $root 'Build.ps1') }
$buildInfo = Get-Content -LiteralPath (Join-Path $root 'src/BuildInfo.cs') -Raw
$buildId = [regex]::Match($buildInfo, 'Id = "([A-Za-z0-9-]+)"').Groups[1].Value
if (-not $buildId) { throw 'Build identifier missing.' }
$stage = Join-Path $root ('artifacts/package-' + $buildId + '-' + [guid]::NewGuid().ToString('N'))
$stageBin = Join-Path $stage 'dist'
New-Item -ItemType Directory -Path $stageBin -Force | Out-Null
foreach ($name in @('StickKeyboard.exe','StickKeyboard-Desktop.exe','openvr_api.dll','overlay_texture.dll','LICENSE.OpenVR.txt','app.vrmanifest')) {
    Copy-Item -LiteralPath (Join-Path $root ('dist/' + $name)) -Destination $stageBin
}
Copy-Item -LiteralPath (Join-Path $root 'dist/input') -Destination $stageBin -Recurse
Copy-Item -LiteralPath (Join-Path $root 'PORTABLE_README.md') -Destination (Join-Path $stage 'README.md')
foreach ($extra in @('LICENSE.md','THIRD_PARTY_NOTICES.md')) {
    if(Test-Path -LiteralPath (Join-Path $root $extra)){Copy-Item -LiteralPath (Join-Path $root $extra) -Destination $stage}
}
if(Test-Path -LiteralPath (Join-Path $root 'licenses')){Copy-Item -LiteralPath (Join-Path $root 'licenses') -Destination $stage -Recurse}
$output = Join-Path $root 'artifacts/distribution'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$archive = Join-Path $output ('StickKeyboard-GODAN-' + $buildId + '.zip')
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive -Force
Get-FileHash -LiteralPath $archive | Select-Object Path, Hash

