# Changelog

## 2.0.0-beta.2

- Fixed desktop shortcut creation for Unicode paths, verified targets after creation and preserved previous shortcuts on rollback.
- Relaunching restores the existing window. Added explicit exit, accessible navigation, small-window scaling and local diagnostic codes.
- Moved routine WLAN queries off the UI thread. Coalesced events and made stop and recovery waits asynchronous.
- Check all planned targets before permitting access. Reject incomplete rule records, recheck transitions and decline initial activation without a working event listener.
- Retain the last usable backup during profile recovery. Guard damaged profiles from ordinary edits.
- Exercise the downloadable installer, desktop shortcut, upgrade, portable app, UI and uninstaller on disposable Windows Server runners. Check real IPv4 TCP connections with a dedicated fixture.
- Unsigned pre-release. Windows 10/11 desktop hardware, Wi-Fi roaming, proxy interoperability and established connections still need verification.

## 2.0.0-beta.1

- Replaced console setup with bilingual Windows desktop onboarding, Wi-Fi lists, per-application selection, an activity view and a tray menu.
- Separated firewall changes from the desktop UI. Added per-rule identifiers, rule readback, explicit cleanup and permission-aware network detection.
- Added optional process actions gated by exact path, file hash, session and critical-process checks. Network-only is the default.
- Added a per-user installer, a portable archive, a hosted Windows workflow and offline tests.
- Unsigned beta. No claim of zero traffic. See the [guide](docs/UserGuide_EN.md) for recovery and limitations.

## Original trial

Go source and retired command-line tooling remain in [legacy/v1](legacy/v1). Do not use the archived deployment scripts with 2.x.
