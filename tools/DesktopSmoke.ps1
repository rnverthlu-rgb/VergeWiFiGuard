param([ValidateSet('beta1','candidate','beta2')][string]$Build,[string]$Layout)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true'){throw "Requires an isolated Windows job"}
Set-Location (Split-Path $PSScriptRoot)
$dir="dist/下载 测试/$Build"
New-Item -ItemType Directory -Path $dir -Force|Out-Null
$files='VergeWiFiGuard-Setup-x64.exe','VergeWiFiGuard-Win64.zip','VergeWiFiGuard.exe','SHA256SUMS.txt'
foreach($f in $files){
 if($Build -eq 'candidate'){Copy-Item -LiteralPath "dist/$f" -Destination $dir}
 else{
  $n=$Build.Substring(4)
  Invoke-WebRequest -Uri "https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.$n/$f" -OutFile "$dir/$f" -TimeoutSec 45 -MaximumRetryCount 2
 }
}
if($Build -eq 'beta1' -and (Get-FileHash "$dir/SHA256SUMS.txt").Hash -ne '855DFC193CC3215843DCDB034CA37B1A789EA024565C867A5896932A6C663AD8'){throw 'Unexpected v1 manifest'}
if($Build -eq 'beta2' -and (Get-FileHash "$dir/SHA256SUMS.txt").Hash -ne $env:EXPECTED_MANIFEST){throw 'Unexpected Beta 2 manifest'}
foreach($f in $files[0..2]){
 $sum=(Get-FileHash "$dir/$f").Hash
 if((Get-Content "$dir/SHA256SUMS.txt") -notcontains "$sum  $f"){throw 'Checksum mismatch'}
 Write-Host "$sum $f"
}
if($Layout -eq 'ascii' -and $Build -ne 'beta1'){
 Invoke-WebRequest -Uri "https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.1/VergeWiFiGuard-Setup-x64.exe" -OutFile "$dir/previous.exe" -TimeoutSec 45 -MaximumRetryCount 2
 if((Get-FileHash "$dir/previous.exe").Hash -ne '50C52A3811AACAC0435443D3435F09D189A9C0E2FFD6A2E1C2B9B37CCFCDC4EF'){throw 'Unexpected upgrade fixture'}
}
Expand-Archive "$dir/VergeWiFiGuard-Win64.zip" "$dir/portable"
if((Get-FileHash "$dir/portable/VergeWiFiGuard.exe").Hash -ne (Get-FileHash "$dir/VergeWiFiGuard.exe").Hash){throw 'Unexpected portable executable'}
. ./Build.ps1 -DefinitionsOnly
Invoke-Compiler /target:exe /out:dist\DesktopSmoke.exe "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" tests\DesktopSmoke.cs
& .\dist\DesktopSmoke.exe $Build $dir $Layout
if($LASTEXITCODE){throw "Desktop test failed: $Build"}
