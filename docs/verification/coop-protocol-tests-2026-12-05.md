# Multi-Peer Co-op Protocol Test Report (`CoopProtocolTests`)

**Date:** 2026-12-05  
**Harness:** `tools/CoopProtocolTests` + `tools/CoopProtocolTests/CoopPeerModule`

## Architecture & Real-Code Coverage

`CoopPeerModule.csproj` compiles the actual unmodified C# co-op and state modules directly from `src/HylandUnderworld/` (`<Compile Include="..." Link="..." />`):
- `Net/Net.cs`
- `Net/StorySync.cs`
- `Net/JobsRaidsSync.cs`
- `Net/CashSync.cs`
- `StoryState.cs`
- `Features/FeatureTransactions.cs`
- `Lab/PlugNpcs.cs`

`CoopProtocolTests` loads separate copies of `CoopPeerModule.dll` into independent collectible `.NET 6` `AssemblyLoadContext` instances (`Host`, `Guest1`, `Guest2`), ensuring completely isolated static state per peer (`Assert(!ReferenceEquals(host.LoadedAssembly, g1.LoadedAssembly))`). Messages route over a simulated `WireBus` matching Steam lobby broadcast semantics (echoing packets back to sender, optional multi-part fragment reversal, duplicate delivery, selective drops, raw packet spoofing, and unknown `HostId == 0` checks).

To run `Net` without modifying production Steam paths during live play, `src/HylandUnderworld/Net/Net.cs` exposes six nullable test-transport hooks (`TestCoop`, `TestIsHost`, `TestMe`, `TestHostId`, `TestSend`, `ReceiveTestWire`), all `null` in release runtime.

## Suite Results (8 / 8 Passed)

Command: `dotnet run --project tools\CoopProtocolTests\CoopProtocolTests.csproj`

1. **Suite 1 — `Net` Wire Transport**: Verified `Net.DebugVerify()`, >7 KB multi-byte UTF-8 (`💊🔥🧪` + CJK) payload chunking below `Chunk = 3000`, reversed multi-part delivery (`ReorderMultiPart = true`) + duplicate delivery (`DuplicateAll = true`), self-echo suppression (`from == Me`), invalid chunk header rejection, and >30 s partial message expiry.
2. **Suite 2 — `StorySync` Snapshots & Authority**: Verified `story.snap` replication, `StoryState` setter guards rejecting local guest mutations (`Act`, `CaseFile`, `SetFlag`, `SetInt`, `SetString`, `RemovePrefix`), `JobsRaidsSync.FromHost` rejection of non-host spoofers (`ignored host message`), and rejection while `HostId == 0`.
3. **Suite 3 — Phone Text Queue, Flush, & Late-Join Replay**: Verified guest texts queue in `PendingTexts` before `WorldLoaded` & `Actors.Ready` and deliver once via `FlushTexts()`; verified late-joining `Guest2` joining after 23 host texts triggers `story.hello`, receives the capped 20-text replay window (`seq 4..23`), and deduplicates overlap against live messages (`seq 24`) and repeated hellos.
4. **Suite 4 — Actors & Guest Knockouts (`story.actor_down`)**: Verified initial placement, short walks (`<= 15m` calling `SetDestination` without `Warp`), long teleports (`> 15m` warping to destination), multi-guest `story.actor_down` (`role:crew1`, `rat:rat_1`) host acceptance + duplicate suppression (`HostDownSeen`), and rejection of stale `TalkSig()` steps.
5. **Suite 5 — `JobsRaidsSync`**: Verified `jobs.view` -> `Talk.OptionsOf("contact")` on guests, invalid token rejection on `jobs.choose`, validated host callback execution, `jobs.finished` broadcast to all guests, and `raids.tip` -> `raids.answer` phone button execution validated by `RaidKey`.
6. **Suite 6 — `PlugNpcs` Multi-Guest Flow**: Verified evening Dutch menu sync (`plug_dutch`), two 5-unit buys + third buy rejected over the 12-unit daily cap without charging the guest, daytime Sable local insufficient-cash block (`$2500`), Sable formula purchase + unlock sync across Host & Guest 1, duplicate same-formula buy rejection for Guest 1 (`already_unlocked`), Mouse noon menu -> phone order -> `plug_mouse` dead drop pickup, guest-only cash/inventory billing (`host` cash unchanged), and host-only `CaseFileSystem` attribution.
7. **Suite 7 — `CashSync` & Deals**: Verified incremental guest cash reporting (`story.cash` `+250` -> Host `EarnedFromGuests`), `Cash.Suppress = true` ignoring non-deal cash spikes, and `story.deal` 3-second cooldown deduplication (`DealHook.LastHostDeal`).
8. **Suite 8 — `FeatureTransactions` Escrow & Replay Ledger**: Verified `FeatureTransactions.DebugVerify()`, `crew.hire:runner` / `crew.pay:runner` syncing without touching host cash, full-bag deferred settlement (`stash.loot` holding grants until `BagCapacitySlots` frees up), item quality preservation across `stash.hide` / `stash.take` (`Premium` x3), dropped `feat.result` retry deduplication via the host `FTX_` replay ledger (executing `PayBonus` once despite retry), seed/cash-cap (`>1000`) spoof rejection, and bounded `<= 64` `FTX_` entry retention per sender.

## Scope & Limits

- **Proven**: Real mod C# serialization, chunking, host authority checks, deduplication, escrow/refund math, full-bag deferral, plug stock/formula limits, and multi-guest state convergence across independent `AssemblyLoadContext`s.
- **Not Proven (requires two live game instances)**: Unity/FishNet object replication, real `Il2CppScheduleOne` Steam lobby timing/disconnects, client visuals/animations, and Sleep/Summary screens.

## Build & Installer Verification

- `dotnet build src\HylandUnderworld\HylandUnderworld.csproj -c Release`: `0 Warning(s)`, `0 Error(s)` (`195BBF57E2FEA1D652B615B1F38EFE2EAEE5E8793717392AE4577018B8D01B31`, matches `D:\SteamLibrary\steamapps\common\Schedule I\Mods\HylandUnderworld.dll`).
- `dotnet run --project tools\DrugDoseChecks\DrugDoseChecks.csproj`: `9/9 PASS`.
- `dotnet run --project tools\CoopProtocolTests\CoopProtocolTests.csproj`: `8 passed, 0 failed out of 8 suites`.
- Installer: `HylandUnderworld-Installer-2026.12.05-2330-195BBF57.zip` (92.9 MB, SHA-256 `FEF02176A9FE2F3587674D1E7E18C26D3787AFA3FD68C8AAA81BA83C9A9041F2`) in `dist/` and `%USERPROFILE%\Downloads`.

