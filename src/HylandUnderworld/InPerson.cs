using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Entities;
using S1API.Entities.Equippables;
using UnityEngine;
using GNpc = Il2CppScheduleOne.NPCs.NPC;

namespace HylandUnderworld
{
    /// <summary>The physical story NPCs: Vince, 3 crew, 2 Benzies, 1 detective. Bodies exist all the time (S1API creates them per class); they are parked (inactive) until an act needs them.</summary>
    internal static class Actors
    {
        internal static readonly Vector3 Holding = new Vector3(0f, 1f, 0f);
        internal static readonly string[] Roles = { "vince", "crew1", "crew2", "crew3", "ben1", "ben2", "det", "stranger", "contact", "plug_dutch", "plug_sable", "plug_mouse", "rival_0", "rival_1", "rival_2", "hire_lookout", "hire_runner", "hire_chemist" };
        private static readonly Dictionary<string, Vector3> Home = new Dictionary<string, Vector3>();
        private static readonly HashSet<string> Hostile = new HashSet<string>(); // roles that attack the player on sight
        private static readonly HashSet<string> CreatedBodies = new HashSet<string>();
        private static float _lastBodyAt;
        private static bool _restored;
        private static float _worldAt;

        internal static NPC Get(string role)
        {
            try
            {
                switch (role)
                {
                    case "vince": return NPC.Get<VinceNpc>();
                    case "crew1": return NPC.Get<HuCrew1>();
                    case "crew2": return NPC.Get<HuCrew2>();
                    case "crew3": return NPC.Get<HuCrew3>();
                    case "ben1": return NPC.Get<HuBenzie1>();
                    case "ben2": return NPC.Get<HuBenzie2>();
                    case "det": return NPC.Get<HuDetective>();
                    case "stranger": return NPC.Get<HuStranger>();
                    case "contact": return NPC.Get<HuContact>();
                    case "plug_dutch": return NPC.Get<HuPlugDutch>();
                    case "plug_sable": return NPC.Get<HuPlugSable>();
                    case "plug_mouse": return NPC.Get<HuPlugMouse>();
                    case "rival_0": return NPC.Get<HuRival1>();
                    case "rival_1": return NPC.Get<HuRival2>();
                    case "rival_2": return NPC.Get<HuRival3>();
                    case "hire_lookout": return NPC.Get<HuCrewLookout>();
                    case "hire_runner": return NPC.Get<HuCrewRunner>();
                    case "hire_chemist": return NPC.Get<HuCrewChemist>();
                }
            }
            catch (Exception e) { Log.Err("Actors.Get " + role, e); }
            return null;
        }

        internal static NPC Vince => Get("vince");
        internal static bool Ready { get { try { var v = Vince; return v != null && v.gameObject != null; } catch { return false; } } }

        internal static void OnBodyCreated(NPC n)
        {
            try
            {
                CreatedBodies.Add(n.ID);
                _lastBodyAt = Time.realtimeSinceStartup;
                Log.Msg($"body created: {n.ID} physical={n.IsPhysical} pos={n.Position}");
            }
            catch (Exception e) { Log.Err("OnBodyCreated", e); }
        }

        internal static bool Restored => _restored;
        internal static void ResetRuntime() { _restored = false; _worldAt = 0f; CreatedBodies.Clear(); _lastBodyAt = 0f; _refreshAt = -1f; Hostile.Clear(); Engaged.Clear(); Home.Clear(); Talk.Reset(); GameChoice.Reset(); }
        internal static void OnWorldLoaded() { _worldAt = Time.realtimeSinceStartup; }

        // ---------- placement ----------
        internal static bool Place(string role, Vector3 pos, bool hostile = false, Vector3? look = null)
        {
            var n = Get(role);
            if (n == null) { Log.Warn("Place: no body for " + role); return false; }
            try
            {
                n.gameObject.SetActive(true);
                n.gameObject.GetComponent<GNpc>()?.SetVisible(true, false);
                RestoreLook(n);
                pos = FreeSpot(role, pos);
                n.Movement.Warp(pos);
                if (look.HasValue) n.Movement.FacePoint(look.Value);
                Home[role] = pos;
                if (hostile) Hostile.Add(role); else Hostile.Remove(role);
                Log.Msg($"placed {role} '{n.FullName}' at {Fmt(pos)} -> now {Fmt(n.Position)}");
                StorySync.ActorChanged(role); // co-op host: tell the guests (no-op solo / on a guest)
                return true;
            }
            catch (Exception e) { Log.Err("Place " + role, e); return false; }
        }

