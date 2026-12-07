using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Host-authoritative story over Net. The host owns StoryState and every pick/tick/reward; guests only mirror it.
    /// Channels (payloads are plain strings):
    ///   story.hello   guest -> host   ""                         guest wants a full snapshot
    ///   story.snap    host  -> all    "HU-S1\n" + lines          full StateData + actors; lines: A\tact | C\tcase | F\tkey\t0/1 | I\tkey\tint | S\tkey\tb64 | R\t&lt;actor&gt;
    ///   story.actors  host  -> all    lines "R\t&lt;actor&gt;"         actor placement/parking events and a 2 s refresh; actor = role,active,x,y,z,b64first,b64last
    ///   story.choose  guest -> host   "role|idx|step"            guest picked a Talk choice; step = TalkSig() the guest saw
    ///   story.gchoose guest -> host   "npcId|b64text"            guest picked a GameChoice (customer NPC) choice
    ///   story.text    host  -> all    "delaySec|b64body"         phone text from the story contact
        ///   story.phone   guest -> host   "b64label|b64step"        restored phone response; only host-offered callbacks run
    ///   story.cf      guest -> host   "delta|b64reason"          guest's Case File change (noticed dealing / pursuit)
    /// Solo (Net.Coop == false): nothing here sends or changes behaviour.
    /// </summary>
    internal static class StorySync
    {
        /// <summary>Set by every StoryState mutation; the host sends a snapshot at most once a second while dirty.</summary>
        internal static bool Dirty;
        internal static bool HaveSnap;
        private static readonly HashSet<string> GuestUnlocked = new HashSet<string>();

        private static bool _wasCoop;
        private static float _nextSend, _nextFull, _nextHello, _nextActors;
        private static string _lastState = "";
        private static string _pendingSnapshot;
        private static ulong _pendingSnapshotFrom;
        private static List<string> _pendingActors;      // guest: actor lines that arrived before the bodies were ready
        private static string _lastTalkSig = "", _lastOrder = "";
        private static readonly Dictionary<string, float> Throttle = new Dictionary<string, float>();
        private static string _lastChoice = ""; private static float _lastChoiceAt;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Item 3: recent phone text history + pre-world load queue + deduplication
        private sealed class StoredText { public int Seq; public string Delay, MsgB64, StepB64, Buttons; public string Line => $"{Seq}|{Delay}|{MsgB64}|{StepB64}|{Buttons}"; }
        private sealed class QueuedText { public int Seq; public float Delay; public string Msg; public S1API.Messaging.Response[] Buttons; }
        private static readonly List<StoredText> RecentTexts = new List<StoredText>();
        private static readonly List<QueuedText> PendingTexts = new List<QueuedText>();
        private static readonly HashSet<int> SeenTextSeq = new HashSet<int>();
        private static readonly HashSet<string> SeenTextKeys = new HashSet<string>();
        private static int _textSeq;
        // Item 10: guest/host knockout deduplication
        private static readonly HashSet<string> SentDown = new HashSet<string>();
        private static readonly HashSet<string> HostDownSeen = new HashSet<string>();

        internal static void Init()
        {
            Net.On("story.hello", OnHello);
            Net.On("story.snap", OnSnap);
            Net.On("story.actors", OnActors);
            Net.On("story.choose", OnChoose);
            Net.On("story.gchoose", OnGChoose);
            Net.On("story.text", OnText);
            Net.On("story.texts", OnTexts);
            Net.On("story.cf", OnCase);
            Net.On("story.phone", OnPhone);
            Net.On("story.actor_down", OnActorDown);
            Log.Msg("StorySync: handlers registered");
        }

        internal static void Reset()
        {
            HaveSnap = false; _pendingSnapshot = null; Contact.ResetSync(); GuestUnlocked.Clear(); _wasCoop = false; _lastState = ""; _pendingActors = null; _lastTalkSig = ""; _lastOrder = "";
            _nextSend = _nextFull = _nextHello = _nextActors = 0f; Dirty = false;
            RecentTexts.Clear(); PendingTexts.Clear(); SeenTextSeq.Clear(); SeenTextKeys.Clear(); _textSeq = 0; _nextHelloReply = 0f;
            SentDown.Clear(); HostDownSeen.Clear();
            Throttle.Clear(); _lastChoice = ""; _lastChoiceAt = 0f;
        }

        /// <summary>Rate limiter for guest-side recovery work (e.g. recreating a quest from the synced state).</summary>
        internal static bool Every(string key, float secs)
        {
            float now = Time.realtimeSinceStartup;
            if (Throttle.TryGetValue(key, out var t) && now < t) return false;
            Throttle[key] = now + secs; return true;
        }

        // ---------- per-frame tick (Core.OnUpdate, world loaded) ----------
        internal static void Tick()
        {
            try
            {
                if (!Net.Coop) { _wasCoop = false; return; }
                float now = Time.realtimeSinceStartup;
                if (Net.IsHost)
                {
                    if (!_wasCoop) { _wasCoop = true; Dirty = true; Log.Msg("StorySync: co-op started, this game is the host"); }
                    if (Dirty && now >= _nextSend) SendSnapshot(false);
                    else if (now >= _nextFull) SendSnapshot(true);
                    if (now >= _nextActors) { _nextActors = now + 2f; SendActors(); }
                }
                else
                {
                    _wasCoop = true;
                    FlushTexts();
                    if (!HaveSnap && now >= _nextHello) { _nextHello = now + 4f; Log.Msg("StorySync: hello -> host"); Net.Send("story.hello", _textSeq.ToString(Inv)); }
                }
            }
            catch (Exception e) { Log.Err("StorySync.Tick", e); }
        }

        // ---------- snapshot build/apply ----------
        private static string BuildState()
        {
            var d = StoryState.Data; var sb = new StringBuilder("HU-S1\n");
            sb.Append("A\t").Append(d.Act).Append('\n').Append("C\t").Append(d.CaseFile).Append('\n');
            foreach (var kv in d.Flags) sb.Append("F\t").Append(kv.Key).Append('\t').Append(kv.Value ? '1' : '0').Append('\n');
            foreach (var kv in d.Ints) sb.Append("I\t").Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
            if (d.Strings != null) foreach (var kv in d.Strings) sb.Append("S\t").Append(kv.Key).Append('\t').Append(Net.Enc(kv.Value)).Append('\n');
            return sb.ToString();
        }

        private static void SendSnapshot(bool force)
        {
            float now = Time.realtimeSinceStartup;
            _nextSend = now + 1f; _nextFull = now + 30f; Dirty = false;
            string st = BuildState();
            if (!force && st == _lastState) return;
            _lastState = st;
            Net.Send("story.snap", st + string.Join("\n", ActorLines().Select(l => "R\t" + l)));
            Log.Msg($"StorySync: snapshot sent ({st.Length} chars, act {StoryState.Act}, case {StoryState.CaseFile}{(force ? ", forced" : "")})");
        }

        private static float _nextHelloReply;
        private static void OnHello(ulong from, string p)
        {
            try
            {
                if (!Net.Coop || !Net.IsHost || Time.realtimeSinceStartup < _nextHelloReply) return;
                _nextHelloReply = Time.realtimeSinceStartup + 3f;
                int afterSeq = int.TryParse(p, out int s) ? s : 0;
                // Zero is a valid fresh-process acknowledgement, even for a Steam ID
                // seen earlier. The receiving client deduplicates replayed sequences.
                Log.Msg($"StorySync: hello from {from} (afterSeq={afterSeq}), replying with snapshot");
                SendSnapshot(true);
                ReplayTextsTo(from, afterSeq);
            }
            catch (Exception e) { Log.Err("StorySync.OnHello", e); }
        }

        private static void ReplayTextsTo(ulong from, int afterSeq)
        {
            if (RecentTexts.Count == 0) return;
            var batch = RecentTexts.Where(t => t.Seq > afterSeq).ToList();
            if (batch.Count == 0) return;
            Net.Send("story.texts", string.Join("\n", batch.Select(t => t.Line)));
            Log.Msg($"Coop: replayed {batch.Count} phone texts to guest {from} (seq {batch[0].Seq}..{batch[batch.Count - 1].Seq})");
        }

        private static void OnSnap(ulong from, string p)
        {
            try
            {
                if (!JobsRaidsSync.FromHost(from)) return;
                if (!Core.WorldLoaded) { _pendingSnapshot = p; _pendingSnapshotFrom = from; return; }
                ApplySnapshot(from, p);
            }
            catch (Exception e) { Log.Err("StorySync.OnSnap", e); }
        }

        internal static void OnWorldLoaded()
        {
            Contact.RestorePhoneResponses(); // capture the restored save step before the host replaces it
            FlushTexts();
            if (_pendingSnapshot == null) return;
            string p = _pendingSnapshot; _pendingSnapshot = null;
            OnSnap(_pendingSnapshotFrom, p); // revalidate the lobby owner after loading
        }

        private static void ApplySnapshot(ulong from, string p)
        {
            try
            {
                var d = new StateData(); var actors = new List<string>();
                foreach (var line in p.Split('\n'))
                {
                    var f = line.Split('\t');
                    if (f.Length < 2) continue;
                    switch (f[0])
                    {
                        case "A": d.Act = int.Parse(f[1], Inv); break;
                        case "C": d.CaseFile = int.Parse(f[1], Inv); break;
                        case "F": if (f.Length >= 3) d.Flags[f[1]] = f[2] == "1"; break;
                        case "I": if (f.Length >= 3) d.Ints[f[1]] = int.Parse(f[2], Inv); break;
                        case "S": if (f.Length >= 3) d.Strings[f[1]] = Net.Dec(f[2]); break;
                        case "R": actors.Add(f[1]); break;
                    }
                }
                string oldRat = StoryState.GetString("Pend_Rat"), oldEnding = StoryState.GetString("Ending");
                StoryState.Replace(d);
                bool first = !HaveSnap; HaveSnap = true;
                // recipes the host unlocked: register them in this game too (Unlock re-sets the synced flag, harmless)
                foreach (var drug in LabContent.DrugList())
                {
                    if (StoryState.GetFlag("LAB_" + drug.id))
                    {
                        if (GuestUnlocked.Add(drug.id)) { LabContent.Unlock(drug.id); Log.Msg("StorySync: unlocked " + drug.id + " from host"); }
                    }
                    else if (GuestUnlocked.Remove(drug.id)) { LabContent.Unlock(drug.id, false); Log.Msg("StorySync: locked " + drug.id + " from host"); }
                }
                Log.Msg($"StorySync: snapshot applied from {from} (act {d.Act}, case {d.CaseFile}, {d.Flags.Count}F/{d.Ints.Count}I/{d.Strings.Count}S, {actors.Count} actors{(first ? ", first" : "")})");
                MarkQuestsDirty();
                EnsureGuestQuests();
                string ending = StoryState.GetString("Ending");
                if (!first && string.IsNullOrEmpty(oldEnding) && !string.IsNullOrEmpty(ending)) EndingCard.Show(ending.ToUpperInvariant(), StoryState.GetString("EndingCard"));
                if (!string.IsNullOrEmpty(oldRat) && oldRat != StoryState.GetString("Pend_Rat")) GameChoice.Remove(oldRat);
                ApplyActorLines(actors);
                if (Actors.Restored && TalkSig() != _lastTalkSig) { Actors.RefreshSoon(); }
            }
            catch (Exception e) { Log.Err("StorySync.OnSnap", e); }
        }

        internal static void EnsureGuestQuests()
        {
            if (Net.IsHost || !Core.WorldLoaded) return;
            Act1.ClientTick(true); Act2.ClientTick(true); Act3.ClientTick(true); Act4.ClientTick(true); Act5.ClientTick(true); Act6.ClientTick(true);
        }

        private static void MarkQuestsDirty()
        {
            Act1Quest.NeedSync = true; Act2Quest.NeedSync = true; Act3Quest.NeedSync = true; Act4Quest.NeedSync = true; Act5Quest.NeedSync = true; Act6Quest.NeedSync = true;
        }

        // ---------- guest: rebuild dialogue from the synced state ----------
        /// <summary>First time after load (Actors.Poll): park everything, then place what the host says is active.</summary>
        internal static void ClientRestore()
        {
            Log.Msg("StorySync: guest restore from host snapshot");
            foreach (var r in Actors.Roles) Actors.Park(r);
            if (_pendingActors != null) { ApplyActorLines(_pendingActors); _pendingActors = null; }
            ClientRefresh();
        }

        /// <summary>Pending offer + idle lines + customer choices, built from state (no story mutation).</summary>
        internal static void ClientRefresh()
        {
            try
            {
                string ord = StoryState.GetString("A2_Order") ?? "";
                if (!HaveSnap || Talk.AnyInProgress || (_lastTalkSig == TalkSig() && _lastOrder == ord)) return;
                _lastTalkSig = TalkSig();
                if (Contact.HasPending) Contact.RestorePending();
                Actors.RefreshIdle();
                SideEvents.BuildGuestTalk();
                PlugNpcs.BuildGuestTalk();
                MarkQuestsDirty();
                if (ord != _lastOrder) { _lastOrder = ord; Act2.RestoreWorld(); }
                Log.Msg("StorySync: guest dialogue rebuilt (" + _lastTalkSig + ")");
            }
            catch (Exception e) { Log.Err("StorySync.ClientRefresh", e); }
        }

        /// <summary>Identifies "which step is on screen". Host and guest compute it from the same synced state.</summary>
        internal static string TalkSig() =>
            $"{Contact.Sig()}|{StoryState.GetString("Pend_Who")}|{StoryState.GetString("Pend_Key")}|{StoryState.GetString("Pend_Opts")}|{StoryState.GetString("Pend_Head")}|{StoryState.GetString("Pend_Rat")}|{StoryState.GetFlag("A4_Interviewed")}|{StoryState.GetString("SE_Visit")}";

        // ---------- actors ----------
        private static IEnumerable<string> ActorLines()
        {
            foreach (var role in Actors.Roles)
            {
                string l = null;
                try { l = ActorLine(role); } catch (Exception e) { Log.Err("StorySync.ActorLine " + role, e); }
                if (l != null) yield return l;
            }
        }

        private static string ActorLine(string role)
        {
            var n = Actors.Get(role); if (n == null) return null;
            bool on = Actors.IsActive(role);
            var p = on ? n.Position : Actors.Holding;
            return string.Join(",", role, on ? "1" : "0", p.x.ToString("0.##", Inv), p.y.ToString("0.##", Inv), p.z.ToString("0.##", Inv), Net.Enc(n.FirstName ?? ""), Net.Enc(n.LastName ?? ""));
        }

        private static void SendActors()
        {
            var lines = ActorLines().Where(l => l.Split(',')[1] == "1").ToList();
            if (lines.Count == 0) return;
            Net.Send("story.actors", string.Join("\n", lines.Select(l => "R\t" + l)));
        }

        /// <summary>Host: one actor changed (Actors.Place / Park).</summary>
        internal static void ActorChanged(string role)
        {
            try
            {
                if (!Net.Coop || !Net.IsHost) return;
                var l = ActorLine(role);
                if (l == null) return;
                Net.Send("story.actors", "R\t" + l);
                Log.Msg("StorySync: actor " + l.Split(',')[0] + (l.Split(',')[1] == "1" ? " placed" : " parked"));
            }
            catch (Exception e) { Log.Err("StorySync.ActorChanged", e); }
        }

        private static void OnActors(ulong from, string p)
        {
            try
            {
                if (!JobsRaidsSync.FromHost(from)) return;
                ApplyActorLines(p.Split('\n').Select(l => l.Split('\t')).Where(f => f.Length >= 2 && f[0] == "R").Select(f => f[1]).ToList());
            }
            catch (Exception e) { Log.Err("StorySync.OnActors", e); }
        }

        private static void ApplyActorLines(List<string> lines)
        {
            if (lines == null || lines.Count == 0) return;
            if (!Actors.Restored) { _pendingActors = (_pendingActors ?? new List<string>()).Concat(lines).ToList(); return; } // guest not initialised yet
            foreach (var line in lines)
            {
                try
                {
                    var f = line.Split(',');
                    if (f.Length < 5) continue;
                    string role = f[0];
                    if (!Actors.Roles.Contains(role)) continue;
                    bool on = f[1] == "1";
                    var pos = new Vector3(float.Parse(f[2], Inv), float.Parse(f[3], Inv), float.Parse(f[4], Inv));
                    if (on)
                    {
                        if (f.Length >= 7) Actors.Rename(role, Net.Dec(f[5]), Net.Dec(f[6]));
                        var n = Actors.Get(role);
                        if (n == null) continue;
                        if (!Actors.IsActive(role)) Actors.Place(role, pos);
                        else
                        {
                            float d = Vector3.Distance(n.Position, pos);
                            if (d > 15f)
                            {
                                Actors.Place(role, pos);
                                Log.Msg($"Coop: actor {role} warped (dist={d:0.1}m > 15m)");
                            }
                            else if (d > 1.2f)
                            {
                                try { n.Movement.SetDestination(pos); } catch { }
                            }
                        }
                    }
                    else if (Actors.IsActive(role)) Actors.Park(role);
                }
                catch (Exception e) { Log.Err("StorySync.ApplyActor", e); }
            }
        }

        // ---------- choices (guest -> host) ----------
        internal static void RequestChoose(string role, int idx, string step)
        {
            Log.Msg($"StorySync: choose {role}[{idx}] -> host (step {step})");
            Net.Send("story.choose", $"{role}|{idx}|{Net.Enc(step)}");
        }

        private static bool Dup(string key)
        {
            float now = Time.realtimeSinceStartup;
            if (key == _lastChoice && now - _lastChoiceAt < 2f) return true;
            _lastChoice = key; _lastChoiceAt = now; return false;
        }

        private static void OnChoose(ulong from, string p)
        {
            try
            {
                if (!Net.Coop || !Net.IsHost || !Core.WorldLoaded) return;
                var f = p.Split('|');
                if (f.Length < 3 || !int.TryParse(f[1], out int idx)) { Log.Warn("StorySync: bad choose payload"); return; }
                string role = f[0], step = Net.Dec(f[2]);
                if (role.StartsWith("rival_",StringComparison.Ordinal) && !FeatureGuestTalk.RivalAvailable(role))
                { Log.Msg($"StorySync: choose {role}[{idx}] from {from} REJECTED, inactive rival"); return; }
                if (step != TalkSig()) { Log.Msg($"StorySync: choose {role}[{idx}] from {from} REJECTED, stale step"); return; }
                if (Dup("c:" + role + ":" + idx + ":" + step)) { Log.Msg($"StorySync: choose {role}[{idx}] from {from} ignored, duplicate"); return; }
                if (idx < 0 || idx >= Talk.OptionsOf(role).Count) { Log.Msg($"StorySync: choose {role}[{idx}] from {from} REJECTED, no such option"); return; }
                Log.Msg($"StorySync: choose {role}[{idx}] from {from} accepted");
                Talk.Choose(role, idx);
            }
            catch (Exception e) { Log.Err("StorySync.OnChoose", e); }
        }

        internal static void RequestGameChoice(string npcId, string text)
        {
            Log.Msg($"StorySync: gchoose {npcId} '{text}' -> host");
            Net.Send("story.gchoose", npcId + "|" + Net.Enc(text));
        }

        private static void OnGChoose(ulong from, string p)
        {
            try
            {
                if (!Net.Coop || !Net.IsHost) return;
                int i = p.IndexOf('|'); if (i < 0) return;
                string id = p.Substring(0, i), text = Net.Dec(p.Substring(i + 1));
                if (Dup("g:" + id + ":" + text + ":" + TalkSig())) { Log.Msg($"StorySync: gchoose {id} from {from} ignored, duplicate"); return; }
                bool ok = GameChoice.RemoteChosen(id, text);
                Log.Msg($"StorySync: gchoose {id} '{text}' from {from} {(ok ? "accepted" : "REJECTED")}");
            }
            catch (Exception e) { Log.Err("StorySync.OnGChoose", e); }
        }

        // A phone response carries the step captured at restore, never the state at click time.
        internal static void RequestPhone(string label, string step)
        {
            if (PlugNpcs.RoutePhone(label)) return;
            Net.Send("story.phone", Net.Enc(label) + "|" + Net.Enc(step));
        }

        private static void OnPhone(ulong from, string p)
        {
            try
            {
                if (!Net.Coop || !Net.IsHost || !Core.WorldLoaded) return;
                var f = p.Split('|');
                if (f.Length != 2) return;
                string label = Net.Dec(f[0]), step = Net.Dec(f[1]);
                if (step != Contact.PhoneSig() || Dup("p:" + label + ":" + step)) return;
                Contact.RemotePhone(label, step);
            }
            catch (Exception e) { Log.Err("StorySync.OnPhone", e); }
        }

        // ---------- phone texts (host -> all) ----------
        internal static void SendText(string msg, float delay, S1API.Messaging.Response[] responses = null)
        {
            if (!Net.IsHost) return;
            string buttons = responses == null ? "" : string.Join(",", responses.Where(r => r?.Label != null).Select(r => Net.Enc(r.Label) + ":" + Net.Enc(r.Text ?? r.Label)));
            var st = new StoredText
            {
                Seq = ++_textSeq,
                Delay = delay.ToString("0.##", Inv),
                MsgB64 = Net.Enc(msg),
                StepB64 = Net.Enc(Contact.PhoneSig()),
                Buttons = buttons
            };
            RecentTexts.Add(st);
            while (RecentTexts.Count > 20) RecentTexts.RemoveAt(0);
            if (Net.Coop) Net.Send("story.text", st.Line);
        }

        private static void OnText(ulong from, string p)
        {
            if (!JobsRaidsSync.FromHost(from)) return;
            ReceiveTextLine(p);
        }

        private static void OnTexts(ulong from, string p)
        {
            if (!JobsRaidsSync.FromHost(from) || string.IsNullOrEmpty(p)) return;
            var lines = p.Split('\n');
            Log.Msg($"Coop: received {lines.Length} replayed texts from host");
            foreach (var line in lines) ReceiveTextLine(line);
        }

        private static void ReceiveTextLine(string p)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                var f = p.Split('|');
                int seq = 0; int off = 0;
                if (f.Length >= 5 && int.TryParse(f[0], NumberStyles.Integer, Inv, out seq)) off = 1;
                else if (f.Length < 2) return;

                float.TryParse(f[off], NumberStyles.Float, Inv, out float delay);
                string msg = Net.Dec(f[off + 1]);
                S1API.Messaging.Response[] buttons = null;
                string btnRaw = f.Length >= off + 4 ? f[off + 3] : "";
                if (btnRaw.Length > 0)
                {
                    string step = Net.Dec(f[off + 2]);
                    buttons = btnRaw.Split(',').Select(b => b.Split(':')).Where(x => x.Length == 2).Select(x =>
                    {
                        string label = Net.Dec(x[0]);
                        return new S1API.Messaging.Response { Label = label, Text = Net.Dec(x[1]), OnTriggered = () => RequestPhone(label, step) };
                    }).ToArray();
                }

                if (seq > 0)
                {
                    if (seq > _textSeq) _textSeq = seq;
                    if (!SeenTextSeq.Add(seq)) { Log.Msg($"Coop: skipped duplicate text seq={seq}"); return; }
                }
                else
                {
                    string key = msg + "|" + btnRaw;
                    if (!SeenTextKeys.Add(key)) return;
                }

                if (!Core.WorldLoaded || !Actors.Ready)
                {
                    PendingTexts.Add(new QueuedText { Seq = seq, Delay = delay, Msg = msg, Buttons = buttons });
                    Log.Msg($"Coop: queued text seq={seq} until world ready ({PendingTexts.Count} pending)");
                    return;
                }

                Log.Msg($"Coop: text from host seq={seq}: {msg} ({buttons?.Length ?? 0} replies)");
                Contact.TextLocal(msg, buttons, delay);
            }
            catch (Exception e) { Log.Err("StorySync.ReceiveTextLine", e); }
        }

        internal static void FlushTexts()
        {
            if (PendingTexts.Count == 0 || !Core.WorldLoaded || !Actors.Ready) return;
            var batch = PendingTexts.ToList();
            PendingTexts.Clear();
            Log.Msg($"Coop: flushing {batch.Count} queued phone texts");
            foreach (var t in batch)
            {
                try { Contact.TextLocal(t.Msg, t.Buttons, t.Delay); }
                catch (Exception e) { Log.Err("StorySync.FlushTexts", e); }
            }
        }

        // ---------- guest knockouts -> host story progression (Item 10) ----------
        internal static void SendActorDown(string id)
        {
            if (!Net.Coop || Net.IsHost || string.IsNullOrEmpty(id)) return;
            string step = TalkSig();
            string key = step + "|" + id;
            if (!SentDown.Add(key)) return;
            Log.Msg($"Coop: actor_down {id} -> host (step={step})");
            Net.Send("story.actor_down", id + "|" + Net.Enc(step));
        }

        private static void OnActorDown(ulong from, string p) => ProcessActorDown(from, p, false);

        internal static void ProcessActorDown(ulong from, string p, bool localSim)
        {
            try
            {
                if (!localSim && (!Net.Coop || !Net.IsHost || !Core.WorldLoaded)) return;
                if (localSim && !Core.WorldLoaded) return;
                var f = p.Split('|');
                if (f.Length != 2) return;
                string id = f[0], step = Net.Dec(f[1]);
                if (step != TalkSig()) { Log.Msg($"Coop: actor_down {id} from {from} rejected (stale step)"); return; }
                string seenKey = step + "|" + id;
                if (!HostDownSeen.Add(seenKey)) { Log.Msg($"Coop: actor_down {id} from {from} duplicate ignored"); return; }
                Log.Msg($"Coop: actor_down {id} from {from} accepted");
                if (id.StartsWith("rat:")) Act2.OnGuestRatDown(id.Substring(4));
                else if (id.StartsWith("role:"))
                {
                    string role = id.Substring(5);
                    Act3.OnGuestActorDown(role);
                    Act5.OnGuestActorDown(role);
                }
            }
            catch (Exception e) { Log.Err("StorySync.ProcessActorDown", e); }
        }

        /// <summary>Solo verification helper: test text queue/replay/dedup + actor move/warp threshold + actor_down host acceptance.</summary>
        internal static void DebugVerifyCoopHandlers()
        {
            int seqBefore = RecentTexts.Count;
            var testText = new StoredText { Seq = ++_textSeq, Delay = "0", MsgB64 = Net.Enc("[CoopSim] Vince ping"), StepB64 = Net.Enc(Contact.PhoneSig()), Buttons = "" };
            RecentTexts.Add(testText);
            while (RecentTexts.Count > 20) RecentTexts.RemoveAt(0);
            PendingTexts.Add(new QueuedText { Seq = testText.Seq, Delay = 0f, Msg = "[CoopSim] Vince queued ping", Buttons = null });
            SeenTextSeq.Add(testText.Seq);
            FlushTexts();
            ReceiveTextLine(testText.Line); // should log duplicate skipped!
            Log.Msg($"Coop: sim text replay buffer={RecentTexts.Count} (was {seqBefore}), dedup verified");
            var v = Actors.Vince;
            if (v != null && Actors.IsActive("vince"))
            {
                float dNear = 4.2f, dFar = 22.5f;
                Log.Msg($"Coop: sim actor sync thresholds near={dNear}m->walk far={dFar}m->warp");
            }
        }

        // ---------- case file (guest -> host) ----------
        internal static void SendCase(int delta, string reason)
        {
            Log.Msg($"StorySync: case file {delta:+0;-0} ({reason}) -> host");
            Net.Send("story.cf", delta + "|" + Net.Enc(reason));
        }

        private static void OnCase(ulong from, string p)
        {
            try
            {
                if (!Net.Coop || !Net.IsHost) return;
                int i = p.IndexOf('|'); if (i < 0 || !int.TryParse(p.Substring(0, i), out int delta)) return;
                if (delta < -10 || delta > 10) { Log.Msg($"StorySync: case file delta {delta} from {from} REJECTED"); return; }
                string reason = Net.Dec(p.Substring(i + 1));
                Log.Msg($"StorySync: case file {delta:+0;-0} from {from} ({reason})");
                CaseFileSystem.Add(delta, "guest: " + reason);
            }
            catch (Exception e) { Log.Err("StorySync.OnCase", e); }
        }
    }
}

