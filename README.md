# Hyland Underworld

A crime-noir story and underworld expansion mod for **Schedule I** (`v0.4.7f12`, IL2CPP), built for MelonLoader `0.7.3` and S1API Forked `3.2.4`.

Hyland Underworld adds a six-act criminal storyline, an investigation heat system, dynamic side jobs, custom lab production, black-market contacts, police raids, and full co-op synchronization alongside the vanilla campaign without modifying existing save progression.

![Hyland Underworld Main Menu](docs/screens/main-menu-v1.jpg)

---

## Key Systems

### Six-Act Story Campaign (`Core.cs`, `Act1.cs` – `Act6.cs`)
- **Act 1 — Fresh Blood**: Fixer **Vince Marlow** makes contact once you finish *Getting Started*, reach *Hoodlum*, or pass Day 3. Choose to partner up for protection (for a cut) or operate independently.
- **Act 2 — The Rat**: Track down a regular customer leaking deals to law enforcement and decide whether to pay them off, intimidate them, or feed false leads.
- **Act 3 — Outsiders**: Rival crew **Los Cuervos** moves into Hyland Point with turf conflicts and protection rackets.
- **Act 4 — Task Force**: Escalating state task-force pressure with courthouse/precinct bribes, evidence interference, and arrest consequences.
- **Act 5 — War**: Three-way conflict between your crew, Los Cuervos, and the Benzies.
- **Act 6 — Endgame**: Multiple endings driven by persistent choices and Case File heat (*Kingpin*, *Clean Exit*, *Informant*, or *Prison*).

### Case File Heat & Raids (`CaseFile.cs`, `Raids.cs`)
- **Case File (0–100)** tracks law-enforcement investigation heat independently from the vanilla wanted bar.
- Crossed thresholds escalate world response: patrol intensity (`25+`), roadblock checkpoints (`50+`), raid warnings (`75+`), and endgame arrest risk (`100`).
- High heat triggers nightly raid rolls on high-value stash properties, seizing `40–70%` of stored product unless handled via tip-offs.

### 12 Seeded Side Jobs (`Jobs.cs`, `JobLines.cs`)
- Per-run seeded side jobs scheduled across Acts 2–6 (*The Chemist*, *Front Page*, *Stolen Goods*, *Copycat*, *Bad Debt*, *The Package*, *Skimming*, *The Witness*, *Hijack*, *Cartel Tax*, *The Rookie*, *Fight Night*).
- Dedicated waypoints, custom encounters, and branching outcomes that feed into Case File heat and lab unlocks.

### Expanded Lab & Plugs (`Lab/`, `Features/`)
- **10 custom substances** (*Molly*, *Black Tar*, *Blotter*, *Ketamine*, *Xanax*, *Oxy*, *Lean*, *Crack*, *DMT*, *PCP*) with custom recipes, station rules (`StationRules.cs`), packaged/unpackaged inventory art (`LabArt.cs`), and overdose/consumption effects.
- **Black-market contacts** (`PlugNpcs.cs`): **Dutch** (night wholesale), **Sable** (daytime stock & formula unlocks), and **Mouse** (noon burner dead-drops).
- **Phone & HUD systems**: Burner Phone, Mix Book app, Customer Favorites, Turf & Checkpoints, Mod Settings, and the case-file noir UI theme (`UiTheme.cs`).

### Co-op Support (`Net/`)
- Host drives authoritative story progression, world events, and case heat; connected clients receive synced state, quests, cash/transactions, plug deals, checkpoints, and raids (`StorySync.cs`, `CashSync.cs`, `FeatureSync.cs`, `JobsRaidsSync.cs`).

![Case File Story Screen](docs/screens/story-v2.jpg)

---

## Installation (Windows / Steam)

Download **`HylandUnderworld-Setup.exe`** from [GitHub Releases](https://github.com/ScideCodes/Hyland-Underworld/releases).

The setup wizard:
1. Auto-detects the **latest GitHub Release** and lets you **select older mod versions** when playing an older Schedule I build (with the bundled version available offline as a fallback).
2. Auto-detects your Steam `Schedule I` folder (`AppID 3164500`).
3. Shows the exact install plan and destination paths before writing any files:
   - **Step 1 — Core Runtime**: `MelonLoader 0.7.3` + bundled `.NET 6.0.36` runtime (`version.dll`, `MelonLoader\...`, `UserData\Loader.cfg` with `hostfxr_path_override`)
   - **Step 2 — Framework**: `S1API (Il2Cpp)` (`Plugins\S1APILoader.MelonLoader.dll`, `Mods\S1API.Il2Cpp.MelonLoader.dll`)
   - **Step 3 — Mod**: `HylandUnderworld.dll` (`Mods\HylandUnderworld.dll`, `UserData\HylandUnderworld.install.json`)
4. Leaves your vanilla save folder (`%LOCALAPPDATA%Low\TVGS\Schedule I\Saves`) untouched and supports clean uninstall.

> **Co-op requirement**: All players in a lobby must run the same mod version.

---

## Building From Source

### Prerequisites
- .NET SDK (`net6.0` target, tested with .NET 10 SDK)
- Steam copy of **Schedule I** (`v0.4.7f12`, IL2CPP) with MelonLoader `0.7.3` and `S1API.Il2Cpp.MelonLoader.dll` in `<GameDir>`

### Build the Mod DLL
```powershell
# Compile without copying into a game directory
dotnet build src/HylandUnderworld -c Release -p:DeployToGame=false

# Or point at a custom Schedule I directory and deploy to <GameDir>\Mods
dotnet build src/HylandUnderworld -c Release -p:GameDir="C:\Path\To\Schedule I" -p:DeployToGame=true
```

### Run Automated Checks
```powershell
dotnet run --project tools/CoopProtocolTests -c Release
dotnet run --project tools/DrugDoseChecks -c Release
```

### Build the Standalone `.exe` Setup & Release Payload
```powershell
powershell -ExecutionPolicy Bypass -File installer/make-installer.ps1
```
Outputs to `dist/`:
- `HylandUnderworld-Setup.exe` — self-contained installer wizard with version selector + offline fallback
- `HylandUnderworld-Payload-<version>.zip` — versioned dependency + mod payload archive for GitHub Releases

---

## Project Structure

```text
├── src/HylandUnderworld/        # Mod source (Core, Acts 1-6, Lab, Features, Net, UI, Assets)
├── installer/
│   ├── HylandUnderworld.Installer/  # WPF single-file Windows installer & version selector (.exe)
│   ├── make-installer.ps1       # Builds Release payload zip + standalone Setup.exe
│   └── install.ps1              # Legacy PowerShell installer script
├── tools/
│   ├── CoopProtocolTests/       # Co-op protocol & peer simulation test harness
│   ├── DrugDoseChecks/          # Substance dose timeline checks
│   └── AuditChecks/             # Static/audit verification helpers
└── docs/                        # Design spec, UI style guide, screens, verification reports
```

---

## Credits & Notice
- Built on **MelonLoader 0.7.3** and **S1API (Forked 3.2.4)**.
- Hyland Underworld is an unofficial fan mod for *Schedule I* (TVGS). Back up saves before modding or updating game versions.