        /// <summary>Warp snaps to the NavMesh, so two actors aimed a few metres apart on a narrow lot could land on the same point
        /// (Act 5 crew and Benzie stood inside each other). Snap first, then step around until no other placed actor is within 1.5 m.</summary>
        private static Vector3 FreeSpot(string role, Vector3 pos)
        {
            Vector3 Snap(Vector3 p) { try { return UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : p; } catch { return p; } }
            bool Taken(Vector3 p)
            {
                foreach (var kv in Home) { if (kv.Key == role) continue; var o = Get(kv.Key); if (o != null && o.gameObject.activeSelf && Vector3.Distance(o.Position, p) < 1.5f) return true; }
                return false;
            }
            var s = Snap(pos);
            if (!Taken(s)) return s;
            for (int ring = 1; ring <= 3; ring++)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    var c = Snap(pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (2f * ring));
                    if (!Taken(c)) { Log.Msg($"placed {role}: spot taken, moved to {Fmt(c)}"); return c; }
                }
            return s;
        }

        private static readonly System.Reflection.MethodInfo RestoreAppearance =
            typeof(NPC).GetMethod("RestoreRuntimeAvatarAppearance", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>The detective sometimes came back from parking with only the naked base layer (underwear); S1API's private restore re-applies the built look.</summary>
        internal static void RestoreLook(NPC n)
        {
            try { if (RestoreAppearance != null) RestoreAppearance.Invoke(n, null); else Log.Warn("RestoreRuntimeAvatarAppearance not found"); }
            catch (Exception e) { Log.Err("RestoreLook " + n.ID, e); }
        }

        internal static void Park(string role)
        {
            var n = Get(role);
            if (n == null) return;
            try
            {
                if (n.IsKnockedOut || n.IsDead) { try { n.Revive(); } catch { } }
                n.Movement.Stop();
                n.Movement.Warp(Holding);
                // Keep spawned NetworkBehaviours alive for late-join replication.
                n.gameObject.SetActive(true);
                n.gameObject.GetComponent<GNpc>()?.SetVisible(false, false);
                Home.Remove(role); Hostile.Remove(role); Engaged.Remove(role);
                Log.Msg($"parked {role}");
                StorySync.ActorChanged(role);
            }
            catch (Exception e) { Log.Err("Park " + role, e); }
        }

        internal static void ParkAll(params string[] roles) { foreach (var r in roles) Park(r); }
        internal static bool IsActive(string role) { var n = Get(role); try { return n != null && Home.ContainsKey(role); } catch { return false; } }
        internal static bool IsDown(string role) { var n = Get(role); try { return n == null || n.IsKnockedOut || n.IsDead; } catch { return true; } }
        internal static bool AllDown(params string[] roles) => roles.All(IsDown);
        internal static string Fmt(Vector3 v) => $"({v.x:0.0},{v.y:0.0},{v.z:0.0})";

        internal static void Rename(string role, string first, string last)
        {
            var n = Get(role);
            if (n == null) return;
            try { n.FirstName = first; n.LastName = last; } catch (Exception e) { Log.Err("Rename " + role, e); }
        }

        /// <summary>NPC melee weapons the game actually has (AvatarMeleeWeapon): Avatar/Equippables/Hammer and /Pipe exist but are props
        /// (Pipe is the meth pipe), so arming with them failed. Old saves may hold "hammer"/"pipe" picks: they map to the broken bottle.</summary>
        internal static string Weapon(string w) => w switch
        {
            "knife" => EquippablePath.Knife.ResourcePath,
            "baton" => EquippablePath.Baton.ResourcePath,
            _ => "Avatar/Equippables/BrokenBottle",
        };

        internal static void Arm(string role, string weapon)
        {
            var n = Get(role);
            if (n == null) return;
            try { n.CombatBehaviour.SetCurrentWeapon(weapon); }
            catch (Exception) { try { n.CombatBehaviour.SetCurrentWeapon(EquippablePath.Baton.ResourcePath); Log.Warn($"Arm {role}: weapon path failed, using baton"); } catch (Exception e2) { Log.Err("Arm " + role, e2); } }
        }

        internal static void Attack(string role, string targetRole)
        {
            var n = Get(role); var t = Get(targetRole);
            if (n == null || t == null) return;
            try { n.CombatBehaviour.SetAndAttackTarget(t); } catch (Exception e) { Log.Err($"Attack {role}->{targetRole}", e); }
        }

        internal static void AttackPlayer(string role)
        {
            var n = Get(role);
            if (n == null) return;
            try { n.CombatBehaviour.SetAndAttackTarget(NearestPlayer(n.Position)); } catch (Exception e) { Log.Err("AttackPlayer " + role, e); }
        }

        internal static void AttackPlayerTarget(string role, Il2CppScheduleOne.PlayerScripts.Player p)
        {
            var n = Get(role);
            if (n == null) return;
            try { n.CombatBehaviour.SetAndAttackTarget(WrapPlayer(p)); } catch (Exception e) { Log.Err("AttackPlayerTarget " + role, e); }
        }

        /// <summary>Solo: the local player. Co-op: whichever player is closest (S1API's Player wrapper has an internal ctor).</summary>
        internal static S1API.Entities.Player NearestPlayer(Vector3 from)
        {
            if (!Net.Coop) return S1API.Entities.Player.Local;
            Il2CppScheduleOne.PlayerScripts.Player best = null; float bd = float.MaxValue;
            foreach (var p in Places.Players()) { float d = Vector3.Distance(p.transform.position, from); if (d < bd) { bd = d; best = p; } }
            return WrapPlayer(best);
        }

        internal static S1API.Entities.Player WrapPlayer(Il2CppScheduleOne.PlayerScripts.Player p)
        {
            if (p == null || p == Il2CppScheduleOne.PlayerScripts.Player.Local) return S1API.Entities.Player.Local;
            try
            {
                return (S1API.Entities.Player)Activator.CreateInstance(typeof(S1API.Entities.Player),
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, null, new object[] { p }, null);
            }
            catch (Exception e) { Log.Err("WrapPlayer", e); return S1API.Entities.Player.Local; }
        }

        // ---------- 1s poll: restore after load, hostile guards engage on sight ----------
        private static readonly HashSet<string> Engaged = new HashSet<string>();

        internal static void Poll()
        {
            if (!Core.WorldLoaded) return;
            try
            {
                bool guest = !Net.IsHost; // co-op guest: placement/AI/story ticks belong to the host, we mirror its snapshot
                // S1API binds saved actors first and creates the parked actors later. A wrapper from
                // the previous world can already look ready; restoring then lets the later binds
                // reactivate parked NPCs and replace their names/positions with prefab defaults.
                if (!_restored && CreatedBodies.Count >= Roles.Length && Ready &&
                    Time.realtimeSinceStartup - _worldAt > 3f && Time.realtimeSinceStartup - _lastBodyAt > 0.5f)
                {
                    if (guest) { if (!StorySync.HaveSnap) return; _restored = true; StorySync.ClientRestore(); }
                    else { _restored = true; Restore(); }
                    Log.Msg($"Actors: restored after all {CreatedBodies.Count} current-world bodies bound (guest={guest})");
                }
                if (!_restored) return;
                if (!guest)
                {
                    foreach (var role in Hostile.ToArray())
                    {
                        if (Engaged.Contains(role) || IsDown(role)) continue;
                        var n = Get(role); if (n == null) continue;
                        if (Places.AnyPlayerNear(n.Position, 22f)) { Engaged.Add(role); AttackPlayer(role); Log.Msg($"{role} engages the player"); }
                    }
                }
                if (_refreshAt > 0 && Time.realtimeSinceStartup >= _refreshAt && (!guest || !Talk.AnyInProgress)) { _refreshAt = -1f; if (guest) StorySync.ClientRefresh(); else RefreshIdle(); }
                if (guest) StorySync.ClientRefresh();
                GameChoice.Refresh();
                if (guest) return;
                VinceRoutine.Tick();
                Ambush.Tick();
                SideEvents.TickVisitor();
                Act3.TickWorld(); Act5.TickWorld();
            }
            catch (Exception e) { Log.Err("Actors.Poll", e); }
        }

        private static float _refreshAt = -1f;
        /// <summary>Idle dialogue is rebuilt a few seconds later, never from inside a dialogue callback.</summary>
        internal static void RefreshSoon() { _refreshAt = Time.realtimeSinceStartup + 3f; }
        internal static void Disengage(string role) { Engaged.Remove(role); }
        internal static void SetHostile(string role, bool on) { if (on) Hostile.Add(role); else { Hostile.Remove(role); Engaged.Remove(role); } }

        /// <summary>After a load: put every story NPC back where the save says it belongs.</summary>
        internal static void Restore()
        {
            Log.Msg("Actors.Restore: " + StoryState.Describe());
            try
            {
                string spot = StoryState.GetString("VinceSpot");
                var sp = Places.Find(spot) ?? Places.Pick("meet", "home");
                Place("vince", sp.Pos);
                VinceRoutine.ResetRuntime(sp.Id);
                foreach (var r in Roles.Where(r => r != "vince")) Park(r);
                Contact.RestorePending();
                Act2.RestoreWorld(); Act3.RestoreWorld(); Act4.RestoreWorld(); Act5.RestoreWorld(); Act6.RestoreWorld();
                Rivals.RestoreWorld(); CrewHiring.RestoreWorld(); Raves.RestoreWorld(); Snitch.HookDialogue();
                RefreshIdle();
            }
            catch (Exception e) { Log.Err("Restore", e); }
        }

        /// <summary>Idle dialogue for NPCs that currently have no pending offer.</summary>
        internal static void RefreshIdle()
        {
            try
            {
                string who = StoryState.GetString("Pend_Who");
                if (who != "vince") Talk.Idle("vince", Lines.Pick(who == null || who == "" ? "MEET.idle" : "MEET.idle.go"));
                Act3.RefreshTalk(); Act4.RefreshTalk();
            }
            catch (Exception e) { Log.Err("RefreshIdle", e); }
        }
    }

    /// <summary>Face-to-face dialogue on our own NPCs through S1API containers.</summary>
    internal static class Talk
    {
        internal sealed class Opt { public string Text; public Action Do; public string Reply; }
        private static readonly Dictionary<string, List<Opt>> Cur = new Dictionary<string, List<Opt>>();
        private static readonly Dictionary<string, string> Name = new Dictionary<string, string>();
        private static int _ver;

        internal static void Reset() { Cur.Clear(); Name.Clear(); Steps.Clear(); _lastKey = null; _lastAt = 0f; _guestChoiceKey = null; _guestChoiceFrame = -1; }
        private static string _guestChoiceKey;
        private static int _guestChoiceFrame = -1;
        private static readonly Dictionary<string, string> Steps = new Dictionary<string, string>();
        internal static bool AnyInProgress
        {
            get
            {
                var canvas = Il2CppScheduleOne.UI.DialogueCanvas.Instance;
                return (canvas != null && canvas.IsOpen) || Actors.Roles.Any(r => Actors.Get(r)?.Dialogue.IsDialogueInProgress == true);
            }
        }
        internal static string ContainerOf(string role) => Name.TryGetValue(role, out var c) ? c : null;
        internal static List<Opt> OptionsOf(string role) => Cur.TryGetValue(role, out var o) ? o : new List<Opt>();

