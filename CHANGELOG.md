# Changelog

## 2.0.0-beta.1

- Replaced console setup with bilingual Windows desktop onboarding, Wi-Fi lists, per-application selection, an activity view and a tray menu.
- Separated firewall changes from the desktop UI. Added per-rule identifiers, rule readback, explicit cleanup and permission-aware network detection.
- Added optional process actions gated by exact path, file hash, session and critical-process checks. Network-only is the default.
- Added a per-user installer, a portable archive, a hosted Windows workflow and offline tests.
- Unsigned beta. No claim of zero traffic. See the [guide](docs/UserGuide_EN.md) for recovery and limitations.

## Original trial

Go source and retired command-line tooling remain in [legacy/v1](legacy/v1). Do not use the archived deployment scripts with 2.x.
