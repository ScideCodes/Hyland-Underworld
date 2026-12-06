using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using S1API.Entities;
using S1API.Messaging;
using S1API.Quests;
using S1API.Quests.Constants;

namespace HylandUnderworld
{
    // Stock phone reply buttons call ResponseChosen(..., network:true), even when
    // ShowResponses was local. Replicating those clicks also invokes the host's old
    // callback, alongside the guest's authenticated mod request (and can spend host cash).
    [HarmonyLib.HarmonyPatch(typeof(Il2CppScheduleOne.Messaging.MSGConversation), nameof(Il2CppScheduleOne.Messaging.MSGConversation.ResponseChosen))]
    internal static class LocalStoryPhoneReplies
    {
        private static void Prefix(Il2CppScheduleOne.Messaging.MSGConversation __instance, ref bool network)
        {
            if (!network || !Net.Coop) return;
            var own = Actors.Vince?.gameObject?.GetComponent<Il2CppScheduleOne.NPCs.NPC>()?.MSGConversation;
            if (own == null || own.Pointer != __instance.Pointer) return;
            network = false;
            Log.Msg("Coop: story phone reply kept local; using mod request routing");
        }
    }

    /// <summary>
    /// Story contact. Decisions are now face to face: Offer() stores a pending choice list in the save, sends a short phone summons,
    /// moves the speaker to the meeting spot and builds the in-world dialogue. If the physical NPC is unavailable it falls back to phone buttons (logged).
    /// </summary>
    internal static class Contact
    {
        private static int _ver;
        private const char FieldSep = '\u001f', RecSep = '\u001e';

        public static NPC Get()
        {
            NPC n = null;
            try { n = NPC.Get<VinceNpc>(); } catch (Exception e) { Log.Err("Vince lookup", e); }
            if (n != null) return n;
            // shortcut: custom NPC not ready/registered, text from Uncle Nelson instead; fix once VinceNpc is verified in game.
            try { n = NPC.Get<S1API.Entities.NPCs.UncleNelson>(); } catch (Exception e) { Log.Err("fallback lookup", e); }
            return n;
        }

        public static void Text(string msg, Response[] responses = null, float delay = 0f)
        {
            StorySync.SendText(msg, delay, responses); // co-op host: every player gets the text and its reply buttons (guests route taps to the host); no-op solo
            TextLocal(msg, responses, delay);
        }

        public static void TextLocal(string msg, Response[] responses = null, float delay = 0f)
        {
            var npc = Get();
            if (npc == null) { Log.Warn("No contact NPC available, text dropped: " + msg); return; }
            try { NpcMessaging.Ensure(npc); RegisterPhoneResponses(responses); npc.SendTextMessage(msg, responses, delay, !Net.Coop); Log.Msg($"Text from {npc.FullName}: {msg}"); }
            catch (Exception e) { Log.Err("SendTextMessage", e); }
        }

        /// <summary>Re-binds a saved response (by label) to its act handler. Used after load and by the face-to-face dialogue.</summary>
        public static void Attach(Response r)
        {
            Act1.AttachOfferHandler(r); Act2.AttachHandler(r); Act3.AttachHandler(r); Act4.AttachHandler(r); Act5.AttachHandler(r); Act6.AttachHandler(r); SideEvents.AttachHandler(r); PlugNpcs.AttachHandler(r); Raids.AttachHandler(r);
        }

        // Saved phone callbacks are bound only after save restoration has completed.
        private static readonly List<Response> LoadedResponses = new List<Response>();
        private static readonly Dictionary<string, Action> PhoneActions = new Dictionary<string, Action>();
        private static readonly Dictionary<QuestEntry, string> PoiTargets = new Dictionary<QuestEntry, string>();
        private static readonly Dictionary<QuestEntry, NPC> PoiFollowers = new();
        internal static string PhoneSig() => StorySync.TalkSig() + "|" + StoryState.GetInt("RAID_Due") + "|" + StoryState.GetString("RAID_Prop");
        internal static void ResetSync() { LoadedResponses.Clear(); PhoneActions.Clear(); PoiTargets.Clear(); PoiFollowers.Clear(); _points.Clear(); }

        public static void AttachLoaded(Response r)
        {
            if (!Net.Coop) { Attach(r); return; }
            if (r == null) return;
            if (!Core.WorldLoaded) { r.OnTriggered = () => { }; LoadedResponses.Add(r); return; }
            BindLoaded(r);
        }

        private static void BindLoaded(Response r)
        {
            if (Net.IsHost) { Attach(r); RegisterPhoneResponses(new[] { r }); }
            else
            {
                string label = r.Label, step = PhoneSig();
                r.OnTriggered = () => StorySync.RequestPhone(label, step);
            }
        }

        internal static void RestorePhoneResponses()
        {
            foreach (var r in LoadedResponses) BindLoaded(r);
            LoadedResponses.Clear();
        }

        private static void RegisterPhoneResponses(Response[] responses)
        {
            if (!Net.Coop || !Net.IsHost || responses == null) return;
            string step = PhoneSig();
            foreach (var r in responses)
                if (r.Label != null && r.OnTriggered != null) PhoneActions[step + "\n" + r.Label] = r.OnTriggered;
        }

        internal static void RemotePhone(string label, string step)
        {
            if (!Net.Coop || !Net.IsHost || step != PhoneSig()) return;
            if (PhoneActions.TryGetValue(step + "\n" + label, out var action)) action();
        }

        // ---------- pending in-person offer ----------
        public static string PendWho => StoryState.GetString("Pend_Who") ?? "";
        public static bool HasPending => PendWho.Length > 0;
        internal static string Sig() => $"{StoryState.Act}:{Act1.Beat}:{Act2.Beat}:{Act3.Beat}:{Act4.Beat}:{Act5.Beat}:{Act6.Beat}:{Act2.Mode}:{Act3.Mode}:{Act4.Mode}:{Act5.Mode}";

        public static void ResetRun() { ClearPending(false); StoryState.SetString("VinceSpot", ""); }

        /// <summary>
        /// who: vince | boss (crew1) | det (detective) | rat (a real customer NPC, id in ratId).
        /// key: unique story key, picks the meeting spot for Vince. summonsKey: Lines key of the short phone text ({0}=place, {1}=extra); null = no text.
        /// </summary>
        public static void Offer(string key, string who, string head, Response[] rs, string summonsKey, string ratId = null, object extra = null, string place = null)
        {
            if (!Actors.Ready || rs == null || rs.Length == 0)
            {
                Log.Warn($"In-person dialogue unavailable (vince body ready={Actors.Ready}); falling back to phone buttons for '{key}'.");
                Text(head, rs);
                return;
            }
            _ver++;
            StoryState.SetString("Pend_Who", who);
            StoryState.SetString("Pend_Head", head);
            StoryState.SetString("Pend_Key", key);
            StoryState.SetString("Pend_Rat", ratId ?? "");
            StoryState.SetString("Pend_Opts", string.Join(RecSep.ToString(), rs.Select(r => (r.Label ?? "") + FieldSep + (r.Text ?? ""))));
            string where = place ?? "";
            if (who == "vince")
            {
                // never meet on top of another story NPC (Dealership lot is also a detective spot: they overlapped)
                var sp = Places.Pick("meet", key, s => Actors.Roles.Any(r => r != "vince" && Actors.IsActive(r) && Actors.Get(r) != null && UnityEngine.Vector3.Distance(Actors.Get(r).Position, s.Pos) < 15f));
                StoryState.SetString("VinceSpot", sp.Id);
                VinceRoutine.MoveTo(sp, "meet");
                where = sp.Name;
            }
            ApplyPending();
            if (summonsKey != null) Text(Lines.Pick(summonsKey, where, extra));
            Log.Msg($"OFFER '{key}' who={who} where='{where}' options=[{string.Join(" | ", rs.Select(r => r.Label))}]");
        }

        private static List<Response> StoredOpts()
        {
            var res = new List<Response>();
            foreach (var rec in (StoryState.GetString("Pend_Opts") ?? "").Split(RecSep).Where(s => s.Length > 0))
            {
                var p = rec.Split(FieldSep);
                res.Add(new Response { Label = p[0], Text = p.Length > 1 ? p[1] : p[0] });
            }
            return res;
        }

        public static void RestorePending() { if (HasPending) ApplyPending(); }

        private static void ApplyPending()
        {
            string who = PendWho, head = StoryState.GetString("Pend_Head") ?? "";
            var rs = StoredOpts();
            if (who == "rat")
            {
                string rid = StoryState.GetString("Pend_Rat");
                GameChoice.Remove(rid);
                foreach (var r in rs)
                {
                    string label = r.Label;
                    GameChoice.Add(rid, r.Text.TrimEnd('.'), () => HasPending && PendWho == "rat", () => Resolve(label));
                }
                if (!Net.Coop || Net.IsHost) Actors.RefreshSoon();
                return;
            }
            string role = who == "boss" ? "crew1" : who;
            var opts = rs.Select(r => { string label = r.Label; return new Talk.Opt { Text = r.Text, Do = () => Resolve(label) }; }).ToList();
            Talk.Set(role, head, opts);
            if (who != "vince" && (!Net.Coop || Net.IsHost)) Actors.RefreshSoon();
        }