        internal static void Idle(string role, string line) => Set(role, line, new List<Opt>());

        internal static bool Set(string role, string head, List<Opt> opts)
        {
            var n = Actors.Get(role);
            if (n == null) return false;
            try
            {
                string step = StorySync.TalkSig();
                string cname = $"hu_{role}_{++_ver}";
                n.Dialogue.ClearCallbacks();
                n.Dialogue.BuildAndRegisterContainer(cname, b =>
                {
                    b.AddNode("start", head, c => { for (int i = 0; i < opts.Count; i++) c.Add("o" + i, opts[i].Text, "r" + i); });
                    for (int i = 0; i < opts.Count; i++) b.AddNode("r" + i, opts[i].Reply ?? Lines.Pick("MEET.ack"), c => { });
                    b.SetAllowExit(true);
                });
                for (int i = 0; i < opts.Count; i++)
                {
                    int idx = i;
                    n.Dialogue.OnChoiceSelected("o" + i, () => ChooseBuilt(role, idx, step));
                }
                bool ok = n.Dialogue.UseContainerOnInteract(cname);
                Cur[role] = opts; Name[role] = cname; Steps[role] = step;
                Log.Msg($"dialogue {role}: container {cname} ({opts.Count} choices) use={ok}: {head}");
                return ok;
            }
            catch (Exception e) { Log.Err("Talk.Set " + role, e); return false; }
        }

