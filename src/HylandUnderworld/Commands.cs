using System.Linq;
using System;
using System.Collections.Generic;
using S1API.Console;

namespace HylandUnderworld
{
    public sealed class HuStateCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_state";
        public override string CommandDescription => "Log Hyland Underworld story state.";
        public override string ExampleUsage => "hu_state";
        public override void ExecuteCommand(List<string> args)
        {
            try { Log.Msg(StoryState.Describe() + $" Act1Beat={Act1BeatSafe()}"); }
            catch (Exception e) { Log.Err("hu_state", e); }
        }
        private static int Act1BeatSafe() { try { return Act1.Beat; } catch { return -1; } }
    }

    public sealed class HuCaseCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_case";
        public override string CommandDescription => "Add n (can be negative) to the Case File.";
        public override string ExampleUsage => "hu_case 30";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count < 1 || !int.TryParse(args[0], out int n)) { Log.Msg("Usage: hu_case <n>"); return; }
                CaseFileSystem.Add(n, "console");
            }
            catch (Exception e) { Log.Err("hu_case", e); }
        }
    }

    public sealed class HuAct1Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_act1";
        public override string CommandDescription => "Force start Act 1 (Fresh Blood).";
        public override string ExampleUsage => "hu_act1";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                Act1.Start("console");
            }
            catch (Exception e) { Log.Err("hu_act1", e); }
        }
    }

    public sealed class HuSaveCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_save";
        public override string CommandDescription => "Request an immediate game save (for testing persistence).";
        public override string ExampleUsage => "hu_save";
        public override void ExecuteCommand(List<string> args)
        {
            try { Log.Msg($"Save requested: {S1API.Internal.Abstraction.Saveable.RequestGameSave(true)}"); }
            catch (Exception e) { Log.Err("hu_save", e); }
        }
    }

    public sealed class HuNextCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_next";
        public override string CommandDescription => "Force-complete the current Act 1 beat. At the offer: 'hu_next in' joins Vince, otherwise works alone.";
        public override string ExampleUsage => "hu_next [in]";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                Act1.ForceNext(args != null && args.Count > 0 && args[0].Equals("in", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception e) { Log.Err("hu_next", e); }
        }
    }

    public sealed class HuAct2Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_act2";
        public override string CommandDescription => "Force start Act 2 (The Rat).";
        public override string ExampleUsage => "hu_act2";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                Act2.Start("console");
            }
            catch (Exception e) { Log.Err("hu_act2", e); }
        }
    }

    public sealed class HuNext2Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_next2";
        public override string CommandDescription => "Advance Act 2's beat. Beat 2: 1 = accuse the real rat, 2/3 = decoy. Beat 3: 1 pay, 2 scare, 3 fake (again completes a scare).";
        public override string ExampleUsage => "hu_next2 [1|2|3]";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                int n = 1;
                if (args != null && args.Count > 0 && !int.TryParse(args[0], out n)) n = 1;
                Act2.ForceNext(n);
            }
            catch (Exception e) { Log.Err("hu_next2", e); }
        }
    }

    public sealed class HuEventCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_event";
        public override string CommandDescription => "Force a world event by name (Police crackdown, Supply shortage, Festival in town, Market crash) or 'none' to end it.";
        public override string ExampleUsage => "hu_event Police crackdown";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                string name = args == null ? "" : string.Join(" ", args).Trim();
                if (name.Length == 0) { Log.Msg("Usage: hu_event <name|none>. Active: " + (WorldEvents.Active ?? "")); return; }
                if (name.Equals("none", StringComparison.OrdinalIgnoreCase)) WorldEvents.End();
                else WorldEvents.Start(name);
            }
            catch (Exception e) { Log.Err("hu_event", e); }
        }
    }

    public sealed class HuDiagCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_diag";
        public override string CommandDescription => "Log NPC/customer counts and law intensity internals.";
        public override string ExampleUsage => "hu_diag";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                var all = S1API.Entities.NPC.All;
                int cust = 0, unl = 0, known = 0, custComp = 0;
                foreach (var n in all)
                {
                    try { if (n.IsCustomer) cust++; } catch { }
                    try { if (n.Customer != null) custComp++; } catch { }
                    try { if (n.Relationship.IsUnlocked) unl++; } catch { }
                    try { if (n.Relationship.IsKnown) known++; } catch { }
                }
                Log.Msg($"Diag: NPCs={all.Count} IsCustomer={cust} CustomerComp={custComp} Unlocked={unl} Known={known}");
                var samp = string.Join("; ", all.Take(8).Select(n => { try { return $"{n.FullName}/{n.GetType().Name}/cust={n.IsCustomer}/unl={n.Relationship?.IsUnlocked}"; } catch (Exception e) { return "err:" + e.GetType().Name; } }));
                Log.Msg("Diag sample: " + samp);
                Log.Msg($"Diag game: unlockedCustomers={GameNpcs.Customers(true).Count} lockedCustomers={GameNpcs.Customers(false).Count} registry={GameNpcs.Registry().Count}");
                var anyId = GameNpcs.Customers(true).Concat(GameNpcs.AllCustomers()).Select(c => c.ID).FirstOrDefault();
                string wrap; try { wrap = anyId == null ? "no id" : (S1API.Entities.NPC.Get(anyId) != null ? "OK" : "null"); } catch (Exception e) { wrap = "threw " + e.GetType().Name; }
                Log.Msg($"Diag S1API NPC.Get('{anyId}') = {wrap}");
                float before = S1API.Law.LawController.InternalIntensity; int ib = S1API.Law.LawController.Intensity;
                S1API.Law.LawController.ChangeIntensity(2f);
                Log.Msg($"Diag law: Intensity {ib}->{S1API.Law.LawController.Intensity} Internal {before}->{S1API.Law.LawController.InternalIntensity} Min={S1API.Law.LawController.MinIntensity} Max={S1API.Law.LawController.MaxIntensity}");
                S1API.Law.LawController.ChangeIntensity(-2f);
            }
            catch (Exception e) { Log.Err("hu_diag", e); }
        }
    }

    public sealed class HuDayCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_day";
        public override string CommandDescription => "Simulate a day pass through the mod's day handlers (not the game clock).";
        public override string ExampleUsage => "hu_day";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try { Core.OnDay(); }
            catch (Exception e) { Log.Err("hu_day", e); }
        }
    }

    public sealed class HuAct3Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_act3";
        public override string CommandDescription => "Force start Act 3 (Outsiders).";
        public override string ExampleUsage => "hu_act3";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try { if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; } Act3.Start("console"); }
            catch (Exception e) { Log.Err("hu_act3", e); }
        }
    }

    public sealed class HuNext3Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_next3";
        public override string CommandDescription => "Advance Act 3. Beat 2: 1 sabotage, 2 tribute. Beat 3 resolves the shakedown.";
        public override string ExampleUsage => "hu_next3 [1|2]";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                int n = 1;
                if (args != null && args.Count > 0 && !int.TryParse(args[0], out n)) n = 1;
                Act3.ForceNext(n);
            }
            catch (Exception e) { Log.Err("hu_next3", e); }
        }
    }
    public sealed class HuAct4Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_act4";
        public override string CommandDescription => "Force start Act 4 (Task Force).";
        public override string ExampleUsage => "hu_act4";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try { if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; } Act4.Start("console"); }
            catch (Exception e) { Log.Err("hu_act4", e); }
        }
    }

    public sealed class HuNext4Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_next4";
        public override string CommandDescription => "Advance Act 4. Beat 1: 1 bribe, 2 destroy evidence, 3 ride it out. Beat 2 resolves the raid check, beat 3 posts bail.";
        public override string ExampleUsage => "hu_next4 [1|2|3]";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                int n = 1;
                if (args != null && args.Count > 0 && !int.TryParse(args[0], out n)) n = 1;
                Act4.ForceNext(n);
            }
            catch (Exception e) { Log.Err("hu_next4", e); }
        }
    }

    public sealed class HuAct5Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_act5";
        public override string CommandDescription => "Force start Act 5 (War).";
        public override string ExampleUsage => "hu_act5";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try { if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; } Act5.Start("console"); }
            catch (Exception e) { Log.Err("hu_act5", e); }
        }
    }

    public sealed class HuNext5Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_next5";
        public override string CommandDescription => "Advance Act 5. Beat 1: 1 Benzies, 2 Cuervos, 3 both. Beat 2 resolves the war night.";
        public override string ExampleUsage => "hu_next5 [1|2|3]";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                int n = 1;
                if (args != null && args.Count > 0 && !int.TryParse(args[0], out n)) n = 1;
                Act5.ForceNext(n);
            }
            catch (Exception e) { Log.Err("hu_next5", e); }
        }
    }

    public sealed class HuAct6Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_act6";
        public override string CommandDescription => "Force start Act 6 (Endgame).";
        public override string ExampleUsage => "hu_act6";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try { if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; } Act6.Start("console"); }
            catch (Exception e) { Log.Err("hu_act6", e); }
        }
    }

    public sealed class HuNext6Command : BaseConsoleCommand
    {
        public override string CommandWord => "hu_next6";
        public override string CommandDescription => "Pick an ending: 1 Kingpin, 2 Clean Exit, 3 Informant, 4 Prison. Add 'force' to skip requirements.";
        public override string ExampleUsage => "hu_next6 [1|2|3|4] [force]";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                int n = 3;
                if (args != null && args.Count > 0 && !int.TryParse(args[0], out n)) n = 3;
                Act6.ForceNext(n, args != null && args.Count > 1 && args[1] == "force");
            }
            catch (Exception e) { Log.Err("hu_next6", e); }
        }
    }

    /// <summary>Test-only one-shot roll override: hu_roll win|lose forces the next stored roll, then clears.</summary>
    internal static class Roll
    {
        internal static bool? Forced;
        internal static bool Win(Random rng, double p)
        {
            if (Forced.HasValue) { bool f = Forced.Value; Forced = null; Log.Msg("Roll forced -> " + (f ? "win" : "lose")); return f; }
            return rng.NextDouble() < p;
        }
    }

    public sealed class HuRollCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_roll";
        public override string CommandDescription => "One-shot forced outcome for the next stored roll (A3 sabotage, A4 burn, A5 war): win|lose|clear.";
        public override string ExampleUsage => "hu_roll lose";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "";
            Roll.Forced = a == "win" ? true : a == "lose" ? false : (bool?)null;
            Log.Msg("hu_roll set: " + (Roll.Forced.HasValue ? (Roll.Forced.Value ? "win" : "lose") : "clear"));
        }
    }

    public sealed class HuCashCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_cash";
        public override string CommandDescription => "Add n (can be negative) to cash. 'hu_cash set 500' sets cash to exactly 500.";
        public override string ExampleUsage => "hu_cash set 500";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                float cur = S1API.Money.Money.GetCashBalance();
                if (args != null && args.Count == 2 && args[0] == "set" && float.TryParse(args[1], out var t)) S1API.Money.Money.ChangeCashBalance(t - cur, true, true);
                else if (args != null && args.Count == 1 && float.TryParse(args[0], out var d)) S1API.Money.Money.ChangeCashBalance(d, true, true);
                else { Log.Msg("Usage: hu_cash <n> | hu_cash set <n>"); return; }
                Log.Msg($"cash {cur} -> {S1API.Money.Money.GetCashBalance()}");
            }
            catch (Exception e) { Log.Err("hu_cash", e); }
        }
    }

    public sealed class HuHourCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_hour";
        public override string CommandDescription => "Advance game clock by n hours (default 1) via TimeManager; makes sure the hour handlers run.";
        public override string ExampleUsage => "hu_hour 2";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                int n = 1; if (args != null && args.Count > 0) int.TryParse(args[0], out n);
                for (int i = 0; i < n; i++)
                {
                    int t = S1API.GameTime.TimeManager.CurrentTime;
                    int next = (t / 100 + 1) % 24 * 100;
                    int before = Core.HourCalls;
                    S1API.GameTime.TimeManager.SetTime(next);
                    if (Core.HourCalls == before) Core.FireHour(); // SetTime does not raise OnHourPass
                    Log.Msg($"hu_hour: {t} -> {S1API.GameTime.TimeManager.CurrentTime} (game fired hour handlers: {Core.HourCalls != before})");
                }
            }
            catch (Exception e) { Log.Err("hu_hour", e); }
        }
    }
    public sealed class HuSeedCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_seed";
        public override string CommandDescription => "Force the run seed (before Act 1 it is used by the new run; afterwards it applies to every pick made from now on).";
        public override string ExampleUsage => "hu_seed 12345";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                if (args == null || args.Count < 1 || !int.TryParse(args[0], out int n)) { Log.Msg("Usage: hu_seed <n> [fresh]. Current seed " + Run.Seed); return; }
                if (args.Count > 1 && args[1] == "fresh")
                {
                    StoryState.RemovePrefix("V_");
                    Rivals.ResetRuntime(); Stashes.ResetRuntime();
                }
                Run.Set(n);
            }
            catch (Exception e) { Log.Err("hu_seed", e); }
        }
    }

    public sealed class HuVariantsCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_variants";
        public override string CommandDescription => "Log the run seed and every variant picked so far this run.";
        public override string ExampleUsage => "hu_variants";
        public override void ExecuteCommand(List<string> args)
        {
            try { Log.Msg("Variants: " + Variants.Describe()); }
            catch (Exception e) { Log.Err("hu_variants", e); }
        }
    }

    public sealed class HuDealCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_deal";
        public override string CommandDescription => "Count n (default 1) completed deals for the Act 1 / Act 3 'close N deals' goals.";
        public override string ExampleUsage => "hu_deal 3";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try { int n = 1; if (args != null && args.Count > 0) int.TryParse(args[0], out n); for (int i = 0; i < n; i++) DealHook.OnDeal(); }
            catch (Exception e) { Log.Err("hu_deal", e); }
        }
    }

    public sealed class HuSeventCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_sevent";
        public override string CommandDescription => "Fire a random-pool side event now by id (no arg lists the ids).";
        public override string ExampleUsage => "hu_sevent bribe [choiceIndex]";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count < 1) { Log.Msg("Side events: " + string.Join(", ", SideEvents.Ids)); return; }
                if (args.Count > 1 && int.TryParse(args[1], out int c)) SideEvents.Choose(args[0], c); else SideEvents.Fire(args[0]);
            }
            catch (Exception e) { Log.Err("hu_sevent", e); }
        }
    }

    public sealed class HuCoopCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_coop";
        public override string CommandDescription => "Co-op readiness diagnostics & local simulations: all | plug | texts | demand | targets | copbed | police | vince | actor_down";
        public override string ExampleUsage => "hu_coop all";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("Coop: world not loaded"); return; }
                string mode = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "all";
                if (mode == "all" || mode == "plug") PlugNpcs.SimulateGuestPlugPurchase("dutch", 0);
                if (mode == "all" || mode == "texts") StorySync.DebugVerifyCoopHandlers();
                if (mode == "all" || mode == "demand") LabDemand.DebugVerifyGuestDemand();
                if (mode == "all" || mode == "targets")
                {
                    var amb = Ambush.PickAmbushTarget("sim");
                    Log.Msg($"Coop: Ambush target={amb?.PlayerName ?? "local"} totalPlayers={System.Linq.Enumerable.Count(Places.Players())}");
                }
                if (mode == "copbed" || mode == "copbed_sleep")
                {
                    PoliceFix.DebugVerifySleepingCop(mode == "copbed_sleep");
                }
                else if (mode == "copbed_sleep_only")
                {
                    try { PoliceFix.DebugStartSleep(); }
                    catch (Exception e) { Log.Err("copbed_sleep_only", e); }
                }
                else if (mode == "copbed_done")
                {
                    PoliceFix.DebugCloseSleepAndVerify();
                }
                else if (mode == "copbed_place")
                {
                    PoliceFix.DebugPlaceKnockedCopNearPlayer();
                }
                else if (mode == "all")
                {
                    PoliceFix.DebugVerifySleepingCop(false);
                }
                if (mode == "all" || mode == "police") PoliceFix.DebugVerifyCrimeIsolation();
                if (mode == "all" || mode == "vince")
                {
                    VinceRoutine.Tick();
                    var v = Actors.Vince;
                    Log.Msg($"Vince: status phase={VinceRoutine.Phase} spot={VinceRoutine.SpotId} active={Actors.IsActive("vince")} pos={(v != null ? Actors.Fmt(v.Position) : "null")}");
                }
                if (mode == "tp_vince")
                {
                    VinceRoutine.Tick();
                    var v = Actors.Vince;
                    if (v != null && Actors.IsActive("vince"))
                    {
                        var vp = v.Position;
                        var ppos = vp + new UnityEngine.Vector3(0f, 0.2f, -6f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(ppos, out var hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) ppos = hit.position;
                        Places.Teleport(ppos);
                        var lp = Il2CppScheduleOne.PlayerScripts.Player.Local;
                        if (lp != null) lp.transform.LookAt(new UnityEngine.Vector3(vp.x, lp.transform.position.y, vp.z));
                        Log.Msg($"Vince: framed player at {Actors.Fmt(ppos)} looking at Vince {Actors.Fmt(vp)} (phase={VinceRoutine.Phase} spot={VinceRoutine.SpotId})");
                    }
                }
                if (mode == "quests")
                {
                    Act1Quest.NeedSync = true; Act2Quest.NeedSync = true; Act3Quest.NeedSync = true; Act4Quest.NeedSync = true; Act5Quest.NeedSync = true; Act6Quest.NeedSync = true;
                    Act1.ClientTick(true); Act2.ClientTick(true); Act3.ClientTick(true); Act4.ClientTick(true); Act5.ClientTick(true); Act6.ClientTick(true);
                    Act1.Poll(); Act2.Poll(); Act3.Poll(); Act4.Poll(); Act5.Poll(); Act6.Poll();
                    Log.Msg("Coop: forced quest client-tick & SyncEntries");
                }
                if (mode == "all" || mode == "actor_down")
                {
                    string step = StorySync.TalkSig();
                    StorySync.ProcessActorDown(99999UL, "role:crew1|" + Net.Enc(step), true);
                    StorySync.ProcessActorDown(99999UL, "role:crew1|" + Net.Enc(step), true); // verify dedup
                }
            }
            catch (Exception e) { Log.Err("hu_coop", e); }
        }
    }
}



