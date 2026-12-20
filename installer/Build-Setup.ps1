param(
    [switch]$RowQWERTY,[switch]$Combined,
    [Parameter(Mandatory=$true)][string]$Payload,
    [Parameter(Mandatory=$true)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$payloadFile = (Resolve-Path -LiteralPath $Payload).Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$define = if($Combined){'/define:COMBINED'}elseif($RowQWERTY){'/define:ROWQWERTY'}else{'/define:GODAN'}
& $compiler $define /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:$payloadFile,payload.zip" "/out:$OutputPath" (Join-Path $PSScriptRoot 'Setup.cs')
if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }
