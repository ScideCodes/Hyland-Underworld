using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Entities;
using GNpc = Il2CppScheduleOne.NPCs.NPC;
using S1API.Leveling;
using S1API.Messaging;
using S1API.Money;
using S1API.Quests;
using S1API.Quests.Constants;

namespace HylandUnderworld
{
    /// <summary>Act 2 "The Rat". Beat: 0 idle, 1 clues, 2 accuse, 3 deal with the rat, 4 done.</summary>
    public sealed class Act2Quest : Quest
    {
        internal static Act2Quest Current;
        internal static bool NeedSync;

        protected override string Title => "The Rat";
        protected override string Description => "Somebody on your customer list is feeding the cops. Vince will find out who.";

        private QuestEntry _wait, _accuse, _deal;

        protected override void OnCreated()
        {
            base.OnCreated();
            Current = this;
            _wait = AddEntry("Wait for Vince's intel");
            _accuse = AddEntry("Name the rat (meet Vince)");
            _deal = AddEntry("Deal with the rat (meet Vince)");
            NeedSync = true; // synced from the 1s poll once the quest is fully initialised
        }

        internal void SyncEntries()
        {
            int beat = Act2.Beat;
            Apply(_wait, beat, 1);
            Apply(_accuse, beat, 2);
            Apply(_deal, beat, 3);
            if (beat == 2) Contact.SyncEntryPoint(_accuse, $"Name the rat to Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
            if (beat == 3 && Act2.Mode == 0 && _deal != null)
                Contact.SyncEntryPoint(_deal, $"Confront {Act2.Name(Act2.RatId)} in person (map waypoint)", NPC.Get(Act2.RatId));
            if (beat == 3 && Act2.Mode == 2 && _deal != null)
            {
                try
                {
                    var rat = Act2.FindNpc(Act2.RatId);
                    Contact.SyncEntryPoint(_deal, $"Scare {(rat != null ? GameNpcs.FullName(rat) : "the rat")} (knock them out)", NPC.Get(Act2.RatId));
                }
                catch (Exception e) { Log.Err("Act2 scare entry", e); }
            }
            // after Fake the step kept saying "Confront ... in person" until the next day
            if (beat == 3 && Act2.Mode == 3 && _deal != null) _deal.Title = "Wait for the lie to land (next day)";
        }

        private static void Apply(QuestEntry e, int beat, int idx)
        {
            if (e == null) return;
            if (beat > idx) { if (e.State != QuestState.Completed) e.Complete(); }
            else if (beat == idx) { if (e.State == QuestState.Inactive) e.Begin(); }
        }
    }

    internal static class Act2
    {
        private const string LabelPay = "Pay them off", LabelScare = "Scare them", LabelFake = "Feed them fake info";
        private static readonly Random Rng = new Random();

        public static int Beat { get => StoryState.GetInt("A2_Beat"); private set => StoryState.SetInt("A2_Beat", value); }
        /// <summary>Beat-3 choice: 0 none yet, 1 pay, 2 scare, 3 fake.</summary>
        public static int Mode { get => StoryState.GetInt("A2_Mode"); private set => StoryState.SetInt("A2_Mode", value); }
        public static string RatId => StoryState.GetString("A2_Rat");
        private static bool Started => StoryState.GetFlag("A2_Started");
        private static bool Done => StoryState.GetFlag("A2_Done");
        private static bool Running => Started && !Done;
        // 1600-2600 per run; Vince's crew gets a 25% discount (rounded to 50).
        private static int Price { get { int p = Variants.Num("A2.price", 1600, 2600, 100); return StoryState.WorkingWithVince ? (int)(Math.Round(p * 0.75 / 50.0) * 50) : p; } }
        private static int Clues => Variants.Num("A2.clues", 2, 3);
        private static readonly string[] ClueTypes = { "region", "initial", "last", "len" };

        // ---------- lifecycle ----------
        public static void OnHour()
        {
            if (StoryState.Act == 2 && !Started && !Done) Start("act is 2");
            if (!Running) return;
            // Recovery: save says the quest should be live but S1API did not restore it.
            if (QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act2Quest.Current == null) CreateQuest();
            // Not enough cash last time: offer the choices again.
            if (Beat == 3 && Mode == 0 && StoryState.GetFlag("A2_RetryOffer"))
            {
                StoryState.SetFlag("A2_RetryOffer", false);
                SendDealOffer();
            }
        }

        /// <summary>Co-op guest, ~1/s: mirror the host's quest from the synced state (local quest object only; no story mutation).</summary>
        internal static void ClientTick(bool force = false)
        {
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 3 && Act2Quest.Current == null && (force || StorySync.Every("q2", 3f))) CreateQuest();
        }

