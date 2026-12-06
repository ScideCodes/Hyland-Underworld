using System;
using System.Linq;
using S1API.GameTime;
using S1API.Leveling;
using S1API.Messaging;
using S1API.Money;
using S1API.Quests;
using S1API.Quests.Constants;
using S1API.Quests.Identifiers;

namespace HylandUnderworld
{
    /// <summary>Act 1 "Fresh Blood". Beat: 0 idle, 1 earn cash / close deals, 2 stay clean, 3 offer pending, 4 done.</summary>
    public sealed class Act1Quest : Quest
    {
        internal static Act1Quest Current;
        internal static bool NeedSync;

        protected override string Title => "Fresh Blood";
        protected override string Description => "Vince Marlow is watching you. Prove you can make money and keep the heat off.";

        private QuestEntry _cash, _clean, _offer;

        protected override void OnCreated()
        {
            base.OnCreated();
            Current = this;
            _cash = AddEntry(Goal.Title("A1", StoryState.GetInt("Act1Earned")));
            _clean = AddEntry($"Case File under {Act1.CleanLimit} for {Act1.CleanDaysGoal} days");
            _offer = AddEntry("Meet Vince and answer his offer");
            NeedSync = true; // synced from Core.OnUpdate once the quest is fully initialised
        }

        internal void SyncEntries()
        {
            int beat = Act1.Beat;
            Apply(_cash, beat, 1);
            Apply(_clean, beat, 2);
            Apply(_offer, beat, 3);
            Act1.UpdateTitles();
            if (beat == 3) Contact.SyncEntryPoint(_offer, $"Meet Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        // entry for `idx` is: done if beat > idx, active if beat == idx, untouched otherwise.
        private static void Apply(QuestEntry e, int beat, int idx)
        {
            if (e == null) return;
            if (beat > idx) { if (e.State != QuestState.Completed) e.Complete(); }
            else if (beat == idx) { if (e.State == QuestState.Inactive) e.Begin(); }
        }

        internal void SetCashTitle(string t) { if (_cash != null) _cash.Title = t; }
        internal void SetCleanTitle(string t) { if (_clean != null) _clean.Title = t; }
    }

    internal static class Act1
    {
        private static float _lastCash = -1f;

        // Scenario numbers are seed-picked and stored (see Variants): clean days 2-3, Case File limit 25-35.
        internal static int CleanDaysGoal => Variants.Num("A1.days", 2, 3);
        internal static int CleanLimit => Variants.Num("A1.limit", 25, 35);

        public static int Beat { get => StoryState.GetInt("Act1Beat"); private set => StoryState.SetInt("Act1Beat", value); }
        private static bool Running => StoryState.Act1Started && !StoryState.Act1Done;

        // ---------- lifecycle ----------
        public static void OnWorldLoaded()
        {
            _lastCash = Safe(() => Money.GetCashBalance(), -1f);
            TryTrigger();
        }

        public static void OnHour()
        {
            TryTrigger();
            // Recovery: save says the quest should be live but S1API did not restore it.
            if (QuestGuard.Ready && Running && Beat >= 1 && Beat <= 3 && Act1Quest.Current == null) CreateQuest();
        }

        /// <summary>Co-op guest, ~1/s: mirror the host's quest from the synced state (local quest object only; no story mutation).</summary>
        internal static void ClientTick(bool force = false)
        {
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act1Quest.Current == null && (force || StorySync.Every("q1", 3f))) CreateQuest();
        }

        public static void Poll()
        {
            if (Act1Quest.NeedSync && Act1Quest.Current != null)
            {
                Act1Quest.NeedSync = false;
                Act1Quest.Current.SyncEntries();
            }
        }

        // ---------- trigger ----------
        private static void TryTrigger()
        {
            if (StoryState.Act1Started) return;
            bool gs = GettingStartedDone();
            bool rank = Safe(() => LevelManager.Rank >= Rank.Hoodlum, false);
            bool days = Safe(() => TimeManager.ElapsedDays >= 3, false);
            if (gs || rank || days) Start($"trigger gs={gs} rank={rank} days={days}");
        }

        private static bool GettingStartedDone()
        {
            try
            {
                var q = QuestManager.Get<GettingStarted>();
                return q != null && q.QuestEntries != null && q.QuestEntries.Count > 0
                       && q.QuestEntries.All(e => e.State == QuestState.Completed);
            }
            catch (Exception e) { Log.Err("GettingStartedDone", e); return false; }
        }

        public static bool Start(string why)
        {
            if (!Net.IsHost) return false;
            if (StoryState.Act1Started) { Log.Msg("Act 1 already started."); return false; }
            Log.Msg("Starting Act 1: " + why);
            Run.NewRun(); Contact.ResetRun(); // new seed + history entry; every variant of this playthrough derives from it
            StoryState.Act1Started = true;
            StoryState.Act = 1;
            StoryState.SetInt("Act1Earned", 0);
            StoryState.SetInt("Act1CleanDays", 0);
            Beat = 1;
            _lastCash = Safe(() => Money.GetCashBalance(), -1f);
            Log.Msg($"Act 1 scenario: goal={Goal.Kind("A1")} target={Goal.Target("A1")} clean {CleanDaysGoal} days under {CleanLimit}");
            CreateQuest();
            Contact.Text(Lines.Pick("A1.start", Goal.Ask("A1", false)));
            SideEvents.Schedule(1);
            return true;
        }

        private static void CreateQuest()
        {
            try { if (QuestGuard.Adopt<Act1Quest>("Fresh Blood", q => { Act1Quest.Current = q; Act1Quest.NeedSync = true; })) return; QuestManager.CreateQuest<Act1Quest>(); }
            catch (Exception e) { Log.Err("CreateQuest", e); }
        }

        // ---------- beat 1: cash or deals ----------
        public static void OnBalanceChanged()
        {
            if (Cash.Suppress || !Running || Beat != 1) { _lastCash = Safe(() => Money.GetCashBalance(), _lastCash); return; }
            float now = Safe(() => Money.GetCashBalance(), _lastCash);
            if (Goal.Kind("A1") == "cash" && _lastCash >= 0f && now > _lastCash)
                StoryState.SetInt("Act1Earned", StoryState.GetInt("Act1Earned") + (int)(now - _lastCash));
            _lastCash = now;
            CheckGoal();
        }

        /// <summary>Host: cash a co-op guest earned (CashSync).</summary>
        internal static void AddEarned(int gain)
        {
            if (!Running || Beat != 1 || Goal.Kind("A1") != "cash") return;
            StoryState.SetInt("Act1Earned", StoryState.GetInt("Act1Earned") + gain);
            CheckGoal();
        }

        public static void OnDeal()
        {
            if (!Running || Beat != 1 || Goal.Kind("A1") != "deals") return;
            StoryState.SetInt("Act1Earned", StoryState.GetInt("Act1Earned") + 1);
            CheckGoal();
        }

        private static void CheckGoal()
        {
            UpdateTitles();
            if (StoryState.GetInt("Act1Earned") >= Goal.Target("A1")) CompleteBeat1();
        }

        public static void CompleteBeat1()
        {
            if (Beat != 1) return;
            Beat = 2;
            StoryState.SetInt("Act1CleanDays", 0);
            Reward(150, 100);
            Act1Quest.Current?.SyncEntries();
            Contact.Text(Lines.Pick("A1.beat1", CleanLimit, CleanDaysGoal));
        }

        // ---------- beat 2: stay clean ----------
        public static void OnDay()
        {
            if (!Running || Beat != 2) return;
            int days = StoryState.CaseFile < CleanLimit ? StoryState.GetInt("Act1CleanDays") + 1 : 0;
            StoryState.SetInt("Act1CleanDays", days);
            Log.Msg($"Act 1 clean days: {days}/{CleanDaysGoal} (Case File {StoryState.CaseFile}, limit {CleanLimit})");
            UpdateTitles();
            if (days >= CleanDaysGoal) CompleteBeat2();
        }

        public static void CompleteBeat2()
        {
            if (Beat != 2) return;
            Beat = 3;
            Reward(200, 150);
            Act1Quest.Current?.SyncEntries();
            SendOffer();
        }

        // ---------- beat 3: the offer ----------
        private const string LabelIn = "I'm in", LabelAlone = "I work alone";

        private static void SendOffer()
        {
            var inR = new Response { Label = LabelIn, Text = "I'm in. Cover me." };
            var aloneR = new Response { Label = LabelAlone, Text = "I work alone." };
            AttachOfferHandler(inR); AttachOfferHandler(aloneR);
            Contact.Offer("A1", "vince", Lines.Pick("A1.offer"), new[] { inR, aloneR }, "MEET.vince");
            Contact.Point(() => Act1Quest.Current, "_offer", $"Meet Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachOfferHandler(Response r)
        {
            if (r == null) return;
            if (r.Label == LabelIn) r.OnTriggered = () => Choose(true);
            else if (r.Label == LabelAlone) r.OnTriggered = () => Choose(false);
        }

        public static void Choose(bool withVince)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 3) return;
                Beat = 4;
                StoryState.WorkingWithVince = withVince;
                Cut.Resync();
                if (withVince)
                {
                    CaseFileSystem.Add(-10, "Vince is covering for you");
                    Reward(300, 0);
                    Contact.Text(Lines.Pick("A1.in"));
                }
                else
                {
                    Reward(300, 500);
                    Contact.Text(Lines.Pick("A1.alone"));
                }
                Finish();
            }
            catch (Exception e) { Log.Err("Choose", e); }
        }

