using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne.GameTime;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.Vision;
using UnityEngine;
using UnityEngine.AI;

namespace HylandUnderworld
{
    /// <summary>
    /// Items 6 & 7:
    /// - Relocates knocked-out / reviving police officers inside or near player homes/beds to the police station before revival.
    /// - Blocks pursuit escalation & arrests while sleep / daily summary XP screen is active.
    /// - Isolates police ?/! & crime mutations in co-op so guests never alter remote players' crime state or trigger host law changes.
    /// </summary>
    internal static class PoliceFix
    {
        private static readonly HarmonyLib.Harmony Harmony = new HarmonyLib.Harmony("HylandUnderworld.PoliceFix");
        private static readonly Dictionary<int, float> IgnoredUntil = new Dictionary<int, float>();
        private static readonly Dictionary<string, float> SpottedThrottle = new Dictionary<string, float>();
        private static readonly Dictionary<string, PlayerCrimeData.EPursuitLevel> LastLevel = new Dictionary<string, PlayerCrimeData.EPursuitLevel>();
        private static bool _patched;

        internal static void Init()
        {
            if (_patched) return;
            _patched = true;
            try
            {
                Harmony.Patch(
                    typeof(NPCHealth).GetMethod(nameof(NPCHealth.Revive), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreNpcRevive)));
                Harmony.Patch(
                    typeof(SleepController).GetMethod(nameof(SleepController.StartSleep), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreStartSleep)));
                Harmony.Patch(
                    typeof(DailySummary).GetMethod(nameof(DailySummary.SleepEnd), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreDailySummarySleepEnd)));

