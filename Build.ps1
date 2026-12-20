param([string]$NativeCompiler,[switch]$Combined)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x compiler is required.' }
$targetRoot=if($Combined){Join-Path $root 'Combined'}else{$root}
$app=if($Combined){'VRStickKeyboards'}else{'VRGODAN'}
$name=if($Combined){'VR Stick Keyboards'}else{'VR GODAN'}
$key=if($Combined){'local.vrstickkeyboards.combined'}else{'local.stickkeyboard.prototype'}
$define=if($Combined){'/define:COMBINED'}else{'/define:GODAN'}
$out = Join-Path $targetRoot 'dist'
New-Item -ItemType Directory -Path $out -Force | Out-Null
if(-not $NativeCompiler){
    $nativeCommand=Get-Command g++.exe -ErrorAction SilentlyContinue
    if($nativeCommand){$NativeCompiler=$nativeCommand.Source}
    elseif(Test-Path -LiteralPath 'E:\prog\w64devkit\bin\g++.exe'){$NativeCompiler='E:\prog\w64devkit\bin\g++.exe'}
}
if (-not $NativeCompiler -or -not (Test-Path -LiteralPath $NativeCompiler)) { throw 'Pass -NativeCompiler with the full path to w64devkit g++.exe, or add g++.exe to PATH.' }
# The native DLL is only rebuilt when OverlayTexture.cpp changed; a running instance
# locks the loaded DLL (Windows forbids renaming it), so skip otherwise.
$cppSource = Join-Path $root 'src/OverlayTexture.cpp'
$nativeDll = Join-Path $out 'overlay_texture.dll'
$needsNative = -not (Test-Path -LiteralPath $nativeDll)
if (Test-Path -LiteralPath $nativeDll) {
    if ((Get-Item -LiteralPath $cppSource).LastWriteTime -gt (Get-Item -LiteralPath $nativeDll).LastWriteTime) {
        $needsNative = $true
    }
}
if ($needsNative) {
    $staleDll = Join-Path $out 'overlay_texture.dll.old'
    Remove-Item -LiteralPath $staleDll -Force -ErrorAction SilentlyContinue
    try { Rename-Item -LiteralPath $nativeDll -NewName 'overlay_texture.dll.old' -Force -ErrorAction SilentlyContinue } catch {}
    & $nativeCompiler -std=c++11 -O2 -shared -static-libgcc -static-libstdc++ $cppSource -o $nativeDll -ld3d11 -ldxgi -luuid
    if ($LASTEXITCODE -ne 0) { throw 'D3D11 overlay bridge compilation failed.' }
}
# A running instance locks dist\VRGODAN.exe against writing; renaming the file
# aside is allowed even while running, so csc can write a fresh one.
foreach ($target in @("$app.exe","$app-Desktop.exe")) {
    $path = Join-Path $out $target
    if (Test-Path -LiteralPath $path) {
        $stale = Join-Path $out ($target + '.old')
        Remove-Item -LiteralPath $stale -Force -ErrorAction SilentlyContinue
        try { Rename-Item -LiteralPath $path -NewName ($target + '.old') -Force -ErrorAction SilentlyContinue } catch {}
    }
}
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
if($Combined){
    $sources+=@('RowQWERTY/src/Row.cs','RowQWERTY/src/Renderer.cs','Combined/src/CombinedTest.cs') | ForEach-Object {Join-Path $root $_}
}
$sources += Join-Path $root 'vendor\openvr_api.cs'
& $compiler $define /nologo /target:winexe /platform:x64 /optimize+ /debug:pdbonly /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll ('/out:' + (Join-Path $out "$app.exe")) $sources
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
& $compiler $define /nologo /target:winexe /platform:x64 /optimize+ /debug:pdbonly /codepage:65001 /define:DESKTOP_BUILD /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll ('/out:' + (Join-Path $out "$app-Desktop.exe")) $sources
if ($LASTEXITCODE -ne 0) { throw 'Desktop compilation failed.' }
$buildInfo = Get-Content -LiteralPath (Join-Path $root 'src\BuildInfo.cs') -Raw
$buildId = [regex]::Matches($buildInfo, 'Id = "([A-Za-z0-9-]+)"')[[int](!$Combined)].Groups[1].Value
if (-not $buildId) { throw 'Build identifier was not found.' }
Copy-Item -LiteralPath (Join-Path $out "$app-Desktop.exe") -Destination (Join-Path $out ("$app-Desktop-" + $buildId + '.exe')) -Force
Copy-Item -LiteralPath (Join-Path $out "$app.exe") -Destination (Join-Path $out ("$app-" + $buildId + '.exe')) -Force
# A running instance keeps openvr_api.dll loaded and locked; it never changes, so a
# failed copy here is harmless.
try { Copy-Item -LiteralPath (Join-Path $root 'vendor\openvr_api.dll') -Destination $out -Force } catch { Write-Output 'openvr_api.dll copy skipped (locked by running instance).' }
try { Copy-Item -LiteralPath (Join-Path $root 'vendor\LICENSE.OpenVR.txt') -Destination $out -Force } catch {}
Copy-Item -LiteralPath (Join-Path $root 'input') -Destination $out -Recurse -Force
if($Combined){
    foreach($file in Get-ChildItem "$out/input" -Filter '*.json'){
        $json=[IO.File]::ReadAllText($file.FullName).Replace('local.stickkeyboard.prototype',$key).Replace('GODAN vowels/consonants; left grip numpad, right grip flick','GODAN / RowQWERTY')
        [IO.File]::WriteAllText($file.FullName,$json)
    }
}
$manifest = @{ applications = @(@{
    app_key = $key
    launch_type = 'binary'
    binary_path_windows = "$app.exe"
    action_manifest_path = 'input/actions.json'
    arguments = '--start-hidden'
    is_dashboard_overlay = $true
    strings = @{ en_us = @{ name = $name } }
}) }
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $out 'app.vrmanifest') -Encoding utf8
Write-Output (Join-Path $out "$app.exe")
Write-Output (Join-Path $out "$app-Desktop.exe")
Write-Output (Join-Path $out ("$app-Desktop-" + $buildId + '.exe'))

