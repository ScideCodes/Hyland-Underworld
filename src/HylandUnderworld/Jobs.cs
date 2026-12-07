using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Console;
using S1API.Entities.Equippables;
using S1API.Quests;
using S1API.Quests.Constants;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>One quest class per job: S1API restores quests by type, and each job runs at most once per run.</summary>
    public abstract class JobQuest : Quest
    {
        protected abstract string JobId { get; }
        protected override string Title => Jobs.TitleOf(JobId);
        protected override string Description => Jobs.DescOf(JobId);
        internal QuestEntry Entry;

        protected override void OnCreated()
        {
            base.OnCreated();
            Entry = AddEntry(Jobs.EntryText.Length > 0 ? Jobs.EntryText : "Hear them out");
            Jobs.Bind(JobId, this);
        }
    }
    public sealed class JobChemistQuest : JobQuest { protected override string JobId => "chemist"; }
    public sealed class JobReporterQuest : JobQuest { protected override string JobId => "reporter"; }
    public sealed class JobHeistQuest : JobQuest { protected override string JobId => "heist"; }
    public sealed class JobCopycatQuest : JobQuest { protected override string JobId => "copycat"; }
    public sealed class JobDebtQuest : JobQuest { protected override string JobId => "debt"; }
    public sealed class JobCourierQuest : JobQuest { protected override string JobId => "courier"; }
    public sealed class JobSkimQuest : JobQuest { protected override string JobId => "skim"; }
    public sealed class JobWitnessQuest : JobQuest { protected override string JobId => "witness"; }
    public sealed class JobHijackQuest : JobQuest { protected override string JobId => "hijack"; }
    public sealed class JobTaxQuest : JobQuest { protected override string JobId => "tax"; }
    public sealed class JobRookieQuest : JobQuest { protected override string JobId => "rookie"; }
    public sealed class JobFightQuest : JobQuest { protected override string JobId => "fight"; }

    /// <summary>
    /// Side jobs: multi-step story arcs between the acts. Each run draws one job per act (2-5) from the pool,
    /// avoiding the last runs' jobs; names, places, money, lines and twists are seeded per run.
    /// A job is a small state machine: Enter(step) places bodies / dialogue / waypoint and is safe to call again after a load.
    /// </summary>
    internal static class Jobs
    {
        internal static readonly string[] Ids = { "chemist", "reporter", "heist", "copycat", "debt", "courier", "skim", "witness", "hijack", "tax", "rookie", "fight" };
        private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            { "chemist", "The Chemist" }, { "reporter", "Front Page" }, { "heist", "Stolen Goods" },
            { "copycat", "Copycat" }, { "debt", "Bad Debt" }, { "courier", "The Package" },
            { "skim", "Skimming" }, { "witness", "The Witness" }, { "hijack", "Hijack" },
            { "tax", "Cartel Tax" }, { "rookie", "The Rookie" }, { "fight", "Fight Night" },
        };
        internal static IEnumerable<string> AllTitles => Titles.Values;
        internal static bool IsJobTitle(string t) => t != null && Titles.ContainsValue(t);
        internal static string TitleOf(string id) => Titles.TryGetValue(id, out var t) ? t : "Side Job";
        internal static string DescOf(string id) => id switch
        {
            "chemist" => "A chemist with a formula nobody else in Hyland has.",
            "reporter" => "A reporter is writing about you.",
            "heist" => "Someone hit your stash. Get it back.",
            "copycat" => "Someone is selling junk under your name.",
            "debt" => "A customer owes you money.",
            "courier" => "A package, a drop point, no questions.",
            "skim" => "One of your runners is skimming.",
            "witness" => "Someone saw you deal and is ready to testify.",
            "hijack" => "A tip about a rival shipment.",
            "tax" => "The cartel wants a cut of your business.",
            "rookie" => "A kid wants to work for you.",
            "fight" => "An underground fight ring, cash on the line.",
            _ => "A side job.",
        };

        // ---------- saved state ----------
        private static string Active { get => StoryState.GetString("J_Active") ?? ""; set => StoryState.SetString("J_Active", value); }
        private static int Step { get => StoryState.GetInt("J_Step"); set => StoryState.SetInt("J_Step", value); }
        private static int Due { get => StoryState.GetInt("J_Due"); set => StoryState.SetInt("J_Due", value); }
        internal static string EntryText { get => StoryState.GetString("J_Entry") ?? ""; private set => StoryState.SetString("J_Entry", value); }
        private static string Thugs { get => StoryState.GetString("J_Thugs") ?? ""; set => StoryState.SetString("J_Thugs", value); }
        private static int Clock => StoryState.GetInt("SE_Clock");
        internal static bool Busy => Active.Length > 0;
        internal static string NetStep => Run.Seed + ":" + Active + ":" + Step;

        // ---------- runtime ----------
        private static JobQuest _q; private static string _qId;
        internal static S1API.Quests.Quest CurrentQuest(string title) => _q != null && TitleOf(_qId ?? "") == title ? _q : null;
        private static bool _entered; private static float _parkAt = -1f, _nextPoll;
        private static Vector3? _poi;

        internal static void ResetRuntime() { JobsRaidsSync.Reset(); _q = null; _qId = null; _entered = false; _parkAt = -1f; _poi = null; }
        internal static void Bind(string id, JobQuest q) { if (id == Active) { _q = q; _qId = id; SyncQuest(); } }

        // ---------- money / names, seeded per run ----------
        private static int Val(string id, int lo, int hi, int step)
        {
            int v = Variants.Num("J." + id + ".v", lo, hi, step);
            return (int)(Math.Round(v * (1.0 + 0.25 * Math.Max(0, StoryState.Act - 2)) / 10.0) * 10);
        }
        private static readonly string[] Chemists = { "Okafor", "Lindgren", "Moreau", "Petrov", "Halloran", "Vasquez" };
        private static readonly string[] Reporters = { "Nadia Kerr", "Tom Adeyemi", "Ruth Calloway", "Sam Whitfield", "Ines Duarte" };
        private static readonly string[] Cooks = { "Dutch", "Moss", "Little Ray", "Ginger", "Tank", "Smiles" };
        private static readonly string[] Debtors = { "Gus Ferrell", "Marla Quinn", "Teddy Brooks", "Iris Mendel", "Benny Albright" };
        private static readonly string[] Clients = { "Mr. Vale", "Mrs. Okoro", "Fitch", "The Accountant", "Lorna Hale" };
        private static readonly string[] Runners = { "Jules", "Rocco", "Deshawn", "Mickey", "Ana", "Wes" };
        private static readonly string[] Witnesses = { "Harold Pike", "Doreen Walsh", "Kevin Moss", "Agnes Ruiz", "Paul Fenn" };
        private static readonly string[] Tipsters = { "Whisper", "Eddie Two-Phones", "Sparrow", "Lefty", "Nan" };
        private static readonly string[] Collectors = { "Mateo Ruiz", "Hector Vale", "Rolo Diaz", "Santi Cruz" };
        private static readonly string[] Rookies = { "Kid Danny", "Tyler", "Marco", "Shay", "Zeke" };
        private static readonly string[] Promoters = { "Big Lou", "Ma Kettle", "Vito", "The Ref" };
        private static readonly string[] Receivers = { "Cole", "Dima", "Jo", "Hatch", "Pike" };
        private static readonly (string id, string name)[] Drugs = { ("molly", "Molly"), ("tar", "Black Tar"), ("blotter", "Blotter") };

        private static string Name(string id) => id switch
        {
            "chemist" => "Dr. " + Variants.Pick("J.chem.name", Chemists),
            "reporter" => Variants.Pick("J.rep.name", Reporters),
            "copycat" => Variants.Pick("J.copy.name", Cooks),
            "debt" => Variants.Pick("J.debt.name", Debtors),
            "courier" => Variants.Pick("J.cour.name", Clients),
            "skim" => Variants.Pick("J.skim.name", Runners),
            "witness" => Variants.Pick("J.wit.name", Witnesses),
            "hijack" => Variants.Pick("J.hij.name", Tipsters),
            "tax" => Variants.Pick("J.tax.name", Collectors),
            "rookie" => Variants.Pick("J.rook.name", Rookies),
            "fight" => Variants.Pick("J.fight.name", Promoters),
            _ => "Stranger",
        };
        private static (string first, string last) Split(string full) { int i = full.IndexOf(' '); return i < 0 ? (full, "") : (full.Substring(0, i), full.Substring(i + 1)); }
        private static string DrugId => Variants.Pick("J.chem.drug", Drugs.Select(d => d.id).ToArray());
        private static string DrugName => Drugs.First(d => d.id == DrugId).name;

        // ---------- scheduling: one job per act 2-5 ----------
        internal static void OnHour()
        {
            if (!Net.IsHost) return;
            try
            {
                int act = StoryState.Act;
                if (act >= 2 && act <= 6 && !StoryState.GetFlag("J_Sched" + act))
                {
                    StoryState.SetFlag("J_Sched" + act, true);
                    var done = new HashSet<string>((StoryState.GetString("J_Done") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                    var plan = (StoryState.GetString("J_Plan") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    var taken = new HashSet<string>(done.Concat(plan.Select(p => p.Split('@')[0])));
                    // two jobs per act (one in Act 6): 9 of the 12 per run, order and timing seeded
                    for (int k = 0; k < (act == 6 ? 1 : 2); k++)
                    {
                        var free = Ids.Where(i => !taken.Contains(i)).ToArray();
                        if (free.Length == 0) break;
                        string id = Variants.Pick($"J.a{act}.{k}", free); // Variants avoids the last runs' pick for this slot
                        taken.Add(id);
                        int due = Clock + Variants.Rng($"J.due{act}.{k}").Next(5 + 24 * k, 31 + 24 * k);
                        plan.Add(id + "@" + due);
                        Log.Msg($"Jobs: act {act} slot {k} -> {id} at clock {due} (now {Clock})");
                    }
                    StoryState.SetString("J_Plan", string.Join(";", plan));
                }
                Royalty();
                if (Busy)
                {
                    if (Due > 0 && Clock >= Due) { Due = 0; Timeout(); }
                    return;
                }
                int hour = S1API.GameTime.TimeManager.CurrentTime / 100;
                if (hour < 8 || hour > 22) return;
                var q = (StoryState.GetString("J_Plan") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                var next = q.FirstOrDefault(p => int.TryParse(p.Split('@')[1], out int d) && d <= Clock);
                if (next == null) return;
                q.Remove(next); StoryState.SetString("J_Plan", string.Join(";", q));
                Start(next.Split('@')[0]);
            }
            catch (Exception e) { Log.Err("Jobs.OnHour", e); }
        }

        internal static bool Start(string id)
        {
            if (!Net.IsHost) return false;
            if (!Ids.Contains(id)) { Log.Msg("Jobs: unknown job. Options: " + string.Join(", ", Ids)); return false; }
            if (Busy) { Log.Msg("Jobs: already running " + Active); return false; }
            Active = id; Step = 0; Due = 0; Thugs = ""; EntryText = "";
            History.Record(Run.Seed, "J.fired." + id, "1");
            Log.Msg($"Jobs: start {id} ({TitleOf(id)})");
            _entered = false; // Poll enters step 0 once bodies are ready
            return true;
        }

        // ---------- per-frame ----------
        internal static void Poll()
        {
            try
            {
                JobsRaidsSync.Tick();
                if (!Net.IsHost) { PollClientQuest(); return; }
                float now = Time.realtimeSinceStartup;
                if (_parkAt > 0 && now >= _parkAt) { _parkAt = -1f; if (!ContactNeeded()) Actors.Park("contact"); }
                if (!Busy || !Core.WorldLoaded || !Actors.Restored || !QuestGuard.Ready || now < _nextPoll) return;
                _nextPoll = now + 0.5f;
                if (_q == null || _qId != Active) CreateQuest();
                if (!_entered) { _entered = true; Enter(Active, Step); }
                // fight steps: all thugs down = won
                var th = Thugs.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (th.Length > 0 && Actors.AllDown(th)) { Thugs = ""; Won(); return; }
                // delivery steps: walk up to the target spot
                if (_poi.HasValue && Active == "courier" && Step == 1 && Places.AnyPlayerNear(_poi.Value, 6f)) { _poi = null; Delivered(); }
            }
            catch (Exception e) { Log.Err("Jobs.Poll", e); }
        }

        // Presentation follows the authoritative J_* snapshot; never re-enter client job actions.
        private static void PollClientQuest()
        {
            if (!Core.WorldLoaded || !StorySync.HaveSnap || !QuestGuard.Ready) return;
            if (_q != null && _qId != Active)
            {
                if ((StoryState.GetString("J_Done") ?? "").Split(',').Contains(_qId)) CompleteClientQuest(_qId);
                _q = null; _qId = null; _poi = null;
            }
            if (!Busy) return;
            if (_q == null || _qId != Active) CreateQuest();
            SyncQuest();
        }

        internal static void CompleteClientQuest(string id)
        {
            if (Net.IsHost || _qId != id) return;
            try { if (_q?.Entry != null && _q.Entry.State != QuestState.Completed) _q.Entry.Complete(); }
            catch (Exception e) { Log.Err("Jobs client quest", e); }
        }

        private static bool ContactNeeded() => Busy && (Step == 0 || Thugs.Contains("contact") || (Active == "courier" && Step == 1));

        // ---------- quest ----------
        private static void CreateQuest()
        {
            string id = Active, title = TitleOf(id);
            try
            {
                Action<JobQuest> bind = q => { _q = q; _qId = id; SyncQuest(); };
                bool adopted = id switch
                {
                    "chemist" => QuestGuard.Adopt<JobChemistQuest>(title, bind),
                    "reporter" => QuestGuard.Adopt<JobReporterQuest>(title, bind),
                    "heist" => QuestGuard.Adopt<JobHeistQuest>(title, bind),
                    "copycat" => QuestGuard.Adopt<JobCopycatQuest>(title, bind),
                    "debt" => QuestGuard.Adopt<JobDebtQuest>(title, bind),
                    "skim" => QuestGuard.Adopt<JobSkimQuest>(title, bind),
                    "witness" => QuestGuard.Adopt<JobWitnessQuest>(title, bind),
                    "hijack" => QuestGuard.Adopt<JobHijackQuest>(title, bind),
                    "tax" => QuestGuard.Adopt<JobTaxQuest>(title, bind),
                    "rookie" => QuestGuard.Adopt<JobRookieQuest>(title, bind),
                    "fight" => QuestGuard.Adopt<JobFightQuest>(title, bind),
                    _ => QuestGuard.Adopt<JobCourierQuest>(title, bind),
                };
                if (adopted) { _qId = id; return; }
                switch (id)
                {
                    case "chemist": QuestManager.CreateQuest<JobChemistQuest>(); break;
                    case "reporter": QuestManager.CreateQuest<JobReporterQuest>(); break;
                    case "heist": QuestManager.CreateQuest<JobHeistQuest>(); break;
                    case "copycat": QuestManager.CreateQuest<JobCopycatQuest>(); break;
                    case "debt": QuestManager.CreateQuest<JobDebtQuest>(); break;
                    case "skim": QuestManager.CreateQuest<JobSkimQuest>(); break;
                    case "witness": QuestManager.CreateQuest<JobWitnessQuest>(); break;
                    case "hijack": QuestManager.CreateQuest<JobHijackQuest>(); break;
                    case "tax": QuestManager.CreateQuest<JobTaxQuest>(); break;
                    case "rookie": QuestManager.CreateQuest<JobRookieQuest>(); break;
                    case "fight": QuestManager.CreateQuest<JobFightQuest>(); break;
                    default: QuestManager.CreateQuest<JobCourierQuest>(); break;
                }
                _qId = id;
            }
            catch (Exception e) { Log.Err("Jobs.CreateQuest", e); }
        }

        private static void Entry(string text, Vector3? poi)
        {
            EntryText = text; _poi = poi;
            if (poi.HasValue) { StoryState.SetString("J_Poi", $"{poi.Value.x:0.00};{poi.Value.y:0.00};{poi.Value.z:0.00}"); } else StoryState.SetString("J_Poi", "");
            SyncQuest();
        }

        private static void SyncQuest()
        {
            try
            {
                var e = _q?.Entry; if (e == null) return;
                if (EntryText.Length > 0) e.Title = EntryText;
                var p = (StoryState.GetString("J_Poi") ?? "").Split(';');
                if (p.Length == 3 && float.TryParse(p[0], out var x) && float.TryParse(p[1], out var y) && float.TryParse(p[2], out var z)) { e.POIPosition = new Vector3(x, y, z); _poi = e.POIPosition; }
                if (e.State == QuestState.Inactive) e.Begin();
            }
            catch (Exception ex) { Log.Err("Jobs.SyncQuest", ex); }
        }

        // ---------- shared step helpers ----------
        private static Places.Spot MeetSpot(string key)
        {
            string vs = StoryState.GetString("VinceSpot");
            return Places.Pick("meet", "J." + key, s => s.Id == vs || Places.AnyPlayerNear(s.Pos, 20f));
        }

        /// <summary>Contact body waits at a meeting spot with a dialogue; the quest points there. Text from Vince only once per step.</summary>
        private static void Meet(string who, Places.Spot sp, string head, List<Talk.Opt> opts, string vinceKey, params object[] args)
        {
            var (f, l) = Split(who);
            if (!Actors.Place("contact", sp.Pos + new Vector3(1.5f, 0, 1.5f), false, sp.Pos)) { Log.Warn("Jobs: no contact body"); }
            Actors.Rename("contact", f, l);
            Talk.Set("contact", head, opts);
            JobsRaidsSync.JobTalk(head, opts);
            Entry($"Meet {who} at {sp.Name}", sp.Pos);
            Once(vinceKey, args);
        }

        private static void Once(string key, params object[] args)
        {
            if (key == null) return;
            string flag = $"J_T_{Active}_{Step}";
            if (StoryState.GetFlag(flag)) return;
            StoryState.SetFlag(flag, true);
            Contact.Text(Lines.Pick(key, args));
        }

        /// <summary>Hostile thugs at a stash spot; beating them all advances the job (Won). Uses whichever fighter bodies the acts are not using.</summary>
        private static void Fight(string key, int n, string who, int hours, string vinceKey, params object[] args)
        {
            var sp = Places.Pick("stash", "J." + key);
            var roles = Thugs.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (roles.Count == 0)
            {
                roles = new[] { "crew3", "ben2", "crew2", "ben1", "crew1" }.Where(r => !Actors.IsActive(r)).Take(n).ToList();
                if (roles.Count == 0) { Log.Warn("Jobs: no free fighters, retry next hour"); _entered = false; return; }
                Thugs = string.Join(",", roles);
                if (Due == 0) Due = Clock + hours;
            }
            for (int i = 0; i < roles.Count; i++)
            {
                Actors.Place(roles[i], sp.Pos + new Vector3(2f * i - 2f, 0, 1.5f * (i % 2)), true, sp.Pos);
                Actors.Rename(roles[i], new[] { "Knuckles", "Shiv", "Moe", "Rook", "Trey" }[(Clock + i) % 5], who);
                Actors.Arm(roles[i], i % 2 == 0 ? EquippablePath.Baton.ResourcePath : EquippablePath.Knife.ResourcePath);
            }
            Entry($"Deal with {who} at {sp.Name}", sp.Pos);
            Once(vinceKey, args);
        }

        private static void Wait(int hours, string text)
        {
            if (Due == 0) Due = Clock + hours;
            Entry(text, null);
        }

        private static void Go(int step) { Step = step; Due = 0; Thugs = ""; _entered = true; if (!ContactNeeded()) { Talk.Idle("contact", Lines.Pick("MEET.ack")); ParkSoon(); } Enter(Active, step); }
        private static void ParkSoon() => _parkAt = Time.realtimeSinceStartup + 6f;

        private static void Finish(string lineKey, params object[] args)
        {
            if (!Net.IsHost) return;
            string id = Active;
            JobsRaidsSync.JobFinished(id);
            try { if (_q?.Entry != null && _q.Entry.State != QuestState.Completed) _q.Entry.Complete(); } catch (Exception e) { Log.Err("Jobs.Finish quest", e); }
            var done = (StoryState.GetString("J_Done") ?? ""); StoryState.SetString("J_Done", done.Length == 0 ? id : done + "," + id);
            foreach (var r in Thugs.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) Actors.Park(r);
            Active = ""; Step = 0; Due = 0; Thugs = ""; EntryText = ""; StoryState.SetString("J_Poi", ""); _poi = null; _q = null; _qId = null;
            ParkSoon();
            if (lineKey != null) Contact.Text(Lines.Pick(lineKey, args), null, 2f);
            Log.Msg($"Jobs: {id} finished ({lineKey})");
        }

        private static bool Pay(int v) { if (!Net.IsHost) return false; if (Cash.Balance < v) return false; Cash.Change(-v); return true; }
        private static bool Roll2(string key, double p) => Roll.Win(Variants.Rng("J." + key + "." + Clock), p);
        // a choice only counts for the job/step that offered it (the contact keeps its old dialogue until re-set)
        private static Talk.Opt O(string text, Action act, string replyKey = null, params object[] args)
        {
            string id = Active; int st = Step;
            return new Talk.Opt { Text = text, Do = () => { if (Net.IsHost && Active == id && Step == st) act(); else Log.Msg($"Jobs: stale choice ignored: {text}"); }, Reply = replyKey == null ? null : Lines.Pick(replyKey, args) };
        }

        // ---------- the jobs ----------
        private static void Enter(string id, int step)
        {
            if (!Net.IsHost) return;
            try
            {
                Log.Msg($"Jobs: {id} step {step}");
                switch (id)
                {
                    case "chemist": Chemist(step); break;
                    case "reporter": Reporter(step); break;
                    case "heist": Heist(step); break;
                    case "copycat": Copycat(step); break;
                    case "debt": Debt(step); break;
                    case "courier": Courier(step); break;
                    case "skim": Skim(step); break;
                    case "witness": Witness(step); break;
                    case "hijack": Hijack(step); break;
                    case "tax": Tax(step); break;
                    case "rookie": Rookie(step); break;
                    case "fight": FightNight(step); break;
                }
            }
            catch (Exception e) { Log.Err("Jobs.Enter " + id, e); }
        }

        /// <summary>Step 0: buy / haggle / refuse a new drug formula. Twist: his old employers come for him (fight or lose him).</summary>
        private static void Chemist(int step)
        {
            string who = Name("chemist"); int v = Val("chem", 1500, 3000, 250);
            if (step == 0)
            {
                var sp = MeetSpot("chem.spot");
                void Bought(int price)
                {
                    LabBridge.Unlock(DrugId);
                    CaseFileSystem.Add(2, "bought a formula");
                    if (Roll2("chem.twist", Variants.Chance("J.chem.tw", 30, 50))) Go(1); else Finish("J.chem.done", DrugName);
                }
                Meet(who, sp, Lines.Pick("J.chem.head", DrugName, v), new List<Talk.Opt>
                {
                    O($"Buy the formula (${v:N0})", () => { if (!Pay(v)) { Contact.Text(Lines.Pick("J.short")); return; } Bought(v); }, "J.chem.r.buy"),
                    O("Haggle", () =>
                    {
                        int low = (int)(v * 0.6 / 10) * 10;
                        if (Roll2("chem.hag", 0.5) && Pay(low)) { Contact.Text(Lines.Pick("J.chem.hagwin", low)); Bought(low); }
                        else Finish("J.chem.walk", who);
                    }, "J.chem.r.hag"),
                    O("Not interested", () => Finish("J.chem.no", who), "J.chem.r.no"),
                }, "J.chem.vince", who, sp.Name);
            }
            else Fight("chem.fight", 2, "his old employers", 36, "J.chem.twist", who);
        }

        private static void Reporter(int step)
        {
            string who = Name("reporter"); int v = Val("rep", 600, 1200, 100);
            if (step == 0)
            {
                var sp = MeetSpot("rep.spot");
                Meet(who, sp, Lines.Pick("J.rep.head", v), new List<Talk.Opt>
                {
                    O($"Pay to kill the story (${v:N0})", () => { if (!Pay(v)) { Contact.Text(Lines.Pick("J.short")); return; } CaseFileSystem.Add(-5, "story killed"); Finish("J.rep.paid", who); }, "J.rep.r.pay"),
                    O($"Give them {Variants.CrewMid} instead", () =>
                    {
                        CaseFileSystem.Add(-8, "fed the press a rival");
                        if (Roll2("rep.blow", Variants.Chance("J.rep.bl", 25, 40))) { StoryState.SetFlag("J_RepBlow", true); Go(1); } else Finish("J.rep.fed", who);
                    }, "J.rep.r.feed"),
                    O("Threaten the reporter", () =>
                    {
                        CaseFileSystem.Add(4, "threatened a reporter");
                        if (Roll2("rep.scare", 0.5)) Finish("J.rep.scared", who); else Go(1);
                    }, "J.rep.r.threat"),
                }, "J.rep.vince", who, sp.Name);
            }
            else Wait(24, "Wait for the morning paper (next day)");
        }

        private static void Heist(int step)
        {
            int v = Val("heist", 800, 1600, 100);
            if (step == 0)
            {
                if (!StoryState.GetFlag("J_HeistLost")) { StoryState.SetFlag("J_HeistLost", true); Cash.Change(-Math.Min(v / 2, (int)Cash.Balance)); }
                Fight("heist.spot", Variants.Num("J.heist.n", 2, 3), "the thieves", 36, "J.heist.hit", v / 2, Places.Pick("stash", "J.heist.spot").Name);
            }
        }

        private static void Copycat(int step)
        {
            string who = Name("copycat"); int v = Val("copy", 150, 300, 25);
            var sp = MeetSpot("copy.spot");
            if (step == 0)
            {
                Meet(who, sp, Lines.Pick("J.copy.head", v), new List<Talk.Opt>
                {
                    O($"Partner up (${v:N0}/day)", () => { Income("J.copy", 3, v, 0); Finish("J.copy.partner", who); }, "J.copy.r.partner"),
                    O("Run him out of town", () => { Actors.SetHostile("contact", true); Actors.AttackPlayer("contact"); Go(1); }, "J.copy.r.run"),
                    O("Tip off the cops", () => { CaseFileSystem.Add(-6, "tipped off the cops"); Finish("J.copy.tip", who); }, "J.copy.r.tip"),
                }, "J.copy.vince", who, sp.Name);
            }
            else
            {
                Actors.Place("contact", sp.Pos + new Vector3(1.5f, 0, 1.5f), true, sp.Pos); Actors.Rename("contact", Split(who).first, Split(who).last);
                Thugs = "contact"; if (Due == 0) Due = Clock + 12;
                Entry($"Run {who} out of {sp.Name}", sp.Pos);
            }
        }

        private static void Debt(int step)
        {
            string who = Name("debt"); int v = Val("debt", 300, 900, 50);
            var sp = MeetSpot("debt.spot");
            if (step == 0)
            {
                Meet(who, sp, Lines.Pick("J.debt.head", v), new List<Talk.Opt>
                {
                    O("Pay up. Now.", () =>
                    {
                        if (Roll2("debt.pay", Variants.Chance("J.debt.p", 55, 75))) { Cash.Change(v); Finish("J.debt.paid", who, v); }
                        else { Actors.SetHostile("contact", true); Actors.AttackPlayer("contact"); Go(1); }
                    }, "J.debt.r.lean"),
                    O("Take product instead", () => { Cash.Change(v / 2); Finish("J.debt.product", who, v / 2); }, "J.debt.r.product"),
                    O("Forget it", () => Go(2), "J.debt.r.forgive"),
                }, "J.debt.vince", who, sp.Name);
            }
            else if (step == 1) { Actors.Place("contact", sp.Pos + new Vector3(1.5f, 0, 1.5f), true, sp.Pos); Actors.Rename("contact", Split(who).first, Split(who).last); Thugs = "contact"; if (Due == 0) Due = Clock + 6; Entry($"Get the money from {who}", sp.Pos); }
            else Wait(24, "See if the favour comes back (next day)");
        }

        private static void Courier(int step)
        {
            string who = Name("courier"); int v = Val("cour", 500, 1200, 100);
            if (StoryState.GetFlag("J_CourDouble")) v *= 2;
            var a = MeetSpot("cour.a");
            if (step == 0)
            {
                Meet(who, a, Lines.Pick("J.cour.head", v), new List<Talk.Opt>
                {
                    O("Take the job", () => Go(1), "J.cour.r.take"),
                    O("Ask what's inside", () =>
                    {
                        if (Roll2("cour.ask", 0.5)) { StoryState.SetFlag("J_CourDouble", true); Contact.Text(Lines.Pick("J.cour.double", v * 2)); Go(1); }
                        else Finish("J.cour.nosy", who);
                    }, "J.cour.r.ask"),
                    O("Pass", () => Finish("J.cour.pass", who), "J.cour.r.pass"),
                }, "J.cour.vince", who, a.Name);
            }
            else
            {
                var b = Places.Pick("meet", "J.cour.b", s => s.Id == a.Id || s.Id == StoryState.GetString("VinceSpot"));
                string rec = Variants.Pick("J.cour.rec", Receivers);
                Actors.Place("contact", b.Pos + new Vector3(1.5f, 0, 1.5f), false, b.Pos);
                Actors.Rename("contact", rec, "");
                string idle = Lines.Pick("J.cour.recidle");
                Talk.Idle("contact", idle);
                JobsRaidsSync.JobTalk(idle, new List<Talk.Opt>());
                if (Due == 0) Due = Clock + 24;
                Entry($"Deliver the package to {rec} at {b.Name}", b.Pos);
            }
        }

        /// <summary>Hostile contact at its meeting spot: beating them = Won, the step times out after `hours`.</summary>
        private static void ContactFight(string who, Places.Spot sp, int hours, string entry)
        {
            Actors.Place("contact", sp.Pos + new Vector3(1.5f, 0, 1.5f), true, sp.Pos); Actors.Rename("contact", Split(who).first, Split(who).last);
            Thugs = "contact"; if (Due == 0) Due = Clock + hours;
            Entry(entry, sp.Pos);
        }

        private static void Skim(int step)
        {
            string who = Name("skim"); int v = Val("skim", 300, 800, 50);
            var sp = MeetSpot("skim.spot");
            if (step == 0)
                Meet(who, sp, Lines.Pick("J.skim.head", v), new List<Talk.Opt>
                {
                    O("Make an example of them", () => { Actors.SetHostile("contact", true); Actors.AttackPlayer("contact"); Go(1); }, "J.skim.r.example"),
                    O($"Dock their cut (${v / 2:N0})", () => { Cash.Change(v / 2); if (Roll2("skim.rat", Variants.Chance("J.skim.rt", 20, 40))) Go(2); else Finish("J.skim.docked", who, v / 2); }, "J.skim.r.dock"),
                    O("Let it slide", () => { Cash.Change(-Math.Min(v / 2, (int)Cash.Balance)); Finish("J.skim.slide", who, v / 2); }, "J.skim.r.slide"),
                }, "J.skim.vince", who, sp.Name);
            else if (step == 1) ContactFight(who, sp, 6, $"Make an example of {who}");
            else Wait(24, $"Watch {who} (next day)");
        }

        private static void Witness(int step)
        {
            string who = Name("witness"); int v = Val("wit", 700, 1500, 100);
            if (step == 0)
            {
                var sp = MeetSpot("wit.spot");
                Meet(who, sp, Lines.Pick("J.wit.head"), new List<Talk.Opt>
                {
                    O($"Pay them to leave town (${v:N0})", () => { if (!Pay(v)) { Contact.Text(Lines.Pick("J.short")); return; } CaseFileSystem.Add(-10, "witness left town"); Finish("J.wit.paid", who); }, "J.wit.r.pay"),
                    O("Scare them off", () =>
                    {
                        CaseFileSystem.Add(3, "intimidated a witness");
                        if (Roll2("wit.scare", Variants.Chance("J.wit.sc", 50, 70))) { CaseFileSystem.Add(-10, "witness backed off"); Finish("J.wit.scared", who); } else Go(1);
                    }, "J.wit.r.scare"),
                    O("Ignore it", () => Go(1), "J.wit.r.ignore"),
                }, "J.wit.vince", who, sp.Name);
            }
            else Wait(24, "Wait for the hearing (next day)");
        }

        private static void Hijack(int step)
        {
            string who = Name("hijack"); int v = Val("hij", 1500, 3000, 250), tip = (v / 5 / 10) * 10;
            if (step == 0)
            {
                var sp = MeetSpot("hij.spot");
                Meet(who, sp, Lines.Pick("J.hij.head", tip), new List<Talk.Opt>
                {
                    O($"Buy the tip (${tip:N0})", () => { if (!Pay(tip)) { Contact.Text(Lines.Pick("J.short")); return; } Go(1); }, "J.hij.r.buy"),
                    O("Sell it to the cops instead", () => { CaseFileSystem.Add(-4, "sold a tip to the cops"); Cash.Change(tip); Finish("J.hij.sold", who, tip); }, "J.hij.r.sell"),
                    O("Pass", () => Finish("J.hij.pass", who), "J.hij.r.pass"),
                }, "J.hij.vince", who, sp.Name);
            }
            else Fight("hij.fight", Variants.Num("J.hij.n", 2, 3), Variants.CrewMid, 24, "J.hij.go", Places.Pick("stash", "J.hij.fight").Name);
        }

        private static void Tax(int step)
        {
            string who = Name("tax"); int v = Val("tax", 800, 1800, 100);
            if (step == 0)
            {
                var sp = MeetSpot("tax.spot");
                Meet(who, sp, Lines.Pick("J.tax.head", v), new List<Talk.Opt>
                {
                    O($"Pay the tax (${v:N0})", () => { if (!Pay(v)) { Contact.Text(Lines.Pick("J.short")); return; } Finish("J.tax.paid", who); }, "J.tax.r.pay"),
                    O("Negotiate", () =>
                    {
                        if (Roll2("tax.neg", 0.5) && Pay(v / 2)) Finish("J.tax.half", who, v / 2); else Go(1);
                    }, "J.tax.r.neg"),
                    O("Refuse", () => Go(1), "J.tax.r.no"),
                }, "J.tax.vince", who, sp.Name);
            }
            else Fight("tax.fight", Variants.Num("J.tax.n", 2, 3), "the Benzies", 24, "J.tax.war", Places.Pick("stash", "J.tax.fight").Name);
        }

        private static void Rookie(int step)
        {
            string who = Name("rookie"); int v = Val("rook", 120, 260, 20);
            var sp = MeetSpot("rook.spot");
            Meet(who, sp, Lines.Pick("J.rook.head"), new List<Talk.Opt>
            {
                O($"Put them on a quiet corner (${v:N0}/day)", () => { Income("J.rook", 4, v, 10); Finish("J.rook.hired", who); }, "J.rook.r.quiet"),
                O($"Put them on a busy corner (${v * 2:N0}/day)", () => { Income("J.rook", 4, v * 2, 30); Finish("J.rook.busy", who); }, "J.rook.r.busy"),
                O("Send them home", () => Finish("J.rook.home", who), "J.rook.r.home"),
            }, "J.rook.vince", who, sp.Name);
        }

        private static void FightNight(int step)
        {
            string who = Name("fight"); int v = Val("fight", 300, 700, 50);
            if (step == 0)
            {
                var sp = MeetSpot("fight.spot");
                Meet(who, sp, Lines.Pick("J.fight.head", v), new List<Talk.Opt>
                {
                    O($"Bet on the favourite (${v:N0})", () => { if (!Pay(v)) { Contact.Text(Lines.Pick("J.short")); return; } if (Roll2("fight.fav", 0.6)) { Cash.Change(v * 1.6f); Finish("J.fight.favwin", (int)(v * 1.6f)); } else Finish("J.fight.lose", v); }, "J.fight.r.bet"),
                    O($"Bet on the underdog (${v:N0})", () => { if (!Pay(v)) { Contact.Text(Lines.Pick("J.short")); return; } if (Roll2("fight.dog", 0.3)) { Cash.Change(v * 3); Finish("J.fight.dogwin", v * 3); } else Finish("J.fight.lose", v); }, "J.fight.r.bet"),
                    O("Step into the ring yourself", () => Go(1), "J.fight.r.ring"),
                }, "J.fight.vince", who, sp.Name);
            }
            else Fight("fight.ring", 1, "your opponent", 8, null);
        }

        // ---------- outcomes ----------
        private static void Won()
        {
            if (!Net.IsHost) return;
            int v;
            switch (Active)
            {
                case "chemist": v = Val("chem", 1500, 3000, 250) / 2; Cash.Change(v); CaseFileSystem.Add(3, "street fight"); Finish("J.chem.saved", Name("chemist"), v); break;
                case "heist": v = Val("heist", 800, 1600, 100); Cash.Change(v); CaseFileSystem.Add(3, "street fight"); Finish("J.heist.back", v); break;
                case "copycat": v = Val("copy", 150, 300, 25) * 3; Actors.SetHostile("contact", false); Cash.Change(v); CaseFileSystem.Add(4, "ran a rival out"); Finish("J.copy.won", Name("copycat"), v); break;
                case "debt": v = Val("debt", 300, 900, 50); Actors.SetHostile("contact", false); Cash.Change(v); CaseFileSystem.Add(2, "collected a debt"); Finish("J.debt.collected", Name("debt"), v); break;
                case "skim": v = Val("skim", 300, 800, 50); Actors.SetHostile("contact", false); Cash.Change(v); CaseFileSystem.Add(3, "made an example"); Finish("J.skim.won", Name("skim"), v); break;
                case "hijack": v = Val("hij", 1500, 3000, 250); Cash.Change(v); CaseFileSystem.Add(6, "hijacked a rival shipment"); Finish("J.hij.won", v); break;
                case "tax": CaseFileSystem.Add(3, "fought the cartel"); Finish("J.tax.won", Name("tax")); break;
                case "fight": v = Val("fight", 300, 700, 50) * 2; Cash.Change(v); CaseFileSystem.Add(2, "street fight"); Finish("J.fight.won", v); break;
                default: Finish(null); break;
            }
        }

        private static void Timeout()
        {
            if (!Net.IsHost) return;
            switch (Active)
            {
                case "chemist": CaseFileSystem.Add(5, "the chemist talked"); Finish("J.chem.lost", Name("chemist")); break;
                case "reporter":
                    if (StoryState.GetFlag("J_RepBlow")) { CaseFileSystem.Add(6, "press blowback"); Finish("J.rep.blowback", Name("reporter")); }
                    else { CaseFileSystem.Add(12, "front page story"); Finish("J.rep.printed", Name("reporter")); }
                    break;
                case "heist": Finish("J.heist.gone"); break;
                case "copycat": Actors.SetHostile("contact", false); Finish("J.copy.fled", Name("copycat")); break;
                case "debt":
                    if (Step == 2) { CaseFileSystem.Add(-6, "a favour returned"); Finish("J.debt.favor", Name("debt")); }
                    else { Actors.SetHostile("contact", false); Finish("J.debt.ran", Name("debt")); }
                    break;
                case "courier": CaseFileSystem.Add(4, "missed a drop"); Finish("J.cour.late", Name("courier")); break;
                case "skim":
                    if (Step == 2) { CaseFileSystem.Add(8, "a runner talked"); Finish("J.skim.rat", Name("skim")); }
                    else { Actors.SetHostile("contact", false); Finish("J.skim.ran", Name("skim")); }
                    break;
                case "witness": CaseFileSystem.Add(10, "a witness testified"); Finish("J.wit.testified", Name("witness")); break;
                case "hijack": Finish("J.hij.missed"); break;
                case "tax": { int t = Math.Min(Val("tax", 800, 1800, 100) * 2, (int)Cash.Balance); Cash.Change(-t); Finish("J.tax.taken", Name("tax"), t); } break;
                case "fight": Finish("J.fight.noshow", Name("fight")); break;
                default: Finish(null); break;
            }
        }

        private static void Delivered()
        {
            if (!Net.IsHost) return;
            int v = Val("cour", 500, 1200, 100) * (StoryState.GetFlag("J_CourDouble") ? 2 : 1);
            if (Roll2("cour.sting", Variants.Chance("J.cour.st", 15, 30))) { CaseFileSystem.Add(12, "walked into a sting"); Finish("J.cour.sting", Name("courier")); }
            else { Cash.Change(v); Finish("J.cour.paid", Name("courier"), v); }
        }

        /// <summary>Daily income streams (copycat partnership, rookie on a corner): a cut each 24 game hours,
        /// a little heat each time, and a per-payout bust risk (riskPct) that ends it with a big Case File hit.</summary>
        private static void Income(string key, int days, int v, int riskPct)
        {
            StoryState.SetInt(key + ".n", days); StoryState.SetInt(key + ".v", v); StoryState.SetInt(key + ".due", Clock + 24); StoryState.SetInt(key + ".risk", riskPct);
            var keys = new HashSet<string>((StoryState.GetString("J_Inc") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { key };
            StoryState.SetString("J_Inc", string.Join(",", keys));
        }

        private static void Royalty()
        {
            if (!Net.IsHost) return;
            foreach (var key in (StoryState.GetString("J_Inc") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int left = StoryState.GetInt(key + ".n");
                if (left <= 0 || Clock < StoryState.GetInt(key + ".due")) continue;
                int v = StoryState.GetInt(key + ".v"), risk = StoryState.GetInt(key + ".risk");
                if (risk > 0 && Roll2(key + ".bust", risk / 100.0))
                {
                    StoryState.SetInt(key + ".n", 0); CaseFileSystem.Add(8, "a runner got busted");
                    Contact.Text(Lines.Pick(key + ".bust")); continue;
                }
                Cash.Change(v); CaseFileSystem.Add(key == "J.copy" ? 2 : 1, key == "J.copy" ? "copycat partnership" : "rookie on a corner");
                StoryState.SetInt(key + ".n", left - 1); StoryState.SetInt(key + ".due", Clock + 24);
                Contact.Text(Lines.Pick(left - 1 > 0 ? key + ".cut" : key + ".last", v));
            }
        }
        internal static void Describe()
        {
            Log.Msg($"Jobs: active='{Active}' step={Step} due={Due} clock={Clock} thugs='{Thugs}' entry='{EntryText}' plan='{StoryState.GetString("J_Plan")}' done='{StoryState.GetString("J_Done")}' income={StoryState.GetString("J_Inc")}");
        }

        internal static void ForceDue() { if (Net.IsHost && Busy && Due > 0) { Due = 0; Timeout(); } }
        internal static void ForceWin() { if (Net.IsHost && Busy) { foreach (var r in Thugs.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) Actors.Park(r); Thugs = ""; Won(); } }
        internal static void ForceDeliver() { if (Net.IsHost && Active == "courier" && Step == 1) Delivered(); }
    }

    public sealed class HuJobCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_job";
        public override string CommandDescription => "Side jobs: hu_job (state) | hu_job <id> (start) | hu_job due | hu_job win | hu_job deliver";
        public override string ExampleUsage => "hu_job chemist";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; }
                string a = args.Count > 0 ? args[0].ToLowerInvariant() : "";
                if (a == "due") Jobs.ForceDue();
                else if (a == "win") Jobs.ForceWin();
                else if (a == "deliver") Jobs.ForceDeliver();
                else if (a.Length > 0) Jobs.Start(a);
                Jobs.Describe();
            }
            catch (Exception e) { Log.Err("hu_job", e); }
        }
    }
}