        /// <summary>The chosen option fires the same act handler the phone button used to.</summary>
        public static void Resolve(string label)
        {
            try
            {
                if (Net.Coop && !Net.IsHost) { Log.Warn("Resolve '" + label + "' ignored on a co-op guest"); return; }
                string before = Sig(); int v = _ver;
                var r = new Response { Label = label, Text = label };
                Attach(r);
                if (r.OnTriggered == null) { Log.Warn("Resolve: no handler for '" + label + "'"); return; }
                r.OnTriggered();
                if (_ver == v && Sig() != before) ClearPending(true);
            }
            catch (Exception e) { Log.Err("Contact.Resolve " + label, e); }
        }

        public static void ClearPending(bool refresh)
        {
            string rid = StoryState.GetString("Pend_Rat");
            if (!string.IsNullOrEmpty(rid)) GameChoice.Remove(rid);
            foreach (var k in new[] { "Pend_Who", "Pend_Head", "Pend_Key", "Pend_Opts", "Pend_Rat" }) StoryState.SetString(k, "");
            if (refresh) Actors.RefreshSoon();
        }

        public static void ClearIf(string keyPrefix)
        {
            if (HasPending && (StoryState.GetString("Pend_Key") ?? "").StartsWith(keyPrefix, StringComparison.Ordinal))
                ClearPending(true);
        }

        // ---------- quest hints ----------
        /// <summary>Sets a quest entry's title and its waypoint (S1API: QuestEntry.SetPOIToNPC) via the quest's private field.</summary>
        // Quests are created asynchronously, so the entry may not exist yet: keep the request and retry from PollPoints.
        private static readonly List<(Func<object> quest, string field, string title, Func<NPC> target, float until)> _points = new();
        public static void Point(Func<object> quest, string field, string title, NPC target)
        {
            _points.RemoveAll(p => p.field == field);
            if (!TryPoint(quest(), field, title, target))
                _points.Add((quest, field, title, () => target, UnityEngine.Time.realtimeSinceStartup + 60f));
        }
        internal static void PollPoints()
        {
            for (int i = _points.Count - 1; i >= 0; i--)
            {
                var p = _points[i];
                if (TryPoint(p.quest(), p.field, p.title, p.target()) || UnityEngine.Time.realtimeSinceStartup > p.until) _points.RemoveAt(i);
            }
            // The native compass/map presentation can retain the position at initial
            // binding even though PoILocation follows the NPC. Rebind active entries
            // through S1API's presentation update; never move the actor itself here.
            foreach (var p in PoiFollowers)
                if (p.Key.State == QuestState.Active && p.Value?.gameObject != null)
                    p.Key.SetPOIToNPC(p.Value);
        }
        public static void SyncEntryPoint(QuestEntry e, string title, NPC target)
        {
            if (e == null) return;
            try
            {
                if (title != null && e.Title != title) e.Title = title;
                if (target == null || target.gameObject == null) return;
                PoiFollowers[e] = target;
                string want = (target.ID ?? target.FullName ?? "?") + ":" + target.gameObject.GetInstanceID();
                if (!PoiTargets.TryGetValue(e, out var cur) || cur != want)
                {
                    PoiTargets[e] = want;
                    e.SetPOIToNPC(target);
                    Log.Msg($"Coop: quest entry '{e.Title}' waypoint -> {target.FullName} ({want})");
                }
            }
            catch (Exception ex) { Log.Err("Contact.SyncEntryPoint", ex); }
        }

        private static bool TryPoint(object quest, string field, string title, NPC target)
        {
            if (quest == null) return false;
            try
            {
                var f = quest.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                var e = f?.GetValue(quest) as QuestEntry;
                if (e == null) return false;
                SyncEntryPoint(e, title, target);
                return true;
            }
            catch (Exception ex) { Log.Err("Contact.Point " + field, ex); return true; }
        }

        public static string VinceWhere()
        {
            var sp = Places.Find(StoryState.GetString("VinceSpot"));
            return sp != null ? sp.Name : "his usual spot";
        }
    }

    /// <summary>Vince daily routine: walks between deterministic meet spots by time of day, moves off-street at night, walks to Contact.Offer spot & waits on pending offer, faces player only in talking range.</summary>
    internal static class VinceRoutine
    {
        private static string _phase = "", _spotId = "";
        private static UnityEngine.Vector3 _destPos;
        private static bool _arrived;
        private static float _nextDestAt;
        private static float _stuckDist = -1f, _stuckSince;