        private static void ChooseBuilt(string role, int idx, string step)
        {
            if (Net.Coop && !Net.IsHost)
            {
                // Native handlers can retain callbacks from earlier containers. Only
                // the current step may route, and one click may route once per frame.
                if (!Steps.TryGetValue(role, out var current) || current != step) return;
                string key = role + ":" + idx + ":" + step;
                if (_guestChoiceKey == key && _guestChoiceFrame == Time.frameCount) return;
                _guestChoiceKey = key; _guestChoiceFrame = Time.frameCount;
                if (!FeatureTransactions.RouteCrewChoice(role, idx) && !JobsRaidsSync.RouteChoice(role, idx) && !PlugNpcs.RouteChoice(role, idx)) StorySync.RequestChoose(role, idx, step);
                return;
            }
            Choose(role, idx);
        }

        private static string _lastKey; private static float _lastAt;
        internal static void Choose(string role, int idx)
        {
            try
            {
                // S1API/handler callbacks from earlier containers can fire together for one click: act once.
                string key = role + ":" + idx; float now = Time.realtimeSinceStartup;
                if (key == _lastKey && now - _lastAt < 2f) return;
                _lastKey = key; _lastAt = now;
                if (Net.Coop && !Net.IsHost) { if (!FeatureTransactions.RouteCrewChoice(role, idx)) StorySync.RequestChoose(role, idx, Steps.TryGetValue(role, out var step) ? step : ""); return; } // co-op guest: the host validates and applies it
                var o = OptionsOf(role);
                if (idx < 0 || idx >= o.Count) { Log.Warn($"Talk.Choose {role} {idx}: no such choice"); return; }
                Log.Msg($"dialogue {role}: chose [{idx}] {o[idx].Text}");
                o[idx].Do?.Invoke();
            }
            catch (Exception e) { Log.Err("Talk.Choose", e); }
        }

        /// <summary>Test helper: open the real dialogue, then pick a choice through the game's DialogueHandler (same path as a click).</summary>
        internal static void Drive(string role, int idx)
        {
            var n = Actors.Get(role);
            if (n == null) { Log.Msg("hu_talk: no body " + role); return; }
            if (!Actors.IsActive(role) || string.IsNullOrEmpty(ContainerOf(role))) { Log.Warn("hu_talk: no active dialogue for " + role); return; }
            try
            {
                n.Dialogue.Start(ContainerOf(role), true, "start");
                Log.Msg($"hu_talk: dialogue started on {role} (in progress={n.Dialogue.IsDialogueInProgress})");
                if (idx < 0) return;
                var g = GameNpcs.Find(n.ID);
                MelonLoader.MelonCoroutines.Start(Pick(g, idx));
            }
            catch (Exception e) { Log.Err("Talk.Drive", e); }
        }

        private static System.Collections.IEnumerator Pick(GNpc g, int idx)
        {
            yield return new UnityEngine.WaitForSeconds(1.5f);
            try
            {
                var handler = g?.DialogueHandler;
                int count = handler?.CurrentChoices?.Count ?? 0;
                Log.Msg($"hu_talk: handler choices={count}");
                if (handler == null || idx < 0 || idx >= count)
                {
                    Log.Warn($"hu_talk: choice {idx} unavailable (choices={count}); dialogue closed");
                    handler?.EndDialogue();
                    yield break;
                }
                handler.ChoiceSelected(idx);
            }
            catch (Exception e) { Log.Err("Talk.Pick", e); }
            yield return new UnityEngine.WaitForSeconds(1.0f);
            try { g.DialogueHandler.ContinueSubmitted(); g.DialogueHandler.EndDialogue(); } catch { }
        }
    }

