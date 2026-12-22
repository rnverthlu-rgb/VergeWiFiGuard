<p align="center"><img src="assets/Guard.png" width="90" alt="Verge Wi-Fi Guard"></p>
<h1 align="center">Verge Wi-Fi Guard</h1>
<p align="center">Choose which Windows apps can go online on each Wi-Fi network.</p>
<p align="center">
<a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases"><img alt="2.0.0 beta 2" src="https://img.shields.io/badge/2.0.0-beta.2-175FC3"></a>
<img alt="Windows x64" src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-1764CD">
<a href="LICENSE"><img alt="MIT" src="https://img.shields.io/badge/license-MIT-098567"></a>
<a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/workflows/windows.yml"><img alt="Build" src="https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/workflows/windows.yml/badge.svg"></a>
</p>
<p align="center"><a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.2/VergeWiFiGuard-Setup-x64.exe"><strong>Download Windows x64 installer</strong></a>　·　<a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases">Releases</a>　·　<a href="README.md">简体中文</a></p>

[Portable ZIP](https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.2/VergeWiFiGuard-Win64.zip)  ·  [Checksums](https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.2/SHA256SUMS.txt)  ·  [Windows checks](https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/runs/51001119878)  ·  [Download and install test](https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/runs/51001520391)

> **Unsigned beta.** Windows may refuse to launch these files. Leave security protections enabled. Read the [guide](docs/UserGuide_EN.md) and [limitations](SECURITY.md) before enabling rules.

![WPF overview with fictional sample data](docs/screens/overview.png)

## Quick start

1. Install per user or extract the portable ZIP. Windows 10/11 x64 with .NET Framework 4.8 is required. Do not run v1 and v2 together.
2. Select exact Wi-Fi names, then choose application EXEs. Link background cores individually. Clash Verge, Verge Rev, Clash for Windows, Mihomo and v2rayN can be selected by path. Individual products have not all been tested.
3. Review the impact before approving UAC and the rule list. No rules are activated by setup. Managed apps can be restricted on all accounts. Use the same administrator account for elevation.

| Mode | Listed Wi-Fi | Unlisted Wi-Fi | Unknown or offline |
|---|---|---|---|
| Blocklist | Block | Allow | Block |
| Strict allowlist | Allow | Block | Block |

All connected Wi-Fi adapters must pass. Names are case-sensitive. Choose network-only, request normal exit, or optional delayed force quit. Tray controls, local history, profile backups and system/light/dark themes are included.

![Real network editor in dark mode with sample data](docs/screens/networks.png)

## Questions and recovery

**Missing window?** Relaunch Beta 2 to restore the existing window. Choose Exit Guard in the sidebar to quit. Beta 2 fixes a desktop shortcut failure on some Unicode paths in Beta 1. Exit 2.x before updating it in place.

**How does it work?** Native Wi-Fi events and periodic reads drive an elevated Windows Firewall component. The desktop stays unelevated. The UI reports rule readback. A disposable Windows Server 2022 runner exercised new IPv4 TCP connections with a dedicated test program. Consumer Windows 10/11, non-admin accounts, wireless roaming and actual proxy traffic still need validation. Crashes, stale flows and transitions can leave a gap or a stale block. This is not a VPN or a zero-traffic guarantee.

**Why is my network unknown?** Windows may require location permission. Ethernet alone is not Wi-Fi. Verify the connection and permissions. If a proxy is blocked, other software may lose access.

**How do I uninstall?** Exit from the tray. Use Settings → Recovery for owned rules, then Windows Installed apps. Recovery is explicit and can reconnect software immediately. The portable build also requires elevation for firewall operations. See [privacy](PRIVACY.md).

## Development

Run `./Build.ps1 -Test` and `./tools/Verify.ps1` from PowerShell 7 on Windows with the .NET Framework 4.8 compiler. The images above are rendered from the running WPF controls in an offline fixture. No credentials or live networks are used.

[Changes](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE)
