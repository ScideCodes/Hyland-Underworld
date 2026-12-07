# Build from source

For playing the mod, use the [installer](INSTALLATION.md).

## Requirements

- Windows 64-bit and the .NET 10 SDK for the installer; the mod targets .NET 6.
- Schedule I **0.4.7f12, IL2CPP**, with MelonLoader **0.7.3** and S1API Forked **3.2.4** installed.
- Launch the game once so MelonLoader generates its IL2CPP reference assemblies, then close it.

Game and framework assemblies are referenced from your local installation. They are not supplied as source dependencies in this repository.

## Mod

Run from the repository root, replacing the example game folder if needed:

```powershell
dotnet build src/HylandUnderworld -c Release -p:DeployToGame=false '-p:GameDir=D:\SteamLibrary\steamapps\common\Schedule I'
```

Output: `src/HylandUnderworld/bin/Release/net6.0/HylandUnderworld.dll`.

The project defaults to deploying the built DLL to the selected game's `Mods` folder. Keep `DeployToGame=false` for builds that should leave the installation alone. Never replace a DLL while the game is running.

## Offline tests

```powershell
dotnet run --project tools/CoopProtocolTests -c Release
dotnet run --project tools/DrugDoseChecks -c Release
```

The expected results are **8/8 protocol suites** and **9/9 dose checks**. These checks complement live testing; they do not simulate an entire campaign.

## Installer and packages

Close Schedule I first. The packaging script builds the mod without deploying it, then assembles the installer using your local game/framework files and installed .NET runtime. Network access is needed to restore any missing build dependencies.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer/make-installer.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Schedule I'
```

Output in `dist/`: standalone setup, lightweight Mod ZIP, full Installer ZIP and dependency manifest. The installer targets `net10.0-windows` and is published as a self-contained executable.

## Layout

| Location | Purpose |
| --- | --- |
| `src/HylandUnderworld/` | Story, world systems and shared lifecycle handling |
| `src/HylandUnderworld/Features/` | Street features, phone apps and guest transactions |
| `src/HylandUnderworld/Lab/` | Products, recipes, effects, demand and contacts |
| `src/HylandUnderworld/Net/` | Co-op transport and state synchronization |
| `installer/` | Native Windows setup and release packaging |
| `tools/CoopProtocolTests/` | Offline co-op protocol regression harness |
| `tools/DrugDoseChecks/` | Dose timing checks |
