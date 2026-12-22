param([switch]$Test,[switch]$AppOnly,[switch]$DefinitionsOnly)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$flags=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/warnaserror+','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",'/r:System.Xaml.dll','/win32icon:assets\Guard.ico','/resource:assets\Guard.png,Guard.png','/win32manifest:app\app.manifest')
function Invoke-Compiler {
 & "$fx\csc.exe" @flags @args
 if($LASTEXITCODE){throw 'Compilation failed'}
}
if($DefinitionsOnly){return}
New-Item -ItemType Directory -Path dist -Force | Out-Null
Invoke-Compiler /target:winexe /out:dist\VergeWiFiGuard.exe app\*.cs
if($AppOnly){return}
Invoke-Compiler /target:winexe /out:dist\VergeWiFiGuard-Setup-x64.exe '/resource:dist\VergeWiFiGuard.exe,App.bin' setup\*.cs
if($Test){
 Invoke-Compiler /target:exe /main:Verge.Checks /out:dist\Checks.exe app\*.cs tests\Checks.cs tests\Render.cs
 & .\dist\Checks.exe
 if($LASTEXITCODE){throw 'Test failure'}
}
Compress-Archive -Path dist\VergeWiFiGuard.exe,LICENSE,docs\UserGuide.md,docs\UserGuide_EN.md -DestinationPath dist\VergeWiFiGuard-Win64.zip -Force
Get-Item dist\VergeWiFiGuard-Setup-x64.exe,dist\VergeWiFiGuard-Win64.zip,dist\VergeWiFiGuard.exe | ForEach-Object { (Get-FileHash $_.FullName).Hash+'  '+$_.Name } | Set-Content dist\SHA256SUMS.txt -Encoding ascii
