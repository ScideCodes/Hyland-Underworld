using System;
using System.Collections.Generic;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using S1API.Console;
using S1API.Money;
using UnityEngine;
using GamePlayer = Il2CppScheduleOne.PlayerScripts.Player;
using EPursuitLevel = Il2CppScheduleOne.PlayerScripts.PlayerCrimeData.EPursuitLevel;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 5: Police checkpoint drug tests.
    /// Monitors Schedule I's CheckpointManager / RoadCheckpoints when enabled;
    /// if the player passes through under active DrugFx / DrugNeeds, police run a field swab test.
    /// Neutralizers (StimBuffer, CalmBuffer, GumTimer, hydration) improve pass odds.
    /// Failing inflicts fines, Case File gains, or active police pursuit.
    /// </summary>
    internal static class Checkpoints
    {
        private static float _nextCheck, _lastTestAt = -999f;
        private static readonly List<Action> Unhook = new();
        private static readonly HashSet<int> HookedCps = new HashSet<int>();

        internal static void ResetRuntime() { foreach(var detach in Unhook) { try { detach(); } catch { /* destroyed native checkpoint */ } } Unhook.Clear(); HookedCps.Clear(); _lastTestAt = -999f; _nextCheck = 0f; }

        internal static void Poll()
        {
            if (!Core.WorldLoaded || Time.realtimeSinceStartup < _nextCheck) return;
            _nextCheck = Time.realtimeSinceStartup + 1.0f;
            try
            {
                var mgr = NetworkSingleton<CheckpointManager>.Instance;
                if (mgr == null) return;
                var me = GamePlayer.Local;
                if (me == null || me.Health?.IsAlive == false) return;

                foreach (CheckpointManager.ECheckpointLocation loc in Enum.GetValues(typeof(CheckpointManager.ECheckpointLocation)))
                {
                    var cp = mgr.GetCheckpoint(loc);
                    if (cp == null) continue;
                    if (HookedCps.Add(cp.GetInstanceID()) && cp.onPlayerWalkThrough != null)
                    {
                        var ev = cp.onPlayerWalkThrough;
                        UnityEngine.Events.UnityAction<GamePlayer> callback = (UnityEngine.Events.UnityAction<GamePlayer>)(p => { if (p == GamePlayer.Local) TryRunTest(cp, loc.ToString()); });
                        ev.AddListener(callback); Unhook.Add(() => ev.RemoveListener(callback));
                    }

                    if (cp.ActivationState == RoadCheckpoint.ECheckpointState.Enabled)
                    {
                        float d = Vector3.Distance(me.transform.position, cp.transform.position);
                        if (d < 8.5f && Time.realtimeSinceStartup - _lastTestAt > 45f)
                            TryRunTest(cp, loc.ToString());
                    }
                }
            }
            catch { }
        }

        internal static string TryRunTest(RoadCheckpoint cp, string locName, string forcedOutcome = null)
        {
            float now = Time.realtimeSinceStartup;
            if (forcedOutcome == null && now - _lastTestAt < 35f) return "cooldown";
            _lastTestAt = now;

            string strongest = DrugFx.StrongestDrug();
            bool intoxicated = DrugFx.Active || DrugNeeds.BadTrip > 0.15f || DrugNeeds.KHole > 0.15f || DrugNeeds.OverdoseRisk > 0.15f;

            if (forcedOutcome == "clean" || (!intoxicated && forcedOutcome == null))
            {
                FeatureUtil.Notify("Checkpoint Clear", $"Drug swab clean at {locName}. Wave through.");
                Log.Msg($"Checkpoints: {locName} clean (sober)");
                return "clean";
            }

            // Neutralizers increase pass odds even while a mild high lingers
            float neutralizerBonus = (DrugNeeds.StimBuffer > 0f ? 0.25f : 0f)
                                   + (DrugNeeds.CalmBuffer > 0f ? 0.25f : 0f)
                                   + (DrugNeeds.GumTimer > 0f ? 0.18f : 0f)
                                   + (DrugNeeds.Hydration >= 75f ? 0.12f : 0f);
            float baseFail = Mathf.Clamp01(0.65f * ModSettings.DifficultyScale - neutralizerBonus);
            bool passed = forcedOutcome == "pass" || (forcedOutcome != "fail" && Variants.Rng("CP." + StoryState.GetInt("SE_Clock") + locName).NextDouble() > baseFail);

            if (passed)
            {
                FeatureUtil.Notify("Swab Passed", $"Neutralizers masked {strongest ?? "traces"} at {locName}.");
                Log.Msg($"Checkpoints: {locName} PASSED (drug={strongest}, bonus={neutralizerBonus:F2}, failP={baseFail:F2})");
                return "pass";
            }

            int fine = Mathf.RoundToInt(220f * ModSettings.DifficultyScale);
            float cash = 0f; try { cash = Money.GetCashBalance(); } catch { }
            int paid = Mathf.Min((int)cash, fine);
            if (paid > 0) try { Money.ChangeCashBalance(-paid); } catch { }
            int cfAdd = StoryState.CaseFile >= 60 ? 10 : 6;
            CaseFileSystem.Add(cfAdd, $"failed drug test at {locName}");

            bool arrest = forcedOutcome == "fail" || DrugNeeds.OverdoseRisk > 0.35f || StoryState.CaseFile >= 65;
            if (arrest)
            {
                try { GamePlayer.Local?.CrimeData?.SetPursuitLevel(EPursuitLevel.Arresting); } catch { }
                FeatureUtil.Notify("Drug Test Failed!", $"Failed swab ({strongest ?? "intoxicated"})! Arrest warrant triggered.");
            }
            else
            {
                try { GamePlayer.Local?.CrimeData?.SetPursuitLevel(EPursuitLevel.Investigating); } catch { }
                FeatureUtil.Notify("Drug Test Failed", $"Fine ${paid} & Case File +{cfAdd} at {locName}.");
            }
            Log.Msg($"Police: checkpoint {locName} FAILED role={(Net.IsHost ? "host" : "guest")} (drug={strongest}, fine=${paid}, cf+{cfAdd}, pursuit={(arrest ? "Arresting" : "Investigating")})");
            return arrest ? "fail_arrest" : "fail_fine";
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            var mgr = NetworkSingleton<CheckpointManager>.Instance;
            if (a == "enable" && mgr != null)
            {
                if (!Net.IsHost) { Log.Msg("Checkpoints: only the host can enable roadblocks"); return; }
                mgr.SetCheckpointEnabled(CheckpointManager.ECheckpointLocation.Western, true, 2);
                mgr.SetCheckpointEnabled(CheckpointManager.ECheckpointLocation.NorthResidential, true, 2);
                Log.Msg("Checkpoints: enabled Western & NorthResidential (2 officers)");
            }
            else if (a == "clear")
            {
                try { GamePlayer.Local?.CrimeData?.SetPursuitLevel(EPursuitLevel.None); } catch { }
            }
            else if (a == "test")
            {
                string mode = args.Count > 1 ? args[1].ToLowerInvariant() : null;
                string res = TryRunTest(mgr?.GetCheckpoint(CheckpointManager.ECheckpointLocation.Western), "WesternCheckpoint", mode);
                Log.Msg($"Checkpoints test result: {res}");
            }
            if (mgr != null)
            {
                int enabled = 0;
                foreach (CheckpointManager.ECheckpointLocation loc in Enum.GetValues(typeof(CheckpointManager.ECheckpointLocation)))
                    if (mgr.GetCheckpoint(loc)?.ActivationState == RoadCheckpoint.ECheckpointState.Enabled) enabled++;
                Log.Msg($"Checkpoints: {enabled}/4 active, hooked={HookedCps.Count}, drugActive={DrugFx.Active}");
            }
        }
    }

    public sealed class HuCheckpointCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_checkpoint";
        public override string CommandDescription => "Drug checkpoints: hu_checkpoint [status|enable|test [pass|fail|clean]]";
        public override string ExampleUsage => "hu_checkpoint test fail";
        public override void ExecuteCommand(List<string> args)
        {
            try { Checkpoints.Command(args); }
            catch (Exception e) { Log.Err("hu_checkpoint", e); }
        }
    }
}
