# Hyland Underworld (private MelonLoader mod, Schedule I v0.4.7f12 IL2CPP)

Story expansion. Implemented: core systems, Case File, Vince Marlow contact, Act 1 "Fresh Blood", debug commands.

## Build
    dotnet build src\HylandUnderworld -c Release
The csproj post-build step copies `HylandUnderworld.dll` to `D:\SteamLibrary\steamapps\common\Schedule I\Mods`
(skip with `-p:DeployToGame=false`). Needs S1API Forked 3.2.4 in `Mods\` + its loader in `Plugins\`.

## Files
Core.cs (entry, hooks, 1s poll) | StoryState.cs (Saveable) | CaseFile.cs | VinceNpc.cs | Act1.cs | Commands.cs

## Console commands (F1 console)
- `hu_state` log act, case file, flags, ints
- `hu_case <n>` add n (negative ok)
- `hu_act1` force start Act 1
- `hu_next [in]` force-complete current beat; at the offer `in` = work with Vince, else alone
Output goes to MelonLoader log (`[HU]` prefix).

## Behaviour
- Case File: +3 per NPC `OnNoticedDrugDealing` (10s throttle), +5 per new pursuit, -2 daily. Crossing 25 up: LawController intensity +1 once; 50 up: all checkpoints (2 officers) once. Flags `Case25Fired`/`Case50Fired` saved.
- Act 1 triggers hourly: "Getting Started" entries all complete OR rank >= Hoodlum OR day >= 3. Beats: earn $1,000 (cumulative gains) -> Case File < 30 for 2 consecutive days -> Vince offer (I'm in: -10 Case File, flag WorkingWithVince, 10% cut applied in later acts / I work alone: +500 XP). Rewards per beat. Ends with Act = 2.

## Unverified (never run in game)
- StoryState being auto-instantiated by S1API and saved via [SaveableField]. `hu_state` shows `PersistentInstance=True/False`; False means data is in memory only.
- VinceNpc (non-physical custom NPC) registering and showing as a phone conversation.
- Quest reload after save/load; `OnHour` recreates the quest if the save says it should exist but none was restored (could duplicate if S1API restores it late).
- Console command auto-registration (inherits BaseConsoleCommand, no manual call).
- "Getting Started" completion check via QuestWrapper entries; Case File 25/50 effect scales (intensity +1 of 0-10).
- Pending offer buttons are re-bound in `VinceNpc.OnResponseLoaded` by label.

## Shortcuts
- `Contact.Get()` falls back to texting from UncleNelson if VinceNpc is not found (`// shortcut:` in VinceNpc.cs).
- Entry progress shown by editing entry titles; whether the UI refreshes live is unchecked.
- 10% Vince cut is only a flag; nothing consumes it yet.
