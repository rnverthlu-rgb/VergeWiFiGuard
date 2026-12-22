$ErrorActionPreference = 'Stop'
Push-Location "$PSScriptRoot\src"
try {
    go test ./...
    if ($LASTEXITCODE) {throw 'Tests failed'}
    go vet ./...
    if ($LASTEXITCODE) {throw 'Vet failed'}
    go build '-buildvcs=false' -trimpath -ldflags "-H windowsgui -s -w" -o ..\VergeWiFiGuard.exe .
    if ($LASTEXITCODE) {throw 'Build failed'}
    (Get-FileHash ..\VergeWiFiGuard.exe).Hash | Set-Content ..\SHA256.txt -Encoding ASCII
} finally { Pop-Location }
