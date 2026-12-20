@echo off
chcp 65001 >nul
schtasks /query /tn VergeWiFiGuard-Verge-v1
netsh advfirewall firewall show rule name=VergeWiFiGuard-Verge-v1
if exist "%ProgramFiles%\VergeWiFiGuard\guard.log" (type "%ProgramFiles%\VergeWiFiGuard\guard.log") else (echo No log found.)
pause
