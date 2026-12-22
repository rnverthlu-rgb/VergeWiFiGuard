param([switch]$Remove,[switch]$Configure)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:ProgramFiles 'VergeWiFiGuard'
$exe = Join-Path $root 'VergeWiFiGuard.exe'
$task = 'VergeWiFiGuard-Verge-v1'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (!(New-Object Security.Principal.WindowsPrincipal($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Right-click Install.cmd or Uninstall.cmd and choose Run as administrator.'
}
if (![Environment]::Is64BitProcess) { throw 'Use Windows x64 with 64-bit PowerShell.' }
function Remove-Guard {
    $job = Get-ScheduledTask -TaskName $task -TaskPath '\' -ErrorAction SilentlyContinue
    if ($job) {
        if ($job.Actions[0].Execute -ne $exe) {throw 'Unexpected task. Stopping safely.'}
        Stop-ScheduledTask -InputObject $job
        Unregister-ScheduledTask -InputObject $job -Confirm:$false
    }
    Start-Sleep -Seconds 1
    Get-Process -Name VergeWiFiGuard -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $exe} | Stop-Process -Force
    Get-NetFirewallRule -DisplayName $task -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    foreach ($file in 'VergeWiFiGuard.exe','guard.log','guard.log.old','networks.json') {
        $path = Join-Path $root $file
        if(Test-Path -LiteralPath $path){Remove-Item -LiteralPath $path -Force}
    }
    if ((Test-Path -LiteralPath $root) -and !(Get-ChildItem -LiteralPath $root -Force)) {Remove-Item -LiteralPath $root}
}
if ($Remove) {
    Remove-Guard
    Write-Host 'Removed. Check Windows Firewall if any errors appeared.'
    exit 0
}
function Get-PolicyText {
    Write-Host '1 = Block Clash on listed networks only'
    Write-Host '2 = Allow Clash on listed networks only'
    $choice = Read-Host 'Choose 1 or 2'
    if ($choice -notin '1','2') {throw 'Cancelled.'}
    $mode = if ($choice -eq '1') {'block'} else {'allow'}
    $names = @()
    while ($true) {
        $ssid = Read-Host 'Enter one exact Wi-Fi name (case sensitive), or press Enter to finish'
        if ($ssid.Length -eq 0) {break}
        if ([string]::IsNullOrWhiteSpace($ssid) -or [Text.Encoding]::UTF8.GetByteCount($ssid) -gt 32) {throw 'Invalid network name.'}
        $names += $ssid
    }
    if (!$names.Count) {throw 'No networks entered. Cancelled.'}
    Write-Host "Mode = $mode"
    foreach ($item in $names) {Write-Host "[$item]"}
    if ((Read-Host 'Type YES to confirm this list') -cne 'YES') {throw 'Cancelled.'}
    return (ConvertTo-Json -InputObject @{mode=$mode;networks=$names} -Compress)
}
$configPath = Join-Path $root 'networks.json'
$utf = New-Object System.Text.UTF8Encoding($false)
if ($Configure) {
    if (!(Test-Path -LiteralPath $configPath)) {throw 'Install first.'}
    $json = Get-PolicyText
    $tmp = Join-Path $root ([IO.Path]::GetRandomFileName())
    [IO.File]::WriteAllText($tmp,$json,$utf)
    [IO.File]::Replace($tmp,$configPath,($tmp+'.bak'))
    Remove-Item -LiteralPath ($tmp+'.bak')
    Write-Host 'Updated. Check Status.cmd after 10 seconds.'
    exit 0
}
if ((Test-Path -LiteralPath $root) -or (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue) -or (Get-NetFirewallRule -DisplayName $task -ErrorAction SilentlyContinue)) {
    throw 'Existing installation or name conflict. Check before reinstalling.'
}
if (Get-NetFirewallProfile -PolicyStore ActiveStore | Where-Object {$_.Enabled -ne 'True'}) {throw 'A firewall profile is off. Setup stopped.'}
$source = Join-Path $PSScriptRoot 'VergeWiFiGuard.exe'
if((Get-FileHash -LiteralPath $source).Hash -ne (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SHA256.txt') -Raw).Trim()){throw 'EXE checksum mismatch.'}
Add-Type -AssemblyName System.Windows.Forms
$dlg = New-Object System.Windows.Forms.OpenFileDialog
$dlg.Title = 'Select installed Clash Verge EXE (do not launch it)'
$dlg.Filter = 'Clash Verge|clash-verge.exe;clash verge.exe;clash-verge-rev.exe'
if($dlg.ShowDialog() -ne 'OK'){throw 'Cancelled. No changes.'}
$main = Get-Item -LiteralPath $dlg.FileName
if ($main.Name -notin 'clash-verge.exe','clash verge.exe','clash-verge-rev.exe'){throw 'Unsupported EXE.'}
$cores = @(Get-ChildItem -LiteralPath $main.DirectoryName -File -Recurse -Depth 3 | Where-Object {$_.Name -in 'verge-mihomo.exe','verge-mihomo-alpha.exe','verge-mihomo-beta.exe','verge-mihomo-meta.exe','verge-clash.exe'})
if (!$cores.Count){throw 'No supported Verge core found. No changes.'}
$files = @($main) + $cores
$files | ForEach-Object {Write-Host $_.FullName}
if ((Read-Host 'Confirm the paths and type YES to install') -cne 'YES'){throw 'Cancelled.'}
$json = Get-PolicyText
New-Item -Path $root -ItemType Directory | Out-Null
try {
    [IO.File]::WriteAllText($configPath,$json,$utf)
    Copy-Item -LiteralPath $source -Destination $exe
    if((Get-FileHash -LiteralPath $exe).Hash -ne (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SHA256.txt') -Raw).Trim()){throw 'Copy failed.'}
    foreach ($app in $files) {
        New-NetFirewallRule -DisplayName $task -Direction Outbound -Action Block -Program $app.FullName -Enabled True -Profile Any | Out-Null
    }
    $action = New-ScheduledTaskAction -Execute $exe -WorkingDirectory $root
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $identity.Name
    $principal = New-ScheduledTaskPrincipal -UserId $identity.Name -LogonType Interactive -RunLevel Highest
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $task -Action $action -Trigger $trigger -Principal $principal -Settings $settings | Out-Null
    Start-ScheduledTask -TaskName $task
    Start-Sleep -Seconds 6
    if ((Get-ScheduledTask -TaskName $task).State -ne 'Running'){throw 'Task failed to start.'}
    $log = Join-Path $root 'guard.log'
    if (!(Test-Path $log)){throw 'Missing startup log.'}
    Write-Host 'Task running. Check Status.cmd for network and firewall status.'
} catch {
    Write-Warning $_.Exception.Message
    Remove-Guard
    throw 'Installation failed. Check cleanup status.'
}