        public static void Poll()
        {
            if (Act2Quest.NeedSync && Act2Quest.Current != null)
            {
                Act2Quest.NeedSync = false;
                Act2Quest.Current.SyncEntries();
            }
            if (Running && Beat == 3 && Mode == 2)
            {
                var rat = FindNpc(RatId);
                if (rat != null && GameNpcs.IsDown(rat))
                {
                    if (Net.IsHost) CompleteScare();
                    else StorySync.SendActorDown("rat:" + RatId);
                }
            }
        }

        internal static void OnGuestRatDown(string ratId)
        {
            if (!Net.IsHost || !Running || Beat != 3 || Mode != 2 || ratId != RatId) return;
            Log.Msg($"Coop: Act 2 rat '{ratId}' knocked out by guest -> completing scare");
            CompleteScare();
        }

        public static bool Start(string why)
        {
            if (!Net.IsHost) return false;
            if (Started) { Log.Msg("Act 2 already started."); return false; }
            if (!PickSuspects()) { Log.Warn("Act 2: not enough customers to pick suspects yet, will retry."); return false; }
            Log.Msg("Starting Act 2: " + why);
            StoryState.SetFlag("A2_Started", true);
            StoryState.Act = 2;
            StoryState.SetInt("A2_Clues", 0);
            Mode = 0;
            Beat = 1;
            Log.Msg($"Act 2 rat={Name(RatId)} decoys={Name(StoryState.GetString("A2_Decoy1"))}, {Name(StoryState.GetString("A2_Decoy2"))} clues={Clues} price={Price} fakeOdds={Variants.Num("A2.fake", 60, 80, 5)}%");
            CreateQuest();
            RestoreWorld();
            Contact.Text(Lines.Pick("A2.start"));
            SideEvents.Schedule(2);
            return true;
        }

        private static void CreateQuest()
        {
            try { if (QuestGuard.Adopt<Act2Quest>("The Rat", q => { Act2Quest.Current = q; Act2Quest.NeedSync = true; })) return; QuestManager.CreateQuest<Act2Quest>(); }
            catch (Exception e) { Log.Err("Act2 CreateQuest", e); }
        }

        // ---------- suspects ----------
        private static bool PickSuspects()
        {
            var pool = new[] { GameNpcs.Customers(true), GameNpcs.AllCustomers() }.FirstOrDefault(l => l.Count >= 3);
            if (pool == null) return false;
            var srng = Variants.Rng("A2.suspects"); // seeded: same run, same rat
            var rat = pool[srng.Next(pool.Count)];
            char ini = Initial(rat);
            // Prefer decoys that don't share the rat's initial/region/surname initial so the clues stay useful.
            var decoys = pool.Where(n => n != rat).OrderBy(n => (Initial(n) == ini ? 1 : 0) + (Safe(() => n.Region == rat.Region, false) ? 1 : 0) + (LastInitial(n) == LastInitial(rat) ? 1 : 0))
                             .ThenBy(_ => srng.Next()).Take(2).ToList();
            StoryState.SetString("A2_Rat", rat.ID);
            StoryState.SetString("A2_Decoy1", decoys[0].ID);
            StoryState.SetString("A2_Decoy2", decoys[1].ID);
            var order = new[] { rat.ID, decoys[0].ID, decoys[1].ID }.OrderBy(_ => srng.Next()).ToList();
            StoryState.SetString("A2_Order", string.Join(",", order));
            return true;
        }

        internal static GNpc FindNpc(string id) => GameNpcs.Find(id);

        internal static string Name(string id) { var n = FindNpc(id); return n != null ? GameNpcs.FullName(n) : "(unknown)"; }
        private static char Initial(GNpc n) => Safe(() => char.ToUpperInvariant(GameNpcs.FirstName(n)[0]), '?');
        private static char LastInitial(GNpc n) => Safe(() => char.ToUpperInvariant(GameNpcs.LastName(n)[0]), '?');

        // ---------- beat 1: clues ----------
        public static void OnDay()
        {
            if (!Running) return;
            if (Beat == 1) SendClue();
            else if (Beat == 3 && Mode == 3 && StoryState.GetFlag("A2_FakePending")) ResolveFake();
        }

        private static void SendClue()
        {
            var rat = FindNpc(RatId);
            if (rat == null) { Log.Warn("Act 2: rat NPC not found, clue skipped."); return; }
            int n = StoryState.GetInt("A2_Clues") + 1;
            StoryState.SetInt("A2_Clues", n);
            // clue type n comes from the pool, never repeating one already used this run
            var used = Enumerable.Range(1, n - 1).Select(i => Variants.Stored("A2.ct" + i)).ToList();
            string type = Variants.Pick("A2.ct" + n, ClueTypes.Where(t => !used.Contains(t)).ToArray());
            string val = type == "region" ? GameNpcs.Region(rat) : type == "initial" ? Initial(rat).ToString()
                       : type == "last" ? LastInitial(rat).ToString() : GameNpcs.FirstName(rat).Length.ToString();
            Contact.Text(Lines.Pick("A2.cl." + type, val));
            if (n >= Clues)
            {
                Beat = 2;
                Act2Quest.Current?.SyncEntries();
                SendAccusation();
            }
        }

