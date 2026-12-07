# Changelog

## December 7, 2026 — 0.2.0 update

Mod build **7D6BB884** · Package **0.2.0-2026.12.07-0155-7D6BB884**.

### Installer

- Redesigned native Windows setup with a clean layout, custom icon and clear install progress.
- Included build selected immediately; installation works offline.
- Folder validation, activity log, repair and uninstall available in one window.
- Clear busy, completion and failure states.

### Fixes

- Corrected co-op rejoin/lobby cleanup and native NPC replication lifetime handling.
- Repaired duplicate ragdoll components and early or duplicate phone conversation handling.
- Corrected MDMA/Heroin mixing and discovery visuals.
- Hardened pause, sleep, loading, weather, voice initialization and destroyed-action cleanup.
- Retained the preceding verified guest contact and transaction repairs.

### Verification

Release builds have 0 warnings/errors. Offline checks pass 8/8 protocol suites and 9/9 dose tests. Final solo and two-client co-op logs are clean; reconnects and save restoration passed. See [testing scope](docs/TESTING.md) for coverage limits.

## December 6, 2026 — 0.2.0

Initial GitHub release with a six-act campaign, investigation and police systems, lab products, street features, phone apps, co-op synchronization and a standalone installer.
