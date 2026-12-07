using System;
using System.Linq;
using S1API.Entities.Equippables;
using S1API.Leveling;
using S1API.Messaging;
using S1API.Money;
using S1API.Quests;
using S1API.Quests.Constants;

namespace HylandUnderworld
{
    /// <summary>Act 3 "Outsiders". Beat: 0 idle, 1 hold turf (earn cash / close deals), 2 answer the outsider crew, 3 shakedown day, 4 done.</summary>
    public sealed class Act3Quest : Quest
    {
        internal static Act3Quest Current;
        internal static bool NeedSync;

        protected override string Title => "Outsiders";
        protected override string Description => $"{Variants.Crew} are moving into Hyland Point. Hold your turf and decide how to answer them.";

        private QuestEntry _turf, _answer, _racket;

        protected override void OnCreated()
        {
            base.OnCreated();
            Current = this;
            _turf = AddEntry("Hold your turf");
            _answer = AddEntry("Answer the crew (meet Vince)");
            _racket = AddEntry("Ride out the shakedown (next day)");
            NeedSync = true;
        }

        internal void SyncEntries()
        {
            int beat = Act3.Beat;
            Apply(_turf, beat, 1);
            Apply(_answer, beat, 2);
            Apply(_racket, beat, 3);
            if (_turf != null && beat == 1) _turf.Title = Goal.Title("A3", StoryState.GetInt("A3_Earned"));
            if (beat == 2)
            {
                if (Contact.PendWho == "boss") Contact.SyncEntryPoint(_answer, $"Pay {Variants.CrewMid} at {Act3.StashName} (map waypoint)", Actors.Get("crew1"));
                else Contact.SyncEntryPoint(_answer, $"Tell Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
            }
            if (_racket != null && beat == 3 && Act3.Mode == 1)
            {
                if (StoryState.GetFlag("A3_Fought")) _racket.Title = "Ride out the shakedown (next day)";
                else Contact.SyncEntryPoint(_racket, $"Beat the guards at {Act3.StashName} (map waypoint)", Actors.Get("crew1"));
            }
        }

        private static void Apply(QuestEntry e, int beat, int idx)
        {
            if (e == null) return;
            if (beat > idx) { if (e.State != QuestState.Completed) e.Complete(); }
            else if (beat == idx) { if (e.State == QuestState.Inactive) e.Begin(); }
        }
    }

    internal static class Act3
    {
        // seed-picked per run: tribute 1200-2000, stash-hit odds 55-80%, shakedown loss 300-800.
        private static int Tribute => Variants.Num("A3.tribute", 1200, 2000, 100);
        private static double SabOdds => Variants.Chance("A3.odds", 55, 80);
        private static int Shakedown => Variants.Num("A3.shake", 300, 800, 100);
        private const string LabelSab = "Sabotage their stash", LabelPay = "Pay tribute", LabelHand = "Hand over the tribute";
        private static float _lastCash = -1f;
        private static bool _suppress;

        public static int Beat { get => StoryState.GetInt("A3_Beat"); private set => StoryState.SetInt("A3_Beat", value); }
        /// <summary>Beat-2 choice: 0 none, 1 sabotage, 2 tribute.</summary>
        public static int Mode { get => StoryState.GetInt("A3_Mode"); private set => StoryState.SetInt("A3_Mode", value); }
        private static bool Started => StoryState.GetFlag("A3_Started");
        private static bool Done => StoryState.GetFlag("A3_Done");
        private static bool Running => Started && !Done;

        public static void OnWorldLoaded() { _lastCash = Safe(() => Money.GetCashBalance(), -1f); }

        public static void OnHour()
        {
            if (!Started && !Done && StoryState.Act == 3 && StoryState.GetFlag("A2_Done")) Start("act 2 complete");
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act3Quest.Current == null) CreateQuest();
            if (Running && Beat == 2 && Mode == 0 && StoryState.GetFlag("A3_RetryOffer"))
            {
                StoryState.SetFlag("A3_RetryOffer", false);
                SendOffer();
            }
        }

        /// <summary>Co-op guest, ~1/s: mirror the host's quest from the synced state (local quest object only; no story mutation).</summary>
        internal static void ClientTick(bool force = false)
        {
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act3Quest.Current == null && (force || StorySync.Every("q3", 3f))) CreateQuest();
            if (Running && Beat == 3 && Mode == 1 && !StoryState.GetFlag("A3_Fought"))
            {
                foreach (var r in CrewRoles)
                    if (Actors.IsActive(r) && Actors.IsDown(r)) StorySync.SendActorDown("role:" + r);
            }
        }