        // ---------- beat 2: accuse ----------
        private static void SendAccusation()
        {
            var rs = (StoryState.GetString("A2_Order") ?? "").Split(',').Where(s => s.Length > 0).Select(id =>
            {
                var r = new Response { Label = Name(id), Text = "It's " + Name(id) + "." };
                string cid = id; r.OnTriggered = () => Accuse(cid);
                return r;
            }).ToArray();
            Contact.Offer("A2.acc", "vince", Lines.Pick("A2.accuse"), rs, "MEET.vince");
            Contact.Point(() => Act2Quest.Current, "_accuse", $"Name the rat to Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        public static void Accuse(string id)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 2) return;
                Beat = 3;
                if (id == RatId)
                {
                    Contact.Text(Lines.Pick("A2.right"));
                }
                else
                {
                    StoryState.SetFlag("A2_WrongAccusation", true);
                    CaseFileSystem.Add(Variants.Num("A2.wrongcase", 10, 20, 5), "wrong accusation");
                    Contact.Text(Lines.Pick("A2.wrong", Name(RatId)));
                }
                Act2Quest.Current?.SyncEntries();
                SendDealOffer();
            }
            catch (Exception e) { Log.Err("Accuse", e); }
        }

        // ---------- beat 3: deal ----------
        private static void SendDealOffer()
        {
            var pay = new Response { Label = LabelPay, Text = $"Pay them off (${Price:N0})." };
            AttachHandler(pay);
            var rs = new List<Response> { pay };
            if (!StoryState.GetFlag("A2_WrongAccusation"))
            {
                var scare = new Response { Label = LabelScare, Text = "Scare them." };
                var fake = new Response { Label = LabelFake, Text = "Feed them fake info." };
                AttachHandler(scare); AttachHandler(fake);
                rs.Add(scare); rs.Add(fake);
            }
            Contact.Offer("A2.deal", "rat", Lines.Pick("A2.deal", Name(RatId), Price), rs.ToArray(), "MEET.rat", RatId, Name(RatId));
            RatPoint();
        }

        private static void RatPoint()
        {
            try { Contact.Point(() => Act2Quest.Current, "_deal", $"Confront {Name(RatId)} in person (map waypoint)", NPC.Get(RatId)); }
            catch (Exception e) { Log.Err("RatPoint", e); }
        }

        // ---------- in person: ask the suspects, react to the confrontation ----------
        internal static void RestoreWorld()
        {
            if (!Running) return;
            foreach (var id in (StoryState.GetString("A2_Order") ?? "").Split(',').Where(s => s.Length > 0))
            {
                string cid = id;
                GameChoice.Add(cid, "Ask about the cops", () => Running && (Beat == 1 || Beat == 2), () => Ask(cid));
            }
            if (!Net.IsHost) return; // co-op guest: only the choices above; the re-sends below belong to the host
            // saves from before the in-person system have no pending offer stored: without this the player is stuck
            if (Beat == 2 && !Contact.HasPending) { Log.Msg("A2: no pending accusation after load, re-sending"); SendAccusation(); }
            else if (Beat == 3 && Mode == 0 && !Contact.HasPending) { Log.Msg("A2: no pending rat deal after load, re-sending"); SendDealOffer(); }
            else if (Beat == 3 && Mode == 0) RatPoint();
        }

        private static void Say(string id, string text)
        {
            try { var n = FindNpc(id); if (n != null) { n.ShowWorldSpaceDialogue(text, 6f); Log.Msg($"{GameNpcs.FullName(n)} says: {text}"); } }
            catch (Exception e) { Log.Err("Say", e); }
        }

        public static void Ask(string id)
        {
            try
            {
                if (!Running) return;
                bool first = !StoryState.GetFlag("A2_Asked_" + id);
                StoryState.SetFlag("A2_Asked_" + id, true);
                if (id == RatId) { Say(id, Lines.Pick("A2.ask.rat")); Log.Msg("Act 2: asked the rat (nervous)"); }
                else
                {
                    var rat = FindNpc(RatId);
                    bool second = id == StoryState.GetString("A2_Decoy2");
                    string line = rat == null ? Lines.Pick("A2.ask.rat")
                        : second ? Lines.Pick("A2.ask.decoy.initial", Initial(rat)) : Lines.Pick("A2.ask.decoy.region", GameNpcs.Region(rat));
                    Say(id, line);
                }
                if (first) Log.Msg($"Act 2: asked {Name(id)} about the cops");
            }
            catch (Exception e) { Log.Err("Act2.Ask", e); }
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            if (r.Label == LabelPay) r.OnTriggered = ChoosePay;
            else if (r.Label == LabelScare) r.OnTriggered = ChooseScare;
            else if (r.Label == LabelFake) r.OnTriggered = ChooseFake;
            else if (Beat == 2)
            {
                var id = (StoryState.GetString("A2_Order") ?? "").Split(',').FirstOrDefault(i => Name(i) == r.Label);
                if (id != null) r.OnTriggered = () => Accuse(id);
            }
        }