        internal static string Phase => _phase;
        internal static string SpotId => _spotId;

        internal static void ResetRuntime(string spotId = "")
        {
            _phase = ""; _spotId = spotId ?? ""; _arrived = false; _nextDestAt = 0f; _stuckDist = -1f; _stuckSince = 0f;
        }

        internal static void OnHour() { Tick(); }

        internal static void MoveTo(Places.Spot sp, string phase)
        {
            if (sp == null) return;
            var n = Actors.Vince;
            if (n == null) return;
            _spotId = sp.Id; _phase = phase ?? "";
            _destPos = Snap(sp.Pos);
            _arrived = false; _nextDestAt = 0f; _stuckDist = -1f;
            if (!Actors.IsActive("vince")) { Actors.Place("vince", _destPos); _arrived = true; return; }
            try
            {
                n.Movement.SetDestination(_destPos);
                Log.Msg($"Vince: walking ({_phase}) -> {sp.Name} {Actors.Fmt(_destPos)}");
            }
            catch (Exception e) { Log.Err("VinceRoutine.MoveTo", e); }
        }

        private static UnityEngine.Vector3 Snap(UnityEngine.Vector3 p)
        {
            try { return UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : p; }
            catch { return p; }
        }

        private static (Places.Spot spot, string phase) DesiredSpot()
        {
            if (Contact.HasPending && Contact.PendWho == "vince")
            {
                var meet = Places.Find(StoryState.GetString("VinceSpot")) ?? Places.Pick("meet", "home");
                return (meet, "meet");
            }
            int hour = 12, day = 0;
            try { hour = S1API.GameTime.TimeManager.CurrentTime / 100; day = S1API.GameTime.TimeManager.ElapsedDays; } catch { }
            if (hour >= 23 || hour < 6)
            {
                var night = Places.Find("s_billy") ?? Places.Find("s_chem") ?? Places.Pick("meet", "home");
                return (night, "night");
            }
            int block = hour < 12 ? 0 : hour < 18 ? 1 : 2;
            string phase = block == 0 ? "morning" : block == 1 ? "afternoon" : "evening";
            var meets = Places.All.OfType<Places.KSpot>().Where(s => s.Kind == "meet").ToList();
            if (meets.Count == 0) return (Places.All[0], phase);
            // Deterministic 3-stop daily rotation per run seed & day without consecutive duplicates
            var rng = Variants.Rng($"VINCE.d{day}");
            var order = meets.OrderBy(_ => rng.Next()).ToList();
            return (order[block % order.Count], phase);
        }

        internal static void Tick()
        {
            try
            {
                if (Net.Coop && !Net.IsHost) return;
                if (!Core.WorldLoaded || !Actors.Ready) return;
                var n = Actors.Vince;
                if (n == null || !Actors.IsActive("vince")) return;

                var (want, phase) = DesiredSpot();
                if (want == null) return;
                if (_spotId != want.Id || _phase != phase)
                {
                    if (phase != "meet") StoryState.SetString("VinceSpot", want.Id);
                    MoveTo(want, phase);
                }

                float dSpot = UnityEngine.Vector3.Distance(n.Position, _destPos);
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (dSpot > 2.2f)
                {
                    _arrived = false;
                    if (now >= _nextDestAt)
                    {
                        _nextDestAt = now + 4f;
                        try { n.Movement.SetDestination(_destPos); } catch { }
                    }
                    // Anti-stuck recovery if pathing stalled far from target
                    if (_stuckDist < 0f || Math.Abs(dSpot - _stuckDist) > 1.5f) { _stuckDist = dSpot; _stuckSince = now; }
                    else if (now - _stuckSince > 35f && dSpot > 20f)
                    {
                        _stuckSince = now;
                        try { n.Movement.Warp(_destPos); Log.Msg($"Vince: unstuck warp -> {want.Name}"); } catch { }
                    }
                }
                else if (!_arrived)
                {
                    _arrived = true;
                    Log.Msg($"Vince: arrived ({_phase}) at {want.Name} {Actors.Fmt(n.Position)}");
                }

                // Face player ONLY in talking range (<= 4.5 m), never stare across the lot
                var near = Actors.NearestPlayer(n.Position);
                if (near != null && near.Position != UnityEngine.Vector3.zero)
                {
                    float dPlayer = UnityEngine.Vector3.Distance(n.Position, near.Position);
                    if (dPlayer <= 4.5f)
                    {
                        try { n.Movement.FacePoint(near.Position); } catch { }
                    }
                }
            }
            catch (Exception e) { Log.Err("VinceRoutine.Tick", e); }
        }
    }
}

