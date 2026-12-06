using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Messaging;

namespace HylandUnderworld
{
    /// <summary>
    /// Small Vince phone events: 0-2 per act, scheduled when the act starts, fired in daytime on the hour tick.
    /// No repeats within a run; the previous runs' events are avoided (history.json). Reply buttons use fixed
    /// labels (unique per event), so handlers re-attach by Label after a save/load.
    /// </summary>
    internal static class SideEvents
    {
        private sealed class Ev
        {
            public string Id; public int Lo, Hi, Step; // value range (cost / reward / stake)
            public string[] Labels = new string[0];
            public Func<int, int, string> Do;          // (value, choiceIndex) -> result key suffix, "short" when unaffordable
            public Action<int> Auto;                   // flavour events: effect applied when the text is sent
        }

        private static bool Pay(int v) { if (Cash.Balance < v) return false; Cash.Change(-v); return true; }

        private static readonly Ev[] Pool =
        {
            new Ev { Id = "bribe", Lo = 300, Hi = 700, Step = 50, Labels = new[] { "Pay the cop", "Tell him to get lost" },
                Do = (v, i) => { if (i == 0) { if (!Pay(v)) return "short"; CaseFileSystem.Add(-6, "paid a crooked cop"); return "pay"; } CaseFileSystem.Add(4, "snubbed a crooked cop"); return "no"; } },
            new Ev { Id = "patrol", Lo = 0, Hi = 0, Auto = v => CaseFileSystem.Add(-2, "dodged a patrol sweep") },
            new Ev { Id = "bigorder", Lo = 400, Hi = 900, Step = 50, Labels = new[] { "Take the big order", "Pass on the order" },
                Do = (v, i) => { if (i == 0) { Cash.Change(v); CaseFileSystem.Add(4, "big deal seen"); return "take"; } return "pass"; } },
            new Ev { Id = "snitch", Lo = 200, Hi = 400, Step = 50, Labels = new[] { "Squash the rumour", "Ignore the rumour" },
                Do = (v, i) => { if (i == 0) { if (!Pay(v)) return "short"; CaseFileSystem.Add(-4, "snitch silenced"); return "pay"; } CaseFileSystem.Add(5, "snitch rumour spread"); return "no"; } },
            new Ev { Id = "shipment", Lo = 250, Hi = 600, Step = 50, Auto = v => Cash.Change(v) },
            new Ev { Id = "lawyer", Lo = 500, Hi = 900, Step = 50, Labels = new[] { "Hire the lawyer", "Not now" },
                Do = (v, i) => { if (i == 0) { if (!Pay(v)) return "short"; CaseFileSystem.Add(-8, "lawyer on retainer"); return "pay"; } return "no"; } },
            new Ev { Id = "mugging", Lo = 100, Hi = 300, Step = 25, Labels = new[] { "Chase the kid", "Let it go" },
                Do = (v, i) =>
                {
                    if (i == 0 && Roll.Win(Variants.Rng("SE.mug." + StoryState.GetInt("SE_Clock")), 0.6)) { CaseFileSystem.Add(2, "chase in the street"); return "hunt_win"; }
                    Cash.Change(-Math.Min(v, (int)Cash.Balance));
                    if (i == 0) { CaseFileSystem.Add(4, "chase in the street"); return "hunt_lose"; }
                    return "go";
                } },
            new Ev { Id = "rival", Lo = 0, Hi = 0, Auto = v => CaseFileSystem.Add(-3, "rival busted") },
            new Ev { Id = "gamble", Lo = 200, Hi = 500, Step = 50, Labels = new[] { "Sit in", "Walk away" },
                Do = (v, i) =>
                {
                    if (i == 1) return "no";
                    if (!Pay(v)) return "short";
                    if (Roll.Win(Variants.Rng("SE.gam." + StoryState.GetInt("SE_Clock")), 0.5)) { Cash.Change(v * 2); return "win"; }
                    return "lose";
                } },
            new Ev { Id = "gift", Lo = 150, Hi = 400, Step = 50, Auto = v => Cash.Change(v) },
            new Ev { Id = "press", Lo = 0, Hi = 0, Auto = v => CaseFileSystem.Add(4, "press attention") },
        };

        public static string[] Ids => Pool.Select(e => e.Id).ToArray();

        private static Ev Find(string id) => Pool.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        private static int Clock { get => StoryState.GetInt("SE_Clock"); set => StoryState.SetInt("SE_Clock", value); }

