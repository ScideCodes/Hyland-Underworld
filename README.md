# Hyland Underworld

A crime-noir expansion for **Schedule I**. Build your operation through a six-act story, new lab products, rival crews and a growing police investigation — solo or with friends.

**[Download installer](https://github.com/ScideCodes/Hyland-Underworld/releases/latest/download/HylandUnderworld-Setup.exe)** · [Release notes](https://github.com/ScideCodes/Hyland-Underworld/releases/latest) · [Report a problem](https://github.com/ScideCodes/Hyland-Underworld/issues/new/choose)

![Hyland Underworld main menu](docs/screens/main-menu-v1.jpg)

## Install

1. Close Schedule I and download **HylandUnderworld-Setup.exe** above.
2. Open setup, check the folder containing `Schedule I.exe`, and select **Install / repair**.
3. When setup finishes, launch Schedule I through Steam.

The included build works offline. Setup includes the mod, MelonLoader, its local .NET runtime and S1API. You can check for updates or uninstall from the same window. Installation and removal preserve your saved games.

<img src="docs/screens/installer.png" alt="Hyland Underworld setup with game-folder detection, included components and a single Install / repair action" width="760">

**Playing co-op?** Install the **same build on every player's PC**. Compare the build identifier in setup; the current build is `7D6BB884`. Create a lobby, let your friends join, then load the host's save.

## What's included

| Area | Features |
| --- | --- |
| Story | Six acts, fixer Vince Marlow, rival crews and four endings |
| Police | Case File investigation meter, patrols, raids and drug checkpoints |
| Lab | Ten additional substances, machines, mixing recipes, effects and black-market contacts |
| Street life | Side jobs, rival dealers, turf control, snitches, hidden stashes, raves and hired crew |
| Phone & HUD | Recipe book, price calculator, turf map, customer notes, map pins and mod settings |
| Co-op | Host-controlled story and world state, synchronized quests and guest transactions |

## Compatibility

| Component | Current release |
| --- | --- |
| Platform | Windows 64-bit · Steam |
| Schedule I | **0.4.7f12 · IL2CPP** |
| MelonLoader | 0.7.3 |
| S1API Forked | 3.2.4 |
| Local .NET runtime | 6.0.36 |

Use the game version listed above. Other game versions and third-party mod combinations have not been verified. Keep a backup before adding mods to an existing playthrough.

## Testing & support

The December 7 build passed targeted solo and two-client co-op checks, including reconnects, save reloads and the repaired error flows. Protocol tests pass **8/8 suites** and dose checks **9/9**. A complete uninterrupted campaign has not been verified; see [testing scope](docs/TESTING.md) for the exact limits.

For installation help, repair and removal, read the [player guide](docs/INSTALLATION.md). To report a bug, [open an issue](https://github.com/ScideCodes/Hyland-Underworld/issues/new/choose) with your game version, mod build and steps to reproduce it.

## Development

[Build from source](docs/BUILDING.md) · [Recent changes](CHANGELOG.md) · [Installer source](installer/HylandUnderworld.Installer)

Hyland Underworld is an unofficial community mod and is not affiliated with the developers of Schedule I.
