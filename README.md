# Hyland Underworld

Crime-noir story expansion mod for **Schedule I** (`v0.4.7f12`, IL2CPP), built on **MelonLoader 0.7.3** and **S1API Forked 3.2.4**.

![Hyland Underworld Main Menu](docs/screens/main-menu-v1.jpg)

## Features

- **Six-Act Campaign**: Original storyline alongside the vanilla game with fixer Vince Marlow, rival crew Los Cuervos, and four endings (*Kingpin*, *Clean Exit*, *Informant*, *Prison*).
- **Case File Heat & Raids**: Separate 0–100 investigation meter escalating police patrols, checkpoints, and stash raids.
- **12 Seeded Side Jobs**: Replayable contracts across Acts 2–6 with custom encounters, waypoints, and branching outcomes.
- **Expanded Lab & Plugs**: 10 new substances with dedicated machines, custom icons, overdose effects, and black-market contacts (Dutch, Sable, Mouse).
- **Noir UI & Phone Apps**: Redesigned menus, HUD widgets, Burner Phone, Mix Recipe Book, Turf Map, Price Calculator, and Case File tracker.
- **Co-op Synchronization**: Host-driven story, quests, cash, deals, and raids synced across lobby clients.

![Case File Story Screen](docs/screens/story-v2.jpg)

## Installation

1. Download **`HylandUnderworld-Setup.exe`** from [GitHub Releases](https://github.com/ScideCodes/Hyland-Underworld/releases).
2. Run it, verify your `Schedule I` folder, and click **Install**.

The installer bundles MelonLoader `0.7.3` (`.NET 6.0.36`), S1API (`Il2Cpp`), and Hyland Underworld, auto-fetches the latest release, lets you pick older versions for older game builds, leaves your saves untouched, and includes clean uninstall.

> **Co-op**: Every player in the lobby must install the same mod version.

## Building From Source

```powershell
# Build mod DLL (-p:DeployToGame=true copies to <GameDir>\Mods)
dotnet build src/HylandUnderworld -c Release -p:DeployToGame=false

# Run offline tests
dotnet run --project tools/CoopProtocolTests -c Release
dotnet run --project tools/DrugDoseChecks -c Release

# Build standalone Setup.exe and payload archive into dist\
powershell -ExecutionPolicy Bypass -File installer/make-installer.ps1
```