                Harmony.Patch(
                    typeof(PlayerCrimeData).GetMethod(nameof(PlayerCrimeData.SetPursuitLevel), new[] { typeof(PlayerCrimeData.EPursuitLevel) }),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreSetPursuitLevel)));
                Harmony.Patch(
                    typeof(PlayerCrimeData).GetMethod(nameof(PlayerCrimeData.Escalate), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreEscalate)));
                Harmony.Patch(
                    typeof(PlayerCrimeData).GetMethod(nameof(PlayerCrimeData.AddCrime), new[] { typeof(Crime), typeof(int) }),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreAddCrime)));

                Harmony.Patch(
                    typeof(PursuitBehaviour).GetMethod(nameof(PursuitBehaviour.UpdateArrest), new[] { typeof(float) }),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreUpdateArrest)));
                Harmony.Patch(
                    typeof(Player).GetMethod(nameof(Player.Arrest_Server), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreArrestServer)));

                Harmony.Patch(
                    typeof(PoliceOfficer).GetMethod(nameof(PoliceOfficer.ProcessVisionEvent), new[] { typeof(VisionEventReceipt) }),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreProcessVision)));
                Harmony.Patch(
                    typeof(PoliceOfficer).GetMethod(nameof(PoliceOfficer.BeginFootPursuit_Networked), new[] { typeof(string), typeof(bool) }),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreBeginFootPursuit)));
                Harmony.Patch(
                    typeof(PoliceOfficer).GetMethod(nameof(PoliceOfficer.BeginBodySearch_Networked), new[] { typeof(string) }),
                    prefix: new HarmonyMethod(typeof(PoliceFix), nameof(PreBeginBodySearch)));

                Log.Msg("Police: Harmony safety patches installed");
            }
            catch (Exception e) { Log.Err("PoliceFix.Init", e); }
        }

        internal static void ResetRuntime()
        {
            IgnoredUntil.Clear();
            SpottedThrottle.Clear();
            LastLevel.Clear();
        }

        internal static bool IsSleepOrSummaryOpen()
        {
            try
            {
                var sc = SleepController.Instance;
                if (sc != null && (sc.IsSleepInProgress || sc.CurrentPhase != SleepController.EPhase.None)) return true;
                var ds = DailySummary.Instance;
                if (ds != null && ds.IsInProgress) return true;
                var ru = UnityEngine.Object.FindObjectOfType<RankUpCanvas>();
                if (ru != null && ru.IsInProgress) return true;
                foreach (var p in Places.Players())
                    if (p != null && p.IsSleeping) return true;
            }
            catch { }
            return false;
        }

        internal static Vector3 StationPos(Vector3 near)
        {
            try
            {
                var st = PoliceStation.GetClosestPoliceStation(near);
                if (st == null && PoliceStation.PoliceStations != null && PoliceStation.PoliceStations.Count > 0)
                    st = PoliceStation.PoliceStations[0];
                if (st != null)
                {
                    Vector3 raw = st.SpawnPoint != null ? st.SpawnPoint.position : st.transform.position;
                    if (NavMesh.SamplePosition(raw, out var hit, 6f, NavMesh.AllAreas)) return hit.position;
                    return raw;
                }
            }
            catch { }
            var fb = Places.Find("l_police")?.Pos ?? new Vector3(15.85f, 1.92f, 27.76f);
            return NavMesh.SamplePosition(fb, out var hit2, 6f, NavMesh.AllAreas) ? hit2.position : fb;
        }

        // Arrest protection belongs to the sleeping player. One sleeping co-op peer must not make awake peers immune.
        private static bool Protects(Player player)
        {
            if (player == null) return false;
            if (player.IsSleeping || player.IsReadyToSleep) return true;
            if (!player.IsLocalPlayer) return false;
            var sleep = SleepController.Instance;
            if (sleep != null && (sleep.IsSleepInProgress || sleep.CurrentPhase != SleepController.EPhase.None)) return true;
            if (DailySummary.Instance?.IsInProgress == true) return true;
            return UnityEngine.Object.FindObjectOfType<RankUpCanvas>()?.IsInProgress == true;
        }

        private static bool IsNearHomeOrPlayer(Vector3 pos, bool sleeping, out string reason)
        {
            reason = null;
            try
            {
                var props = Property.OwnedProperties;
                if (props != null)
                {
                    foreach (var prop in props)
                    {
                        if (prop == null) continue;
                        bool inside = false;
                        try { inside = prop.DoBoundsContainPoint(pos); } catch { }
                        float dist = Vector3.Distance(pos, prop.transform.position);
                        if (inside || dist <= 24f) { reason = $"property:{prop.PropertyName} ({dist:0.1}m)"; return true; }
                    }
                }
                foreach (var p in Places.Players())
                {
                    if (p == null) continue;
                    if (!sleeping && !p.IsSleeping && !p.IsReadyToSleep) continue;
                    float d = Vector3.Distance(pos, p.transform.position);
                    if (d <= 24f) { reason = $"sleeping-player:{p.PlayerName} ({d:0.1}m)"; return true; }
                }
            }
            catch { }
            return false;
        }

        private static void RelocateOfficer(PoliceOfficer off, string context)
        {
            if (off == null) return;
            try
            {
                Vector3 fromPos = off.transform.position;
                Vector3 st = StationPos(fromPos);
                if (Vector3.Distance(fromPos, st) < 1f && IgnoredUntil.ContainsKey(off.GetInstanceID())) return;
                try { off.PursuitBehaviour?.ResetArrestProgress(); } catch { }
                try { off.PursuitBehaviour?.EndCombat(); } catch { }
                try { off.SetIgnorePlayers(true); } catch { }
                IgnoredUntil[off.GetInstanceID()] = Time.realtimeSinceStartup + 8f;
                try { off.Movement?.Stop(); } catch { }
                try { off.Movement?.Warp(st); } catch { }
                off.transform.position = st;
                Log.Msg($"Police: moved revived officer {GameNpcs.FullName(off)} from {Actors.Fmt(fromPos)} to station {Actors.Fmt(st)} ({context})");
            }
            catch (Exception e) { Log.Err("PoliceFix.RelocateOfficer", e); }
        }

        internal static void RelocateDownOfficers(string context)
        {
            if (!Core.WorldLoaded || !Net.IsHost) return;
            try
            {
                var officers = PoliceOfficer.Officers;
                if (officers == null) return;
                bool sleep = IsSleepOrSummaryOpen();
                foreach (var off in officers.ToArray())
                {
                    if (off == null || off.Health == null) continue;
                    bool down = off.Health.IsKnockedOut || off.Health.IsDead;
                    if (!down) continue;
                    if (IsNearHomeOrPlayer(off.transform.position, sleep, out var why) || sleep)
                        RelocateOfficer(off, $"{context}:{why ?? "sleep"}");
                }
            }
            catch (Exception e) { Log.Err("PoliceFix.RelocateDownOfficers", e); }
        }

        internal static void Poll()
        {
            if (!Core.WorldLoaded || !Net.IsHost) return;
            try
            {
                if (IsSleepOrSummaryOpen()) RelocateDownOfficers("sleep-poll");
                if (IgnoredUntil.Count == 0 || IsSleepOrSummaryOpen()) return;
                float now = Time.realtimeSinceStartup;
                var done = new List<int>();
                var officers = PoliceOfficer.Officers;
                foreach (var kv in IgnoredUntil)
                {
                    if (now < kv.Value) continue;
                    done.Add(kv.Key);
                    if (officers == null) continue;
                    foreach (var off in officers)
                    {
                        if (off != null && off.GetInstanceID() == kv.Key)
                        {
                            try { off.SetIgnorePlayers(false); } catch { }
                            break;
                        }
                    }
                }
                foreach (int id in done) IgnoredUntil.Remove(id);
            }
            catch { }
        }

        // ---------- Harmony hooks ----------
        private static void PreNpcRevive(NPCHealth __instance)
        {
            if (!Core.WorldLoaded || !Net.IsHost || __instance == null) return;
            var off = __instance._npc?.TryCast<PoliceOfficer>();
            if (off == null) return;
            bool sleep = IsSleepOrSummaryOpen();
            if (sleep || IsNearHomeOrPlayer(off.transform.position, true, out var why))
                RelocateOfficer(off, sleep ? "pre-revive-sleep" : $"pre-revive-near-home");
        }

        private static void PreStartSleep() => RelocateDownOfficers("start-sleep");
        private static void PreDailySummarySleepEnd() => RelocateDownOfficers("daily-summary-end");

        private static bool PreSetPursuitLevel(PlayerCrimeData __instance, PlayerCrimeData.EPursuitLevel level)
        {
            var p = __instance?.Player;
            string pname = p?.PlayerName ?? p?.PlayerCode ?? "unknown";
            bool isLocal = p?.IsLocalPlayer ?? true;
            if (Net.Coop && !Net.IsHost && p != null && !isLocal)
            {
                Log.Msg($"Police: guest blocked SetPursuitLevel({level}) on remote player {pname}");
                return false;
            }
            if (level != PlayerCrimeData.EPursuitLevel.None && Protects(p))
            {
                Log.Msg($"Police: blocked SetPursuitLevel({level}) for {pname} during sleep/summary");
                return false;
            }
            string key = p?.PlayerCode ?? pname;
            if (!LastLevel.TryGetValue(key, out var prev) || prev != level)
            {
                LastLevel[key] = level;
                Log.Msg($"Police: crime pursuit changed player={pname} isLocal={isLocal} role={(Net.IsHost ? "host" : "guest")} {prev} -> {level}");
            }
            return true;
        }

        private static bool PreEscalate(PlayerCrimeData __instance)
        {
            if (Protects(__instance?.Player))
            {
                Log.Msg($"Police: blocked Escalate for {__instance?.Player?.PlayerName ?? "player"} during sleep/summary");
                return false;
            }
            if (Net.Coop && !Net.IsHost && __instance?.Player != null && !__instance.Player.IsLocalPlayer)
            {
                Log.Msg($"Police: guest blocked Escalate on remote player {__instance.Player.PlayerName}");
                return false;
            }
            return true;
        }

        private static bool PreAddCrime(PlayerCrimeData __instance, Crime crime, int quantity)
        {
            var p = __instance?.Player;
            if (Net.Coop && !Net.IsHost && p != null && !p.IsLocalPlayer)
            {
                Log.Msg($"Police: guest blocked AddCrime on remote player {p.PlayerName}");
                return false;
            }
            if (Protects(p))
            {
                Log.Msg($"Police: blocked AddCrime({crime?.CrimeName}) during sleep/summary");
                return false;
            }
            Log.Msg($"Police: crime added player={p?.PlayerName ?? "unknown"} isLocal={p?.IsLocalPlayer ?? true} role={(Net.IsHost ? "host" : "guest")} crime={crime?.CrimeName ?? "?"} x{quantity}");
            return true;
        }

        private static bool PreUpdateArrest(PursuitBehaviour __instance)
        {
            if (!Protects(__instance?.TargetPlayer)) return true;
            try { __instance?.ResetArrestProgress(); } catch { }
            return false;
        }

        private static bool PreArrestServer(Player __instance)
        {
            if (!Protects(__instance)) return true;
            Log.Msg($"Police: blocked Arrest_Server on {__instance?.PlayerName ?? "player"} during sleep/summary");
            return false;
        }

        private static bool PreProcessVision(PoliceOfficer __instance, VisionEventReceipt __0)
        {
            if (__instance == null) return true;
            if (Protects(__0?.Target?.GetComponent<Player>())) return false;
            if (!__instance.gameObject.activeInHierarchy || (__instance.Health != null && (__instance.Health.IsKnockedOut || __instance.Health.IsDead)))
                return false;
            return true;
        }

        private static bool PreBeginFootPursuit(PoliceOfficer __instance, string playerCode, bool includeColleagues)
        {
            if (__instance == null) return true;
            if (Protects(Places.Players().FirstOrDefault(p => p.PlayerCode == playerCode)) || (__instance.Health != null && (__instance.Health.IsKnockedOut || __instance.Health.IsDead)))
            {
                Log.Msg($"Police: suppressed BeginFootPursuit on KO/sleep officer {GameNpcs.FullName(__instance)} (target={playerCode})");
                return false;
            }
            if (Net.Coop && !Net.IsHost)
            {
                var localCode = Player.Local?.PlayerCode;
                if (!string.IsNullOrEmpty(localCode) && playerCode != localCode)
                {
                    Log.Msg($"Police: guest skipped remote BeginFootPursuit target={playerCode}");
                    return false;
                }
            }
            LogSpotted("foot-pursuit", GameNpcs.FullName(__instance), playerCode, includeColleagues);
            return true;
        }

        private static bool PreBeginBodySearch(PoliceOfficer __instance, string playerCode)
        {
            if (__instance == null) return true;
            if (Protects(Places.Players().FirstOrDefault(p => p.PlayerCode == playerCode)) || (__instance.Health != null && (__instance.Health.IsKnockedOut || __instance.Health.IsDead)))
            {
                Log.Msg($"Police: suppressed BeginBodySearch on KO/sleep officer {GameNpcs.FullName(__instance)} (target={playerCode})");
                return false;
            }
            LogSpotted("body-search", GameNpcs.FullName(__instance), playerCode, false);
            return true;
        }

        private static void LogSpotted(string kind, string officerName, string playerCode, bool includeColleagues)
        {
            string k = $"{kind}:{playerCode}";
            float now = Time.realtimeSinceStartup;
            if (SpottedThrottle.TryGetValue(k, out var t) && now < t) return;
            SpottedThrottle[k] = now + 3f;
            Log.Msg($"Police: {kind} officer={officerName} target={playerCode} colleagues={includeColleagues} role={(Net.IsHost ? "host" : "guest")}");
        }

        // ---------- Solo verification helpers ----------
        internal static Vector3 DebugPlaceKnockedCopNearPlayer()
        {
            var off = PoliceOfficer.Officers?.ToArray()?.FirstOrDefault(o => o != null);
            if (off == null) { Log.Warn("Police: no PoliceOfficer available in scene"); return Vector3.zero; }
            var pp = Places.PlayerPos();
            var fwd = Player.Local != null ? Player.Local.transform.forward : Vector3.forward;
            Vector3 near = pp + fwd * 4.5f;
            if (NavMesh.SamplePosition(near, out var hit, 6f, NavMesh.AllAreas)) near = hit.position;
            off.gameObject.SetActive(true);
            try { off.Movement?.Warp(near); } catch { }
            off.transform.position = near;
            try { off.Health?.KnockOut(); } catch { }
            Log.Msg($"Police: test placed knocked-out officer {GameNpcs.FullName(off)} at {Actors.Fmt(off.transform.position)} (player={Actors.Fmt(pp)}, KO={off.Health?.IsKnockedOut})");
            return off.transform.position;
        }

        internal static void DebugVerifySleepingCop(bool triggerRealSleep = false)
        {
            Vector3 placed = DebugPlaceKnockedCopNearPlayer();
            if (placed == Vector3.zero) return;
            if (triggerRealSleep)
            {
                try
                {
                    Log.Msg("Police: triggering SleepController.StartSleep() with KO officer beside player/home");
                    DebugStartSleep();
                }
                catch (Exception e) { Log.Err("DebugVerifySleepingCop.StartSleep", e); }
                return;
            }
            RelocateDownOfficers("verify-sleep-relocate");
            var st = StationPos(placed);
            var nearOfficers = PoliceOfficer.Officers?.ToArray()?.Count(o => o != null && Vector3.Distance(o.transform.position, Places.PlayerPos()) < 10f) ?? 0;
            Log.Msg($"Police: verify sleeping-cop relocation placed={Actors.Fmt(placed)} station={Actors.Fmt(st)} officersWithin10mOfPlayer={nearOfficers}");
        }

        internal static void DebugStartSleep()
        {
            var menu = SleepMenu.Instance;
            if (menu == null) throw new InvalidOperationException("Native sleep menu unavailable");
            if (!menu.IsMenuOpen) menu.OpenMenu();
            menu.SleepButtonPressed();
        }

        internal static void DebugCloseSleepAndVerify()
        {
            try
            {
                var ds = DailySummary.Instance;
                bool dsOpen = ds != null && ds.IsInProgress;
                if (dsOpen) ds.Close();
                var ru = UnityEngine.Object.FindObjectOfType<RankUpCanvas>();
                bool ruOpen = ru != null && ru.IsInProgress;
                if (ruOpen) ru.EndEvent();
                var reg = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.UI.RegionUnlockedCanvas>();
                bool regOpen = reg != null && reg.IsInProgress;
                if (regOpen) reg.EndEvent();
                var sc = SleepController.Instance;
                var pp = Places.PlayerPos();
                int near = PoliceOfficer.Officers?.ToArray()?.Count(o => o != null && Vector3.Distance(o.transform.position, pp) < 15f) ?? 0;
                var lvl = Player.Local?.CrimeData?.CurrentPursuitLevel ?? PlayerCrimeData.EPursuitLevel.None;
                bool arrested = Player.Local?.IsArrested ?? false;
                Log.Msg($"Police: post-sleep check dailySummaryWasOpen={dsOpen} rankUpWasOpen={ruOpen} regionUnlockedWasOpen={regOpen} sleepInProgress={sc?.IsSleepInProgress} nearOfficers15m={near} pursuit={lvl} arrested={arrested}");
            }
            catch (Exception e) { Log.Err("PoliceFix.DebugCloseSleepAndVerify", e); }
        }

        internal static void DebugVerifyCrimeIsolation()
        {
            var local = Player.Local;
            if (local == null || local.CrimeData == null) return;
            var prev = local.CrimeData.CurrentPursuitLevel;
            local.CrimeData.SetPursuitLevel(PlayerCrimeData.EPursuitLevel.Investigating);
            local.CrimeData.SetPursuitLevel(PlayerCrimeData.EPursuitLevel.None);
            Log.Msg($"Police: crime isolation check complete (prev={prev}, restored={local.CrimeData.CurrentPursuitLevel}, role={(Net.IsHost ? "host" : "guest")})");
        }
    }
}
