using System;
using System.Linq;
using S1API.Law;
using S1API.Leveling;
using S1API.Messaging;
using S1API.Money;
using S1API.Quests;
using S1API.Quests.Constants;

namespace HylandUnderworld
{
    /// <summary>Act 4 "Task Force". Beat: 0 idle, 1 answer the task force, 2 wait for their move (next day), 3 post bail, 4 done.</summary>
    public sealed class Act4Quest : Quest
    {
        internal static Act4Quest Current;
        internal static bool NeedSync;

        protected override string Title => "Task Force";
        protected override string Description => "A state task force is building a case against Hyland Point. Bribe, burn the evidence or ride it out.";

        private QuestEntry _answer, _wait, _fallout;

        protected override void OnCreated()
        {
            base.OnCreated();
            Current = this;
            _answer = AddEntry("Answer the task force (meet Vince)");
            _wait = AddEntry("Wait for their move (next day)");
            _fallout = AddEntry("Resolve the fallout");
            NeedSync = true;
        }

        internal void SyncEntries()
        {
            int beat = Act4.Beat;
            Apply(_answer, beat, 1);
            Apply(_wait, beat, 2);
            Apply(_fallout, beat, 3);
            if (beat == 1)
            {
                if (Contact.PendWho == "det") Contact.SyncEntryPoint(_answer, $"Bribe {Act4.LeadName} at {Act4.LeadPlace} (map waypoint)", Actors.Get("det"));
                else Contact.SyncEntryPoint(_answer, $"Answer the task force with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
            }
            if (_fallout != null && beat == 3 && StoryState.GetFlag("A4_Arrested"))
                Contact.SyncEntryPoint(_fallout, $"Post bail with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        private static void Apply(QuestEntry e, int beat, int idx)
        {
            if (e == null) return;
            if (beat > idx) { if (e.State != QuestState.Completed) e.Complete(); }
            else if (beat == idx) { if (e.State == QuestState.Inactive) e.Begin(); }
        }
    }

    internal static class Act4
    {
        // seed-picked per run: bribe 1600-2800, bail 1200-2200, burn odds 55-80%, raid threshold 70-85.
        private static int Bribe => Variants.Num("A4.bribe", 1600, 2800, 100);
        private static int Bail => Variants.Num("A4.bail", 1200, 2200, 100);
        private static int RaidCase => Variants.Num("A4.raid", 70, 85);
        private static int BurnPct => Variants.Num("A4.burn", 55, 80, 5);
        private const string LabelBribe = "Bribe the chain", LabelBurn = "Destroy evidence", LabelRide = "Let it ride", LabelBail = "Post bail", LabelEnvelope = "Slide him the envelope";
        
        public static int Beat { get => StoryState.GetInt("A4_Beat"); private set => StoryState.SetInt("A4_Beat", value); }
        /// <summary>Beat-1 choice: 0 none, 1 bribe, 2 destroy evidence, 3 ride it out.</summary>
        public static int Mode { get => StoryState.GetInt("A4_Mode"); private set => StoryState.SetInt("A4_Mode", value); }
        private static bool Started => StoryState.GetFlag("A4_Started");
        private static bool Done => StoryState.GetFlag("A4_Done");
        private static bool Running => Started && !Done;

        public static void OnHour()
        {
            if (!Started && !Done && StoryState.Act == 4 && StoryState.GetFlag("A3_Done")) Start("act 3 complete");
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act4Quest.Current == null) CreateQuest();
            if (Running && Beat == 1 && Mode == 0 && StoryState.GetFlag("A4_RetryOffer")) { StoryState.SetFlag("A4_RetryOffer", false); SendOffer(); }
            if (Running && Beat == 3 && StoryState.GetFlag("A4_RetryBail")) { StoryState.SetFlag("A4_RetryBail", false); SendBail(); }
        }

        /// <summary>Co-op guest, ~1/s: mirror the host's quest from the synced state (local quest object only; no story mutation).</summary>
        internal static void ClientTick(bool force = false)
        {
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act4Quest.Current == null && (force || StorySync.Every("q4", 3f))) CreateQuest();
        }

        public static void Poll()
        {
            if (Act4Quest.NeedSync && Act4Quest.Current != null) { Act4Quest.NeedSync = false; Act4Quest.Current.SyncEntries(); }
        }

        public static bool Start(string why)
        {
            if (!Net.IsHost) return false;
            if (Started) { Log.Msg("Act 4 already started."); return false; }
            Log.Msg("Starting Act 4: " + why);
            StoryState.SetFlag("A4_Started", true);
            StoryState.Act = 4;
            Mode = 0;
            Beat = 1;
            // Real game system: the task force raises police patrol intensity.
            try { LawController.ChangeIntensity(1f); } catch (Exception e) { Log.Err("A4 intensity", e); }
            CaseFileSystem.Add(10, "task force opened a file");
            Log.Msg($"Act 4 scenario: lead={Variants.Lead} bribe={Bribe} bail={Bail} raidAt={RaidCase} burnOdds={BurnPct}%");
            CreateQuest();
            SpawnLead();
            SendOffer();
            SideEvents.Schedule(4);
            return true;
        }

        private static void CreateQuest()
        {
            try { if (QuestGuard.Adopt<Act4Quest>("Task Force", q => { Act4Quest.Current = q; Act4Quest.NeedSync = true; })) return; QuestManager.CreateQuest<Act4Quest>(); }
            catch (Exception e) { Log.Err("Act4 CreateQuest", e); }
        }

        // ---------- beat 1 ----------
        private static void SendOffer()
        {
            var bribe = new Response { Label = LabelBribe, Text = $"Pay off the detective (${Bribe:N0})." }; // was "Bribe the chain": unclear, and the bribe is now handed over in person
            var burn = new Response { Label = LabelBurn, Text = "Destroy the evidence." };
            var ride = new Response { Label = LabelRide, Text = "Let it ride." };
            AttachHandler(bribe); AttachHandler(burn); AttachHandler(ride);
            Contact.Offer("A4.off", "vince", Lines.Pick("A4.offer", Variants.Lead, Bribe, BurnPct), new[] { bribe, burn, ride }, "MEET.vince");
            Contact.Point(() => Act4Quest.Current, "_answer", $"Answer the task force with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            if (r.Label == LabelBribe) r.OnTriggered = ChooseBribe;
            else if (r.Label == LabelBurn) r.OnTriggered = ChooseBurn;
            else if (r.Label == LabelRide) r.OnTriggered = ChooseRide;
            else if (r.Label == LabelBail) r.OnTriggered = PayBail;
            else if (r.Label == LabelEnvelope) r.OnTriggered = PayBribe;
        }

        private static bool CanChoose() => Running && Beat == 1 && Mode == 0;

        /// <summary>From Vince: the bribe itself is handed to the task force lead in person.</summary>
        public static void ChooseBribe()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!CanChoose()) return;
                if (Actors.Ready && Actors.IsActive("det"))
                {
                    var env = new Response { Label = LabelEnvelope, Text = $"Slide him an envelope (${Bribe:N0})." };
                    AttachHandler(env);
                    Contact.Offer("A4.bribe", "det", Lines.Pick("A4.bribe.head", LeadName), new[] { env }, "MEET.det", null, LeadName, LeadPlace);
                    Contact.Point(() => Act4Quest.Current, "_answer", $"Bribe {LeadName} at {LeadPlace} (map waypoint)", Actors.Get("det"));
                    return;
                }
                PayBribe();
            }
            catch (Exception e) { Log.Err("A4 ChooseBribe", e); }
        }

