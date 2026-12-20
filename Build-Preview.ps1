$ErrorActionPreference='Stop'
$out=Join-Path $PSScriptRoot 'artifacts/distribution'
New-Item -ItemType Directory -Path $out -Force | Out-Null
foreach($app in 'VRGODAN','VRRowQWERTY','VRStickKeyboards'){
    $row=$app -eq 'VRRowQWERTY'
    $combined=$app -eq 'VRStickKeyboards'
    $root=if($combined){Join-Path $PSScriptRoot 'Combined'}elseif($row){Join-Path $PSScriptRoot 'RowQWERTY'}else{$PSScriptRoot}
    $zip=(& "$PSScriptRoot/Package.ps1" -RowQWERTY:$row -Combined:$combined | Select-Object -Last 1).Path
    $setup=Join-Path $out "$app-Setup.exe"
    & "$PSScriptRoot/installer/Build-Setup.ps1" -Payload $zip -OutputPath $setup -RowQWERTY:$row -Combined:$combined
    foreach($flag in '--self-test','--verify-payload'){
        $exe=if($flag -eq '--self-test'){Join-Path $root "dist/$app.exe"}else{$setup}
        $process=Start-Process $exe -ArgumentList $flag -Wait -WindowStyle Hidden -PassThru
        if($process.ExitCode -ne 0){throw "$app $flag failed"}
        Write-Host "$app $flag OK"
    }
    Get-FileHash $setup
}