        public static void Poll()
        {
            if (Act3Quest.NeedSync && Act3Quest.Current != null) { Act3Quest.NeedSync = false; Act3Quest.Current.SyncEntries(); }
        }

        public static bool Start(string why)
        {
            if (!Net.IsHost) return false;
            if (Started) { Log.Msg("Act 3 already started."); return false; }
            Log.Msg("Starting Act 3: " + why);
            StoryState.SetFlag("A3_Started", true);
            StoryState.Act = 3;
            StoryState.SetInt("A3_Earned", 0);
            Mode = 0;
            Beat = 1;
            _lastCash = Safe(() => Money.GetCashBalance(), -1f);
            Log.Msg($"Act 3 scenario: crew={Variants.Crew} goal={Goal.Kind("A3")} target={Goal.Target("A3")} tribute={Tribute} sabotageOdds={SabOdds:P0} shakedown={Shakedown}");
            CreateQuest();
            SpawnCrew();
            Contact.Text(Lines.Pick("A3.start", Variants.Crew, Goal.Ask("A3", true)));
            SideEvents.Schedule(3);
            return true;
        }

        private static void CreateQuest()
        {
            try { if (QuestGuard.Adopt<Act3Quest>("Outsiders", q => { Act3Quest.Current = q; Act3Quest.NeedSync = true; })) return; QuestManager.CreateQuest<Act3Quest>(); }
            catch (Exception e) { Log.Err("Act3 CreateQuest", e); }
        }

        // ---------- beat 1 ----------
        public static void OnBalanceChanged()
        {
            if (_suppress || Cash.Suppress || !Running || Beat != 1) { _lastCash = Safe(() => Money.GetCashBalance(), _lastCash); return; }
            float now = Safe(() => Money.GetCashBalance(), _lastCash);
            if (Goal.Kind("A3") == "cash" && _lastCash >= 0f && now > _lastCash) StoryState.SetInt("A3_Earned", StoryState.GetInt("A3_Earned") + (int)(now - _lastCash));
            _lastCash = now;
            CheckGoal();
        }

        /// <summary>Host: cash a co-op guest earned (CashSync).</summary>
        internal static void AddEarned(int gain)
        {
            if (!Running || Beat != 1 || Goal.Kind("A3") != "cash") return;
            StoryState.SetInt("A3_Earned", StoryState.GetInt("A3_Earned") + gain);
            CheckGoal();
        }

        public static void OnDeal()
        {
            if (!Running || Beat != 1 || Goal.Kind("A3") != "deals") return;
            StoryState.SetInt("A3_Earned", StoryState.GetInt("A3_Earned") + 1);
            CheckGoal();
        }

        private static void CheckGoal()
        {
            Act3Quest.Current?.SyncEntries();
            if (StoryState.GetInt("A3_Earned") >= Goal.Target("A3")) CompleteTurf();
        }

        public static void CompleteTurf()
        {
            if (!Running || Beat != 1) return;
            Beat = 2;
            Reward(200, 150);
            Act3Quest.Current?.SyncEntries();
            SendOffer();
        }

