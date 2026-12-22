# Verge Wi-Fi Guard 2.0.0-beta.2

Unsigned beta for Windows 10/11 x64 with .NET Framework 4.8. If Windows blocks the application, keep its security controls in place. Save work and have a separate connection available before enabling restrictions.

## Opening and recovery

Install to an empty local folder. If your desktop is managed, you can skip the shortcut and use the installed EXE. Relaunching restores the existing window. Use Exit Guard to quit. To recover damaged settings, use Settings → Previous. If there is no backup, preserve the original files before considering Reset. Local startup diagnostics use the error type and code in `%LOCALAPPDATA%\VergeWiFiGuard\Profile\events.log`. Windows can block the file before any log is written.

About → Check releases opens GitHub in your browser. Updates are manual. Compare `Get-FileHash` output against SHA256SUMS.txt for the same release. A checksum alone cannot establish publisher identity. Activation requires WLAN notifications. Starting the UI at sign-in does not by itself activate protection.

## Configuration

1. Run the per-user installer or unzip and start VergeWiFiGuard.exe. Both editions use local settings. Exit v2 from the tray before updating. Back up and uninstall the original v1 separately. Use Wi-Fi rules → Import to read a saved v1 networks.json. Review the list and select applications again. The installer leaves legacy firewall policy alone.
2. Choose a blocklist to restrict listed Wi-Fi names, or an allowlist to permit only listed connections. All connected Wi-Fi interfaces must pass. Unknown, transitioning, disconnected and Ethernet-only states request blocking in either mode. Other interfaces do not authorize Wi-Fi. The app cannot guarantee which interface carries traffic.
3. Enter exact case-sensitive UTF-8 names, including spaces, up to 32 bytes and 256 entries. The current connection may require Windows location consent. Unsupported encodings count as unknown.
4. Choose up to 32 local EXEs. Link each separate background core yourself. Review paths after updates. Never select OS components or security services. Network-only is the default. Optional window close or delayed forced termination can leave proxy or TUN settings behind or lose unsaved work. Do not assume every process can be closed.
5. Save without enabling, or approve the path list, same-account administrator elevation and confirmation. Outbound blocks for these paths affect all local users. Other programs relying on a managed proxy can lose connectivity. Rules are read back, not traffic-tested. The app does not edit routing, DNS or proxy settings.
6. A stable allowed connection must be observed for at least three seconds. Startup, roaming, sleep, crashes and pre-existing flows can cause gaps. A failed broker may leave the last rule state, including an allowed state. Do not rely on this beta when zero traffic is required.
7. Closing to the tray keeps the session alive. Deactivation and exit remove owned rules, allowing immediate reconnection. If a previous session left rules, review Settings → Recovery on a safe connection. Explicit recovery deactivates even strict mode. Conflicting objects are left untouched. Do not reset unrelated firewall rules. Review system proxy settings if apps cannot connect after closing a proxy.
8. Use Settings for local backups. Imported profiles reset to network-only. Backups contain paths and SSIDs. Do not share them. Exit via the tray before uninstalling in Windows Settings. Choose whether to keep personal data. A temporary maintenance copy may remain in the Windows temporary directory. Portable users should deactivate, disable sign-in launch and exit before removing the folder.
