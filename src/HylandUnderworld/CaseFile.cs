using System;
using System.Collections.Generic;
using S1API.Entities;
using S1API.Law;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Case File 0-100: police investigation progress against the player.</summary>
    internal static class CaseFileSystem
    {
        private const int NoticeGain = 3, WantedGain = 5, DailyDecay = 2;
        private const int ThresholdPatrol = 25, ThresholdCheckpoints = 50;

        private static readonly List<Action> Unhook = new();
        private static readonly HashSet<string> Hooked = new HashSet<string>();
        private static float _lastNotice = -999f;
        private static bool _wasWanted;

        public static void ClearHooks() {
            foreach (var detach in Unhook) { try { detach(); } catch { /* Native object may already have been destroyed by scene unload. */ } }
            Unhook.Clear(); Hooked.Clear(); _wasWanted = false; _lastNotice = _lastPursuit = _lastNoticeAny = -999f;
        }

        public static void HookAllNpcs()
        {
            foreach (var npc in GameNpcs.Registry())
            {
                string key = npc.ID;
                if (!Hooked.Add(key)) continue;
                try
                {
                    var ev = npc.Awareness?.onNoticedDrugDealing;
                    if (ev == null) { Hooked.Remove(key); continue; }
                    UnityEngine.Events.UnityAction<Il2CppScheduleOne.PlayerScripts.Player> callback = (UnityEngine.Events.UnityAction<Il2CppScheduleOne.PlayerScripts.Player>)OnNoticedDealing;
                    ev.AddListener(callback); Unhook.Add(() => ev.RemoveListener(callback));
                }
                catch (Exception e) { Log.Err("hook npc", e); }
            }
        }

        private static void OnNoticedDealing(Il2CppScheduleOne.PlayerScripts.Player p)
        {
            try
            {
                if (p == null || (!p.IsLocalPlayer && !Net.IsHost)) return; // the host also counts guests (NPC awareness runs on the host)
                // The game raises this repeatedly while an NPC watches; throttle to keep it modest.
                float now = Time.realtimeSinceStartup;
                if (now - _lastNotice < 10f) return;
                _lastNotice = now;
                Log.Msg($"Police: noticed dealing player={p.PlayerName ?? "local"} isLocal={p.IsLocalPlayer} role={(Net.IsHost ? "host" : "guest")}");
                Add(NoticeGain, "NPC noticed dealing");
            }
            catch (Exception e) { Log.Err("OnNoticedDealing", e); }
        }

        // Polled ~1/s from Core.OnUpdate: +5 once when a pursuit begins.
        public static void PollWanted()
        {
            if (PoliceFix.IsSleepOrSummaryOpen()) return;
            var lvl = Player.Local?.CrimeData?.CurrentPursuitLevel ?? PursuitLevel.None;
            bool wanted = lvl != PursuitLevel.None;
            if (wanted && !_wasWanted)
            {
                Log.Msg($"Police: local pursuit started level={lvl} role={(Net.IsHost ? "host" : "guest")}");
                Add(WantedGain, $"pursuit started ({lvl})");
            }
            _wasWanted = wanted;
        }

        // Act 1 choice: working with Vince doubles the daily decay.
        public static void OnDay() => Add(-DailyDecay * (StoryState.WorkingWithVince ? 2 : 1), StoryState.WorkingWithVince ? "daily decay (Vince x2)" : "daily decay");

        private static float _lastPursuit = -999f, _lastNoticeAny = -999f;
        public static void Add(int delta, string reason)
        {
            if (Net.Coop && !Net.IsHost) { StorySync.SendCase(delta, reason); return; } // co-op guest: the host owns the Case File
            if (reason.Contains("noticed dealing"))
            {
                float t = Time.realtimeSinceStartup; // host and guest may both report one sighting
                if (t - _lastNoticeAny < 10f) return;
                _lastNoticeAny = t;
            }
            if (reason.Contains("pursuit started"))
            {
                // co-op: one police chase often hits both players; count it once
                float t = Time.realtimeSinceStartup;
                if (t - _lastPursuit < 60f) { Log.Msg($"Case File: {reason} ignored (same chase)"); return; }
                _lastPursuit = t;
            }
            int before = StoryState.CaseFile;
            StoryState.CaseFile = before + delta;
            int after = StoryState.CaseFile;
            if (after == before) return;
            Log.Msg($"Case File {before} -> {after} ({reason})");
            if (after > before) CheckThresholds(before, after);
        }

        // Upward crossings only; flags make each effect fire once per save.
        private static void CheckThresholds(int before, int after)
        {
            if (before < ThresholdPatrol && after >= ThresholdPatrol && !StoryState.GetFlag("Case25Fired"))
            {
                try { LawController.ChangeIntensity(1f); StoryState.SetFlag("Case25Fired", true); Log.Msg("Case File 25: patrol intensity +1"); }
                catch (Exception e) { Log.Err("threshold 25", e); }
            }
            if (before < ThresholdCheckpoints && after >= ThresholdCheckpoints && !StoryState.GetFlag("Case50Fired"))
            {
                try { CheckpointManager.EnableAllCheckpoints(2); StoryState.SetFlag("Case50Fired", true); Log.Msg("Case File 50: checkpoints enabled"); }
                catch (Exception e) { Log.Err("threshold 50", e); }
            }
        }
    }
}



