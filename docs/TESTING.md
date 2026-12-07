# Testing scope

Current mod build: **7D6BB884**, packaged December 7, 2026. Target game: **Schedule I 0.4.7f12, IL2CPP**.

This page describes observed checks. It is not a guarantee that every feature or every mod combination works throughout a complete campaign.

## Latest verification

| Check | Result |
| --- | --- |
| Mod Release build | 0 warnings, 0 errors |
| Co-op protocol regression harness | 8/8 suites passed |
| Dose timing checks | 9/9 passed |
| Final solo run | Complete MelonLoader and Unity logs contained 0 errors or exception events |
| Final two-client co-op run | Both clients' complete MelonLoader and Unity logs contained 0 errors or exception events |
| Reconnect and unload | Cold join, two rejoins in the same game processes, and separate guest/host returns to menu passed |
| Save preservation | All 276 baseline file hashes and write times matched after restoration |
| Installer Release build | 0 warnings, 0 errors |
| Installer engine | Install, repair and uninstall passed in a disposable fixture; save, mod-state and unrelated-mod sentinels remained intact |
| Installer UI | Five native offscreen renders inspected: ready, progress, success, error and invalid folder |
| Release integrity | Embedded installer DLL, Mod ZIP and manifest matched the verified mod DLL |

## Repaired flows

- Co-op rejoin handling and lobby cleanup.
- Native ragdoll rebuilds and duplicate physics components.
- Custom NPC network-parent lifetime and replication.
- Early phone messages and duplicate conversations.
- MDMA/Heroin mixing and discovery visuals.
- Pause, sleep, loading, weather and voice-database lifecycle handling.
- A destroyed native ATM action exposed during regression testing.

Live checks used native game commands, game logs and inspected native captures on a host PC and a separate guest VM. The final clean runs are recorded locally as **solo19** and **co-op20**. Earlier runs supplied detailed mixing, sleep and actor evidence; those individual flows were not all repeated in the final run.

## Remaining coverage limits

- A complete uninterrupted campaign from a new save through an ending was not verified.
- Full manual mixing initiated by the guest was not verified.
- Audible output inside the guest VM was not verified; populated native voice databases were checked.
- The installer UI was rendered and its shared installation engine tested; a manual screen-reader walkthrough was not performed.
- Other game versions and arbitrary third-party mod combinations were not verified.

If you encounter a reproducible problem, [open an issue](https://github.com/ScideCodes/Hyland-Underworld/issues/new/choose) with the game version, mod build, solo/co-op role and relevant log excerpt.