        private static void Finish()
        {
            Contact.ClearIf("A1");
            StoryState.Act1Done = true;
            StoryState.Act = 2;
            Act1Quest.Current?.SyncEntries(); // completing the last entry auto-completes the quest
            Contact.Text(Lines.Pick("A1.end"), null, 5f);
            Log.Msg("Act 1 complete. Act = 2");
        }

        // ---------- debug ----------
        public static void ForceNext(bool withVince)
        {
            if (!Running) { Log.Msg("Act 1 is not running."); return; }
            switch (Beat)
            {
                case 1: CompleteBeat1(); break;
                case 2: CompleteBeat2(); break;
                case 3: Choose(withVince); break;
                default: Log.Msg("Nothing to advance."); break;
            }
        }

        // ---------- helpers ----------
        private static void Reward(int cash, int xp)
        {
            try { if (cash > 0) Cash.Change(cash); }
            catch (Exception e) { Log.Err("reward cash", e); }
            finally { _lastCash = Safe(() => Money.GetCashBalance(), _lastCash); }
            try { if (xp > 0) LevelManager.AddXP(xp); }
            catch (Exception e) { Log.Err("reward xp", e); }
        }

        internal static void UpdateTitles()
        {
            var q = Act1Quest.Current;
            if (!Core.WorldLoaded || q == null) return;
            try
            {
                q.SetCashTitle(Goal.Title("A1", StoryState.GetInt("Act1Earned")));
                q.SetCleanTitle($"Case File under {CleanLimit} for {CleanDaysGoal} days ({StoryState.GetInt("Act1CleanDays")}/{CleanDaysGoal})");
            }
            catch (Exception e) { Log.Err("UpdateTitles", e); }
        }

        private static T Safe<T>(Func<T> f, T def) { try { return f(); } catch { return def; } }
    }
}