        // ---------- beat 2 ----------
        private static void SendOffer()
        {
            var sab = new Response { Label = LabelSab, Text = "Hit their stash." };
            var pay = new Response { Label = LabelPay, Text = $"Pay tribute (${Tribute:N0})." };
            AttachHandler(sab); AttachHandler(pay);
            Contact.Offer("A3.off", "vince", Lines.Pick("A3.offer", Variants.Crew, Tribute), new[] { sab, pay }, "MEET.vince");
            Contact.Point(() => Act3Quest.Current, "_answer", $"Tell Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            if (r.Label == LabelSab) r.OnTriggered = ChooseSabotage;
            else if (r.Label == LabelPay) r.OnTriggered = ChoosePay;
            else if (r.Label == LabelHand) r.OnTriggered = PayTribute;
        }

        public static void ChooseSabotage()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 2 || Mode != 0) return;
                Contact.ClearIf("A3");
                Mode = 1;
                foreach (var r in CrewRoles) Actors.SetHostile(r, true);
                StoryState.SetInt("A3_Success", Roll.Win(Variants.Rng("A3.sabroll"), SabOdds) ? 1 : 0); // rolled once, stored
                CaseFileSystem.Add(8, "sabotaged " + Variants.CrewMid + " stash");
                Beat = 3;
                Act3Quest.Current?.SyncEntries();
                Contact.Text(Lines.Pick("A3.sab"));
                Contact.Text(Lines.Pick("MEET.stash", StashName, Variants.Crew));
                // beat is already 3 here, so "_answer" was completed and the HUD showed "Ride out the shakedown" instead
                Contact.Point(() => Act3Quest.Current, "_racket", $"Beat the guards at {StashName} (map waypoint)", Actors.Get("crew1"));
            }
            catch (Exception e) { Log.Err("A3 ChooseSabotage", e); }
        }

        /// <summary>From Vince: go and pay the boss in person.</summary>
        public static void ChoosePay()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 2 || Mode != 0) return;
                if (Actors.Ready && Actors.IsActive("crew1"))
                {
                    var hand = new Response { Label = LabelHand, Text = $"Hand over ${Tribute:N0}." };
                    AttachHandler(hand);
                    Contact.Offer("A3.boss", "boss", Lines.Pick("A3.boss.head", Variants.Crew, Tribute), new[] { hand }, "MEET.boss", null, Variants.Crew, StashName);
                    Contact.Point(() => Act3Quest.Current, "_answer", $"Pay {Variants.CrewMid} at {StashName} (map waypoint)", Actors.Get("crew1"));
                    return;
                }
                PayTribute();
            }
            catch (Exception e) { Log.Err("A3 ChoosePay", e); }
        }

        public static void PayTribute()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 2 || Mode != 0) return;
                if (Safe(() => Money.GetCashBalance(), 0f) < Tribute)
                {
                    Contact.Text(Lines.Pick("A3.short", Tribute));
                    if (Contact.PendWho != "boss") StoryState.SetFlag("A3_RetryOffer", true);
                    return;
                }
                _suppress = true;
                try { Cash.Change(-Tribute, true, true); } finally { _suppress = false; _lastCash = Safe(() => Money.GetCashBalance(), _lastCash); }
                Mode = 2;
                Beat = 3;
                Contact.ClearIf("A3");
                Act3Quest.Current?.SyncEntries();
                Contact.Text(Lines.Pick("A3.pay", Variants.Crew));
            }
            catch (Exception e) { Log.Err("A3 PayTribute", e); }
        }

        // ---------- the crew in the world ----------
        private static readonly string[] CrewRoles = { "crew1", "crew2", "crew3" };
        private static readonly System.Collections.Generic.HashSet<string> GuestDown = new System.Collections.Generic.HashSet<string>();
        private static readonly string[] FirstNames = { "Rico", "Dante", "Mateo", "Santos", "Bruno", "Kane", "Viper", "Luca", "Ivan", "Jonas", "Rafa", "Tito" };
        private static readonly string[] Weapons = { "baton", "bottle", "knife" };
        private static string StashId => Variants.Stored("P.A3.stash");
        internal static string StashName => (Places.Find(StashId) ?? Places.Pick("stash", "A3.stash")).Name;

        /// <summary>Spawns the 3 crew members on the run's stash spot (seeded pick); they stay until the act resolves.</summary>
        internal static void SpawnCrew()
        {
            try
            {
                var sp = Places.Pick("stash", "A3.stash");
                var pool = FirstNames.ToList();
                for (int i = 0; i < CrewRoles.Length; i++)
                {
                    string fn = Variants.Pick("A3.m" + i, pool.ToArray()); pool.Remove(fn);
                    var pos = sp.Pos + new UnityEngine.Vector3(2.2f * (i - 1), 0f, (i % 2) * 1.8f);
                    Actors.Place(CrewRoles[i], pos, Mode == 1 && Beat == 3, sp.Pos);
                    Actors.Rename(CrewRoles[i], fn, Variants.Crew);
                    string w = Variants.Pick("A3.w" + i, Weapons);
                    Actors.Arm(CrewRoles[i], Actors.Weapon(w));
                }
                Log.Msg($"Act 3 crew spawned at {sp.Name} {Actors.Fmt(sp.Pos)}");
                Actors.RefreshSoon();
            }
            catch (Exception e) { Log.Err("A3 SpawnCrew", e); }
        }

        internal static void RestoreWorld()
        {
            bool resolved = Beat == 3 && (Mode == 2 || StoryState.GetFlag("A3_Fought"));
            if (Running && Beat >= 1 && Beat <= 3 && !resolved) SpawnCrew();
            else if (Running && resolved) Actors.ParkAll(CrewRoles);
            if (Running && Beat == 2 && Mode == 0 && !Contact.HasPending) { Log.Msg("A3: no pending offer after load, re-sending"); SendOffer(); } // pre-in-person saves
        }

        internal static void RefreshTalk()
        {
            if (Running && Beat >= 1 && Beat <= 3 && Contact.PendWho != "boss" && !(Beat == 3 && (Mode == 2 || StoryState.GetFlag("A3_Fought")))) Talk.Idle("crew1", Lines.Pick("A3.boss.idle"));
        }

        /// <summary>1s tick: when the player has put every guard down the stash hit counts as a success.</summary>
        internal static void TickWorld()
        {
            if (!Running || Beat != 3 || Mode != 1 || StoryState.GetFlag("A3_Fought")) { GuestDown.Clear(); return; }
            if (Actors.IsActive("crew1") && CrewRoles.All(r => Actors.IsDown(r) || GuestDown.Contains(r)))
            {
                CompleteSabotageFight("all guards down, sabotage succeeded in person");
            }
        }

        internal static void OnGuestActorDown(string role)
        {
            if (!Net.IsHost || !Running || Beat != 3 || Mode != 1 || StoryState.GetFlag("A3_Fought")) return;
            if (!CrewRoles.Contains(role) || !GuestDown.Add(role)) return;
            Log.Msg($"Coop: Act 3 guard {role} reported down by guest ({GuestDown.Count}/3)");
            if (CrewRoles.All(r => Actors.IsDown(r) || GuestDown.Contains(r)))
                CompleteSabotageFight("Coop: all Act 3 guards down (guest knockout)");
        }

        private static void CompleteSabotageFight(string why)
        {
            StoryState.SetFlag("A3_Fought", true);
            StoryState.SetInt("A3_Success", 1);
            Contact.Text(Lines.Pick("A3.sabdone", Variants.Crew));
            Act3Quest.Current?.SyncEntries();
            Log.Msg($"Act 3: {why}");
        }

        // ---------- beat 3: protection racket resolves on the next day ----------
        public static void OnDay()
        {
            if (!Running || Beat != 3) return;
            Resolve();
        }

        private static void Resolve()
        {
            if (Mode == 1 && StoryState.GetInt("A3_Success") == 0)
            {
                int loss = Shakedown;
                _suppress = true;
                try { Cash.Change(-loss, true, true); } catch (Exception e) { Log.Err("A3 shakedown", e); }
                finally { _suppress = false; _lastCash = Safe(() => Money.GetCashBalance(), _lastCash); }
                CaseFileSystem.Add(5, Variants.Crew + " retaliation");
                StoryState.SetFlag("A3_Shaken", true);
                Contact.Text(Lines.Pick("A3.shake", loss, Variants.Crew));
            }
            else if (Mode == 1) Contact.Text(Lines.Pick("A3.limp", Variants.Crew));
            else Contact.Text(Lines.Pick("A3.quiet", Variants.Crew));
            Finish();
        }

        private static void Finish()
        {
            Contact.ClearIf("A3");
            Beat = 4;
            StoryState.SetFlag("A3_Done", true);
            Actors.ParkAll(CrewRoles);
            StoryState.Act = 4;
            Reward(400, 1000);
            Act3Quest.Current?.SyncEntries(); // completing the last entry auto-completes the quest
            Contact.Text(Lines.Pick("A3.end"), null, 5f);
            Log.Msg("Act 3 complete. Act = 4");
        }

        // ---------- debug ----------
        public static void ForceNext(int n)
        {
            if (!Running) { Log.Msg("Act 3 is not running."); return; }
            switch (Beat)
            {
                case 1: CompleteTurf(); break;
                case 2: if (n == 2) ChoosePay(); else ChooseSabotage(); break;
                case 3: Resolve(); break;
                default: Log.Msg("Nothing to advance."); break;
            }
        }

        private static void Reward(int cash, int xp)
        {
            _suppress = true;
            try { if (cash > 0) Cash.Change(cash, true, true); } catch (Exception e) { Log.Err("A3 reward cash", e); }
            finally { _suppress = false; _lastCash = Safe(() => Money.GetCashBalance(), _lastCash); }
            try { if (xp > 0) LevelManager.AddXP(xp); } catch (Exception e) { Log.Err("A3 reward xp", e); }
        }

        private static T Safe<T>(Func<T> f, T def) { try { return f(); } catch { return def; } }
    }
}