    /// <summary>Extra choices on real game NPCs (customers) through their DialogueController.</summary>
    internal static class GameChoice
    {
        private sealed class Entry
        {
            public string NpcId, Text; public Func<bool> Visible; public Action Chosen;
            public Il2CppScheduleOne.Dialogue.DialogueController.DialogueChoice Choice; public bool Failed, GuestLocalAction;
        }
        private static readonly List<Entry> All = new List<Entry>();

        internal static void Reset() { All.Clear(); }
        internal static void Remove(string npcId) { foreach (var e in All.Where(x => x.NpcId == npcId)) { try { if (e.Choice != null) e.Choice.Enabled = false; } catch { } } All.RemoveAll(x => x.NpcId == npcId); }

        /// <summary>Host: a guest picked one of our choices on a customer NPC.</summary>
        internal static bool RemoteChosen(string npcId, string text)
        {
            var e = All.FirstOrDefault(x => x.NpcId == npcId && x.Text == text);
            if (e == null || e.GuestLocalAction || e.Visible == null || !e.Visible()) return false;
            try { e.Chosen?.Invoke(); } catch (Exception ex) { Log.Err("GameChoice.RemoteChosen", ex); }
            return true;
        }

        internal static void Add(string npcId, string text, Func<bool> visible, Action chosen, bool guestLocalAction = false)
        {
            var existing = All.FirstOrDefault(e => e.NpcId == npcId && e.Text == text);
            if (existing != null)
            {
                existing.Visible = visible; existing.Chosen = chosen; existing.GuestLocalAction = guestLocalAction;
                return; // Keep the existing native choice and callback; rebuilding must not duplicate it.
            }
            All.Add(new Entry { NpcId = npcId, Text = text, Visible = visible, Chosen = chosen, GuestLocalAction = guestLocalAction });
        }

        internal static void Refresh()
        {
            foreach (var e in All.ToArray())
            {
                if (e.Failed) continue;
                try
                {
                    if (e.Choice == null)
                    {
                        var n = GameNpcs.Find(e.NpcId); if (n == null) continue;
                        var dc = n.GetComponentInChildren<Il2CppScheduleOne.Dialogue.DialogueController>(true);
                        if (dc == null) { e.Failed = true; Log.Warn("GameChoice: no DialogueController on " + e.NpcId); continue; }
                        var ch = new Il2CppScheduleOne.Dialogue.DialogueController.DialogueChoice();
                        ch.ChoiceText = e.Text; ch.Enabled = e.Visible(); ch.Priority = 5; ch.ShowWorldspaceDialogue = false;
                        if (ch.onChoosen == null) ch.onChoosen = new UnityEngine.Events.UnityEvent();
                        string txt = e.Text;
                        ch.onChoosen.AddListener((UnityEngine.Events.UnityAction)(() => { Log.Msg($"dialogue {n.ID}: chose '{txt}'"); if (Net.Coop && !Net.IsHost && !e.GuestLocalAction) { StorySync.RequestGameChoice(e.NpcId, txt); return; } try { e.Chosen?.Invoke(); } catch (Exception ex) { Log.Err("GameChoice chosen", ex); } }));
                        dc.AddDialogueChoice(ch, 5);
                        e.Choice = ch;
                        Log.Msg($"GameChoice added '{e.Text}' to {GameNpcs.FullName(n)} (enabled={ch.Enabled})");
                    }
                    else { bool v = e.Visible(); if (e.Choice.Enabled != v) { e.Choice.Enabled = v; Log.Msg($"GameChoice '{e.Text}' on {e.NpcId} enabled={v}"); } }
                }
                catch (Exception ex) { e.Failed = true; Log.Err("GameChoice.Refresh " + e.Text, ex); }
            }
        }

