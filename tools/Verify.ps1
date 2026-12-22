$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path dist\VergeWiFiGuard-Win64.zip))
try{
 $names=@('LICENSE','UserGuide.md','UserGuide_EN.md','VergeWiFiGuard.exe')
 if($zip.Entries.Count -ne 4 -or (Compare-Object $names ($zip.Entries.FullName))){throw 'Unexpected file list'}
 foreach($entry in $zip.Entries){
  $p=if($entry.Name -eq 'LICENSE'){'LICENSE'}elseif($entry.Name -like '*.exe'){'dist\VergeWiFiGuard.exe'}else{Join-Path docs $entry.Name}
  $s=$entry.Open()
  try{if((Get-FileHash -InputStream $s).Hash -ne (Get-FileHash $p).Hash){throw $p}}finally{$s.Dispose()}
 }
}finally{$zip.Dispose()}
$payload=[IO.File]::ReadAllBytes((Resolve-Path dist\VergeWiFiGuard.exe))
$setup=[IO.File]::ReadAllBytes((Resolve-Path dist\VergeWiFiGuard-Setup-x64.exe))
$lp=[Text.Encoding]::Latin1
if($lp.GetString($setup).IndexOf($lp.GetString($payload),[StringComparison]::Ordinal) -lt 0){throw 'Installer payload mismatch'}
foreach($name in 'VergeWiFiGuard.exe','VergeWiFiGuard-Setup-x64.exe'){
 $data=[IO.File]::ReadAllBytes((Resolve-Path "dist\$name"))
 $offset=[BitConverter]::ToInt32($data,60)
 if([BitConverter]::ToUInt16($data,$offset+4) -ne 0x8664){throw 'Architecture'}
 foreach($codec in @([Text.Encoding]::UTF8,[Text.Encoding]::Unicode)){
  if($codec.GetString($data) -match '(?i)[A-Z]:\\Users\\|[A-Z]:\\actions\\|\.pdb\b|gh[pousr]_[a-z0-9]{30}|github_pat_|BEGIN PRIVATE KEY'){throw 'Unexpected binary metadata'}
 }
}
Get-Content dist\SHA256SUMS.txt|ForEach-Object {
 $hash,$name=$_ -split '  ',2
 if((Get-FileHash -LiteralPath "dist\$name").Hash -ne $hash){throw $name}
}
Write-Host 'Verified x64, installer payload, ZIP allowlist and hashes.'