        public static void PayBribe()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!CanChoose()) return;
                if (Safe(() => Money.GetCashBalance(), 0f) < Bribe)
                {
                    Contact.Text(Lines.Pick("A4.short", Bribe));
                    if (Contact.PendWho != "det") StoryState.SetFlag("A4_RetryOffer", true);
                    return;
                }
                try { Cash.Change(-Bribe, true, true); } catch (Exception e) { Log.Err("A4 bribe", e); }
                Mode = 1;
                CaseFileSystem.Add(-15, "bribed task force contacts");
                Advance(Lines.Pick("A4.bribe"));
            }
            catch (Exception e) { Log.Err("A4 PayBribe", e); }
        }

        public static void ChooseBurn()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!CanChoose()) return;
                Mode = 2;
                bool ok = Roll.Win(Variants.Rng("A4.burnroll"), BurnPct / 100.0); // rolled once, stored
                StoryState.SetInt("A4_Success", ok ? 1 : 0);
                if (ok) { CaseFileSystem.Add(-20, "evidence destroyed"); Advance(Lines.Pick("A4.burnok")); }
                else { CaseFileSystem.Add(15, "evidence burn failed"); Advance(Lines.Pick("A4.burnfail", Variants.Lead)); }
            }
            catch (Exception e) { Log.Err("A4 ChooseBurn", e); }
        }

        public static void ChooseRide()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!CanChoose()) return;
                Mode = 3;
                CaseFileSystem.Add(5, "ignored the task force");
                Advance(Lines.Pick("A4.ride"));
            }
            catch (Exception e) { Log.Err("A4 ChooseRide", e); }
        }

        private static void Advance(string text)
        {
            Contact.ClearIf("A4");
            Beat = 2;
            Act4Quest.Current?.SyncEntries();
            Contact.Text(text);
        }

        // ---------- the detective in the world ----------
        internal static string LeadName => Variants.Lead;
        internal static string LeadPlace => (Places.Find(Variants.Stored("P.A4.lead")) ?? Places.Pick("lead", "A4.lead")).Name;

        internal static void SpawnLead()
        {
            try
            {
                var sp = Places.Pick("lead", "A4.lead");
                Actors.Place("det", sp.Pos, false);
                string full = Variants.Lead; int sp1 = full.LastIndexOf(' ');
                Actors.Rename("det", sp1 > 0 ? full.Substring(0, sp1) : "Agent", sp1 > 0 ? full.Substring(sp1 + 1) : full);
                Log.Msg($"Act 4: {full} waits at {sp.Name} {Actors.Fmt(sp.Pos)}");
                Actors.RefreshSoon();
            }
            catch (Exception e) { Log.Err("A4 SpawnLead", e); }
        }

        internal static void RestoreWorld()
        {
            if (Running && Beat >= 1 && Beat <= 3) SpawnLead();
            // pre-in-person saves have no pending offer stored
            if (Running && !Contact.HasPending && Beat == 1 && Mode == 0) { Log.Msg("A4: no pending offer after load, re-sending"); SendOffer(); }
            else if (Running && !Contact.HasPending && Beat == 3) { Log.Msg("A4: no pending bail after load, re-sending"); SendBail(); }
        }

        /// <summary>The detective's own dialogue: a one-time questioning (choices move the Case File), then a curt goodbye.</summary>
        internal static void RefreshTalk()
        {
            if (!Running || Beat < 1 || Beat > 3 || Contact.PendWho == "det") return;
            if (Mode == 1) { Talk.Idle("det", Lines.Pick("A4.q.bribed")); return; } // he took your envelope: no interrogation afterwards
            if (StoryState.GetFlag("A4_Interviewed")) { Talk.Idle("det", Lines.Pick("A4.q.after")); return; }
            var opts = new System.Collections.Generic.List<Talk.Opt>
            {
                new Talk.Opt { Text = Lines.Pick("A4.q.deny"), Reply = Lines.Pick("A4.q.r.deny"), Do = () => Interview(1) },
                new Talk.Opt { Text = Lines.Pick("A4.q.lawyer"), Reply = Lines.Pick("A4.q.r.lawyer"), Do = () => Interview(2) },
                new Talk.Opt { Text = Lines.Pick("A4.q.help"), Reply = Lines.Pick("A4.q.r.help"), Do = () => Interview(3) },
            };
            Talk.Set("det", Lines.Pick("A4.q.head", LeadName), opts);
        }

        /// <summary>1 deny: Case -3. 2 lawyer: costs $250, Case -8. 3 cooperate: Case +8 (you gave him something).</summary>
        internal static void Interview(int how)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || StoryState.GetFlag("A4_Interviewed")) return;
                StoryState.SetFlag("A4_Interviewed", true);
                StoryState.SetInt("A4_Answer", how);
                if (how == 1) CaseFileSystem.Add(-3, "stonewalled the task force");
                else if (how == 2)
                {
                    if (Safe(() => Money.GetCashBalance(), 0f) >= 250f) { try { Cash.Change(-250, true, true); } catch (Exception e) { Log.Err("A4 lawyer fee", e); } CaseFileSystem.Add(-8, "lawyered up"); }
                    else CaseFileSystem.Add(-2, "lawyered up (cheap)");
                }
                else CaseFileSystem.Add(8, "talked to the task force");
                Log.Msg($"Act 4 interview answer={how} case={StoryState.CaseFile}");
                Actors.RefreshSoon();
            }
            catch (Exception e) { Log.Err("A4 Interview", e); }
        }

        // ---------- beat 2: the task force makes its move on the next day ----------
        public static void OnDay()
        {
            if (!Running || Beat != 2) return;
            Resolve();
        }

        private static void Resolve()
        {
            // Real game system: Case File threshold; at 75+ the task force raids and arrests you.
            int cf = StoryState.CaseFile;
            if (cf >= RaidCase)
            {
                Beat = 3;
                StoryState.SetFlag("A4_Arrested", true);
                Act4Quest.Current?.SyncEntries();
                SendBail();
                return;
            }
            if (cf >= 50) Contact.Text(Lines.Pick("A4.stall50"));
            else Contact.Text(Lines.Pick("A4.stall"));
            Finish();
        }

        private static void SendBail()
        {
            var bail = new Response { Label = LabelBail, Text = $"Post bail (${Bail:N0})." };
            AttachHandler(bail);
            Contact.Offer("A4.bail", "vince", Lines.Pick("A4.raid", Variants.Lead, Bail), new[] { bail }, "MEET.vince");
            Contact.Point(() => Act4Quest.Current, "_fallout", $"Post bail with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        public static void PayBail()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 3) return;
                if (Safe(() => Money.GetCashBalance(), 0f) < Bail)
                {
                    Contact.Text(Lines.Pick("A4.shortbail", Bail));
                    StoryState.SetFlag("A4_RetryBail", true);
                    return;
                }
                try { Cash.Change(-Bail, true, true); } catch (Exception e) { Log.Err("A4 bail", e); }
                CaseFileSystem.Add(-30, "lawyer buried evidence");
                Contact.Text(Lines.Pick("A4.free"));
                Finish();
            }
            catch (Exception e) { Log.Err("A4 PayBail", e); }
        }

        private static void Finish()
        {
            Contact.ClearIf("A4");
            Beat = 4;
            StoryState.SetFlag("A4_Done", true);
            Actors.Park("det");
            StoryState.Act = 5;
            Reward(500, 1200);
            Act4Quest.Current?.SyncEntries();
            Contact.Text(Lines.Pick("A4.end", Variants.Crew), null, 5f);
            Log.Msg("Act 4 complete. Act = 5");
        }

        // ---------- debug ----------
        public static void ForceNext(int n)
        {
            if (!Running) { Log.Msg("Act 4 is not running."); return; }
            switch (Beat)
            {
                case 1: if (n == 2) ChooseBurn(); else if (n == 3) ChooseRide(); else ChooseBribe(); break;
                case 2: Resolve(); break;
                case 3: PayBail(); break;
                default: Log.Msg("Nothing to advance."); break;
            }
        }

        private static void Reward(int cash, int xp)
        {
            try { if (cash > 0) Cash.Change(cash, true, true); } catch (Exception e) { Log.Err("A4 reward cash", e); }
            try { if (xp > 0) LevelManager.AddXP(xp); } catch (Exception e) { Log.Err("A4 reward xp", e); }
        }

        private static T Safe<T>(Func<T> f, T def) { try { return f(); } catch { return def; } }
    }
}