        /// <summary>Test helper: open the NPC's dialogue and click our choice by text.</summary>
        internal static void Drive(string npcId, string text)
        {
            var n = GameNpcs.Find(npcId);
            var dc = n?.GetComponentInChildren<Il2CppScheduleOne.Dialogue.DialogueController>(true);
            if (dc == null) { Log.Msg("hu_talk: no controller on " + npcId); return; }
            dc.Interacted();
            if (text == "open") { Log.Msg("hu_talk: opened dialogue on " + npcId); return; } // leave it on screen for a screenshot
            MelonLoader.MelonCoroutines.Start(Click(n, text));
        }

        private static System.Collections.IEnumerator Click(GNpc n, string text)
        {
            yield return new UnityEngine.WaitForSeconds(1.5f);
            try
            {
                var cur = n.DialogueHandler.CurrentChoices;
                int idx = -1;
                if (cur != null) for (int i = 0; i < cur.Count; i++) { Log.Msg($"hu_talk: choice[{i}] '{cur[i].ChoiceText}'"); if (cur[i].ChoiceText == text) idx = i; }
                if (idx < 0) { Log.Msg("hu_talk: choice not shown: " + text); n.DialogueHandler.EndDialogue(); yield break; }
                n.DialogueHandler.ChoiceSelected(idx);
            }
            catch (Exception e) { Log.Err("GameChoice.Click", e); }
            yield return new UnityEngine.WaitForSeconds(1.0f);
            try { n.DialogueHandler.EndDialogue(); } catch { }
        }
    }

    /// <summary>Hostile ambush on the player, fired after a seeded delay.</summary>
    internal static class Ambush
    {
        private static float _fireAt = -1f; private static string[] _roles; private static string _why;
        private static float _parkAt = -1f;

        internal static void Schedule(string why, int delaySec, params string[] roles)
        {
            _fireAt = Time.realtimeSinceStartup + delaySec; _roles = roles; _why = why;
            Log.Msg($"ambush scheduled ({why}) in {delaySec}s with {string.Join(",", roles)}");
        }

        internal static Il2CppScheduleOne.PlayerScripts.Player PickAmbushTarget(string why)
        {
            var all = Places.Players()
                .Where(p => p != null && (p.Health == null || p.Health.IsAlive))
                .OrderBy(p => p.PlayerCode ?? p.PlayerName ?? "", StringComparer.Ordinal)
                .ToList();
            if (all.Count == 0) return Il2CppScheduleOne.PlayerScripts.Player.Local;
            var outdoors = all.Where(p => p.CurrentProperty == null).ToList();
            var pool = outdoors.Count > 0 ? outdoors : all;
            var rng = Variants.Rng("AMB." + (why ?? ""));
            return pool[rng.Next(pool.Count)];
        }

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (_fireAt > 0 && now >= _fireAt)
            {
                _fireAt = -1f;
                var target = PickAmbushTarget(_why);
                var pp = target != null ? target.transform.position : Places.PlayerPos();
                int i = 0;
                foreach (var r in _roles)
                {
                    float ang = (i++ * 2.1f) + 0.7f;
                    var pos = pp + new Vector3(Mathf.Cos(ang) * 9f, 0.3f, Mathf.Sin(ang) * 9f);
                    // raw offsets landed inside buildings; snap to the walkable NavMesh
                    try { if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 12f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position; } catch (Exception e) { Log.Err("Ambush navmesh", e); }
                    Actors.Place(r, pos, true);
                    Actors.Arm(r, EquippablePath.Baton.ResourcePath);
                    Actors.AttackPlayerTarget(r, target);
                }
                Log.Msg($"Coop: AMBUSH fired ({_why}) targeting '{target?.PlayerName ?? "local"}' (local={target?.IsLocalPlayer ?? true}) at {Actors.Fmt(pp)}");
                _parkAt = now + 150f;
            }
            if (_parkAt > 0 && now >= _parkAt) { _parkAt = -1f; if (_roles != null) Actors.ParkAll(_roles); Log.Msg("ambush cleaned up"); }
        }

        internal static void Cancel() { _fireAt = -1f; if (_parkAt > 0 && _roles != null) Actors.ParkAll(_roles); _parkAt = -1f; }
    }
}