        /// <summary>Base value from the run's seed, scaled up in later acts so the money stays meaningful.</summary>
        private static int Value(Ev e)
        {
            if (e.Hi == 0) return 0;
            int v = Variants.Num("SE." + e.Id + ".v", e.Lo, e.Hi, e.Step);
            double mult = 1.0 + 0.25 * Math.Max(0, StoryState.Act - 1);
            return (int)(Math.Round(v * mult / 10.0) * 10);
        }

        private static HashSet<string> Csv(string key) => new HashSet<string>((StoryState.GetString(key) ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));

        // ---------- scheduling ----------
        /// <summary>Called when an act starts: rolls 0-2 events for it and queues them at random clock hours.</summary>
        public static void Schedule(int act)
        {
            try
            {
                if (StoryState.GetFlag("SE_Sched" + act)) return;
                StoryState.SetFlag("SE_Sched" + act, true);
                var rng = Variants.Rng("SE.n" + act);
                int roll = rng.Next(100), n = roll < 25 ? 0 : roll < 70 ? 1 : 2;
                var taken = Csv("SE_Taken");
                var prevSet = new HashSet<string>(History.Previous(Run.Seed).SelectMany(p => p).Where(kv => kv.Key.StartsWith("SE.a")).Select(kv => kv.Value));
                var queue = new List<string>((StoryState.GetString("SE_Queue") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
                var picked = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    var free = Ids.Where(id => !taken.Contains(id)).ToArray();
                    if (free.Length == 0) break;
                    var fresh = free.Where(id => !prevSet.Contains(id)).ToArray();
                    string id2 = Variants.Pick($"SE.a{act}.e{i}", fresh.Length > 0 ? fresh : free);
                    taken.Add(id2);
                    int due = Clock + rng.Next(6, 49);
                    queue.Add(id2 + "@" + due);
                    picked.Add(id2 + "@" + due);
                }
                StoryState.SetString("SE_Taken", string.Join(",", taken));
                StoryState.SetString("SE_Queue", string.Join(";", queue));
                Log.Msg($"Side events act {act}: {(picked.Count == 0 ? "none" : string.Join(", ", picked))} (clock {Clock})");
            }
            catch (Exception e) { Log.Err("SideEvents.Schedule", e); }
        }

        /// <summary>Hour tick: advance the clock, fire at most one due event, daytime only.</summary>
        public static void OnHour()
        {
            try
            {
                if (StoryState.Act < 1) return;
                Clock++;
                int hour = S1API.GameTime.TimeManager.CurrentTime / 100;
                if (hour < 9 || hour > 21) return;
                var queue = (StoryState.GetString("SE_Queue") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                string due = queue.FirstOrDefault(q => int.TryParse(q.Split('@')[1], out int d) && d <= Clock);
                if (due == null) return;
                queue.Remove(due);
                StoryState.SetString("SE_Queue", string.Join(";", queue));
                Fire(due.Split('@')[0]);
            }
            catch (Exception e) { Log.Err("SideEvents.OnHour", e); }
        }

        // ---------- firing ----------
        public static bool Fire(string id)
        {
            var e = Find(id);
            if (e == null) { Log.Msg("Unknown side event. Options: " + string.Join(", ", Ids)); return false; }
            int v = Value(e);
            Log.Msg($"Side event: {e.Id} (value {v})");
            var used = Csv("SE_Used"); used.Add(e.Id); StoryState.SetString("SE_Used", string.Join(",", used));
            History.Record(Run.Seed, "SE.fired." + e.Id, "1");
            if (e.Auto != null) { e.Auto(v); Contact.Text(Lines.Pick("SE." + e.Id, v)); return true; }
            if (Visit(e, v)) return true;
            SendPhone(e, v);
            return true;
        }

        private static void SendPhone(Ev e, int v)
        {
            var rs = e.Labels.Select(l => { var r = new Response { Label = l, Text = l + "." }; AttachHandler(r); return r; }).ToArray();
            Contact.Text(Lines.Pick("SE." + e.Id, v), rs);
        }

        // ---------- in person: a visitor walks up to the player ----------
        private static readonly Dictionary<string, string[]> VisitorName = new Dictionary<string, string[]>
        {
            { "bribe", new[] { "Sergeant", "Pratt" } }, { "bigorder", new[] { "Big", "Buyer" } }, { "snitch", new[] { "Corner", "Kid" } },
            { "lawyer", new[] { "Attorney", "Lindqvist" } }, { "mugging", new[] { "Witness", "" } }, { "gamble", new[] { "Card", "Dealer" } },
        };
        private static string PendVisit { get => StoryState.GetString("SE_Visit") ?? ""; set => StoryState.SetString("SE_Visit", value); }
        private static float _parkAt = -1f;

        /// <summary>Choice events happen face to face: the visitor spawns near an outdoor player (host or guest in co-op) and walks up. False = no body, use the phone.</summary>
        private static string _visitTargetId = "";

        private static Il2CppScheduleOne.PlayerScripts.Player PickTargetPlayer(string seedKey, out bool anyIndoors)
        {
            anyIndoors = false;
            var all = Places.Players()
                .Where(p => p != null && p.Health != null ? p.Health.IsAlive : p != null)
                .OrderBy(p => p.PlayerCode ?? p.PlayerName ?? "", StringComparer.Ordinal)
                .ToList();
            if (all.Count == 0)
            {
                var loc = Il2CppScheduleOne.PlayerScripts.Player.Local;
                if (loc == null) return null;
                all.Add(loc);
            }
            var outdoors = all.Where(p => !IsPlayerIndoors(p)).ToList();
            if (outdoors.Count == 0) { anyIndoors = true; return null; }
            var rng = Variants.Rng(seedKey);
            return outdoors[rng.Next(outdoors.Count)];
        }

        private static Il2CppScheduleOne.PlayerScripts.Player ResolveVisitTarget(out UnityEngine.Vector3 pos)
        {
            var all = Places.Players().Where(p => p != null).ToList();
            var t = !string.IsNullOrEmpty(_visitTargetId)
                ? all.FirstOrDefault(p => (p.PlayerCode ?? p.PlayerName) == _visitTargetId)
                : null;
            if (t == null) t = all.FirstOrDefault(p => p.IsLocalPlayer) ?? Il2CppScheduleOne.PlayerScripts.Player.Local;
            pos = t != null ? t.transform.position : Places.PlayerPos();
            return t;
        }

        private static bool Visit(Ev e, int v, Il2CppScheduleOne.PlayerScripts.Player target = null)
        {
            try
            {
                if (!Actors.Ready || Actors.Get("stranger") == null || PendVisit.Length > 0) return false;
                if (target == null)
                {
                    target = PickTargetPlayer("SE.tgt." + e.Id + "." + StoryState.GetInt("SE_Clock"), out bool allIndoors);
                    if (target == null)
                    {
                        if (allIndoors) { PendVisit = "wait:" + e.Id; Log.Msg($"Side event {e.Id}: all players indoors, visitor waits"); return true; }
                        return false;
                    }
                }
                _visitTargetId = target.PlayerCode ?? target.PlayerName ?? "";
                var pp = target.transform.position;
                var pos = pp + new UnityEngine.Vector3(7f, 0.3f, 5f);
                if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 12f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;
                if (!Actors.Place("stranger", pos, false, pp)) return false;
                var nm = VisitorName.TryGetValue(e.Id, out var n2) ? n2 : new[] { "Stranger", "" };
                Actors.Rename("stranger", nm[0], nm[1]);
                var opts = e.Labels.Select((l, i) => new Talk.Opt { Text = l + ".", Reply = Lines.Pick("SE.v.ack"), Do = () => { Resolve(e, i); PendVisit = ""; _visitTargetId = ""; _parkAt = UnityEngine.Time.realtimeSinceStartup + 6f; } }).ToList();
                Talk.Set("stranger", Lines.Pick("SE.v." + e.Id, v), opts);
                try { Actors.Get("stranger").Movement.SetDestination(pp); } catch { }
                PendVisit = e.Id;
                Contact.Text(Lines.Pick("SE.v.heads"));
                Log.Msg($"Coop: Side event {e.Id} targeting '{target.PlayerName ?? _visitTargetId}' (local={target.IsLocalPlayer}) at {Actors.Fmt(pos)}");
                return true;
            }
            catch (Exception ex) { Log.Err("SideEvents.Visit", ex); return false; }
        }

        /// <summary>Co-op guest: build the visitor's dialogue from the synced SE_Visit state; a pick is forwarded to the host (Talk.Choose).</summary>
        internal static void BuildGuestTalk()
        {
            try
            {
                string id = PendVisit;
                if (id.Length == 0 || id.StartsWith("wait:") || StoryState.GetFlag("SE_Done_" + id)) return;
                var e = Find(id); if (e == null) return;
                var opts = e.Labels.Select(l => new Talk.Opt { Text = l + ".", Reply = Lines.Pick("SE.v.ack"), Do = () => { } }).ToList();
                Talk.Set("stranger", Lines.Pick("SE.v." + id, Value(e)), opts);
            }
            catch (Exception ex) { Log.Err("SideEvents.BuildGuestTalk", ex); }
        }

        /// <summary>1s tick: follow the player while unanswered; if the player walks off (or after a load) the offer moves to the phone.</summary>
        internal static void TickVisitor()
        {
            try
            {
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (_parkAt > 0 && now >= _parkAt) { _parkAt = -1f; Actors.Park("stranger"); }
                string id = PendVisit; if (id.Length == 0) return;
                if (id.StartsWith("wait:"))
                {
                    var w = Find(id.Substring(5));
                    if (w == null) { PendVisit = ""; return; }
                    var outdoor = PickTargetPlayer("SE.wait." + w.Id, out _);
                    if (outdoor != null) { PendVisit = ""; if (!Visit(w, Value(w), outdoor)) SendPhone(w, Value(w)); }
                    return;
                }
                var e = Find(id); var n = Actors.Get("stranger");
                if (e == null || n == null || !Actors.IsActive("stranger") || StoryState.GetFlag("SE_Done_" + id)) { ToPhone(e); return; }
                ResolveVisitTarget(out var pp); float d = UnityEngine.Vector3.Distance(n.Position, pp);
                if (d > 70f) { ToPhone(e); return; }
                if (d > 3f) { try { n.Movement.SetDestination(pp); } catch { } }
            }
            catch (Exception ex) { Log.Err("SideEvents.TickVisitor", ex); }
        }

        /// <summary>A roof above the player = inside a building (the home room has NavMesh too, so that test did not work).</summary>
        private static string _lastRoof = "";
        private static bool IsPlayerIndoors(Il2CppScheduleOne.PlayerScripts.Player player)
        {
            try
            {
                if (player == null) return false;
                if (player.CurrentProperty != null) { if (_lastRoof != "property") { _lastRoof = "property"; Log.Msg("Side events: player inside a property"); } return true; }
                var p = player.transform.position;
                if (!UnityEngine.Physics.Raycast(p + UnityEngine.Vector3.up * 30f, UnityEngine.Vector3.down, out var hit, 27.5f, ~0, UnityEngine.QueryTriggerInteraction.Ignore)) return false;
                var nm = hit.collider != null ? hit.collider.name : "?";
                if (nm != _lastRoof) { _lastRoof = nm; Log.Msg($"Side events: roof '{nm}' {30f - hit.distance:F1}m above the player"); }
                return true;
            }
            catch { return false; }
        }

        private static void ToPhone(Ev e)
        {
            PendVisit = ""; Actors.Park("stranger");
            if (e != null && !StoryState.GetFlag("SE_Done_" + e.Id)) { Log.Msg($"Side event {e.Id}: visitor gone, offer moved to the phone"); SendPhone(e, Value(e)); }
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            foreach (var e in Pool)
            {
                int idx = Array.IndexOf(e.Labels, r.Label);
                if (idx < 0) continue;
                var ev = e; int i = idx;
                r.OnTriggered = () => Resolve(ev, i);
                return;
            }
        }

        /// <summary>Test hook: answer an event as if the reply button was tapped.</summary>
        public static void Choose(string id, int idx) { var e = Find(id); if (e != null && e.Labels.Length > idx) Resolve(e, idx); else Log.Msg("No such choice"); }

        private static void Resolve(Ev e, int i)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (StoryState.GetFlag("SE_Done_" + e.Id)) return;
                StoryState.SetFlag("SE_Done_" + e.Id, true);
                int v = Value(e);
                string res = e.Do(v, i);
                Log.Msg($"Side event {e.Id}: choice {i} -> {res}");
                Contact.Text(res == "short" ? Lines.Pick("SE.short", v) : Lines.Pick($"SE.{e.Id}.{res}", v));
            }
            catch (Exception ex) { Log.Err("SideEvents.Resolve", ex); }
        }
    }
}