        public static void ChoosePay()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 3 || Mode != 0) return;
                int price = Price;
                if (Safe(() => Money.GetCashBalance(), 0f) < price)
                {
                    Contact.Text(Lines.Pick("A2.short", price));
                    StoryState.SetFlag("A2_RetryOffer", true);
                    return;
                }
                Cash.Change(-price, true, true);
                Say(RatId, Lines.Pick("A2.rat.pay"));
                Mode = 1;
                CaseFileSystem.Add(-5, "paid off the rat");
                Contact.Text(Lines.Pick("A2.pay"));
                Finish();
            }
            catch (Exception e) { Log.Err("ChoosePay", e); }
        }

        public static void ChooseScare()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 3 || Mode != 0 || StoryState.GetFlag("A2_WrongAccusation")) return;
                Mode = 2;
                Say(RatId, Lines.Pick("A2.rat.scare"));
                Act2Quest.Current?.SyncEntries();
                Contact.Text(Lines.Pick("A2.scare", Name(RatId)));
            }
            catch (Exception e) { Log.Err("ChooseScare", e); }
        }

        public static void CompleteScare()
        {
            try
            {
                if (!Running || Beat != 3 || Mode != 2) return;
                CaseFileSystem.Add(-15, "scared the rat");
                StoryState.SetFlag("A2_Violent", true);
                Contact.Text(Lines.Pick("A2.scared"));
                Finish();
            }
            catch (Exception e) { Log.Err("CompleteScare", e); }
        }

        public static void ChooseFake()
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 3 || Mode != 0 || StoryState.GetFlag("A2_WrongAccusation")) return;
                Mode = 3;
                Say(RatId, Lines.Pick("A2.rat.fake"));
                StoryState.SetInt("A2_FakeBackfire", Roll.Win(Variants.Rng("A2.fakeroll"), Variants.Chance("A2.fake", 60, 80)) ? 0 : 1); // 20-40% backfire, rolled once, stored; hu_roll can force it
                StoryState.SetFlag("A2_FakePending", true);
                Act2Quest.Current?.SyncEntries();
                Contact.Text(Lines.Pick("A2.fake"));
            }
            catch (Exception e) { Log.Err("ChooseFake", e); }
        }

        private static void ResolveFake()
        {
            StoryState.SetFlag("A2_FakePending", false);
            if (StoryState.GetInt("A2_FakeBackfire") == 1)
            {
                CaseFileSystem.Add(20, "fake info backfired");
                Contact.Text(Lines.Pick("A2.fakebad"));
            }
            else
            {
                CaseFileSystem.Add(-25, "fake info worked");
                Contact.Text(Lines.Pick("A2.fakegood"));
            }
            Finish();
        }

        private static void Finish()
        {
            Contact.ClearIf("A2");
            Beat = 4;
            StoryState.SetFlag("A2_Done", true);
            StoryState.Act = 3;
            Act2Quest.Current?.SyncEntries(); // completing the last entry auto-completes the quest
            try { Cash.Change(300, true, true); } catch (Exception e) { Log.Err("A2 reward cash", e); }
            try { LevelManager.AddXP(800); } catch (Exception e) { Log.Err("A2 reward xp", e); }
            Contact.Text(Lines.Pick("A2.end", Variants.Crew), null, 5f);
            Log.Msg("Act 2 complete. Act = 3");
        }

        // ---------- debug ----------
        public static void ForceNext(int n)
        {
            if (!Running) { Log.Msg("Act 2 is not running."); return; }
            switch (Beat)
            {
                case 1: while (Beat == 1) { int before = StoryState.GetInt("A2_Clues"); SendClue(); if (StoryState.GetInt("A2_Clues") == before) break; } break;
                case 2:
                    {
                        string id = n <= 1 ? RatId : StoryState.GetString(n == 2 ? "A2_Decoy1" : "A2_Decoy2");
                        Accuse(id); break;
                    }
                case 3:
                    if (Mode == 2) CompleteScare();
                    else if (Mode == 3) Log.Msg("Fake info pending: use hu_day.");
                    else if (n == 2) ChooseScare();
                    else if (n == 3) ChooseFake();
                    else ChoosePay();
                    break;
                default: Log.Msg("Nothing to advance."); break;
            }
        }

        private static T Safe<T>(Func<T> f, T def) { try { return f(); } catch { return def; } }
    }
}




