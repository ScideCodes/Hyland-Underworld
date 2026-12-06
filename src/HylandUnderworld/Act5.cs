using System;
using System.Linq;
using S1API.Entities.Equippables;
using S1API.Leveling;
using S1API.Map;
using S1API.Money;
using S1API.Messaging;
using S1API.Quests;
using S1API.Quests.Constants;

namespace HylandUnderworld
{
    /// <summary>Act 5 "War". Beat: 0 idle, 1 pick a side, 2 the night of the war (next day), 3 done.</summary>
    public sealed class Act5Quest : Quest
    {
        internal static Act5Quest Current;
        internal static bool NeedSync;

        protected override string Title => "War";
        protected override string Description => $"{Variants.Crew} and the Benzies are tearing Hyland Point apart. Pick a side or play both.";

        private QuestEntry _side, _night;

        protected override void OnCreated()
        {
            base.OnCreated();
            Current = this;
            _side = AddEntry("Pick a side (meet Vince)");
            _night = AddEntry("Survive the war night (next day)");
            NeedSync = true;
        }

        internal void SyncEntries()
        {
            int beat = Act5.Beat;
            Apply(_side, beat, 1);
            Apply(_night, beat, 2);
            if (beat == 1) Contact.SyncEntryPoint(_side, $"Pick a side with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
            if (beat == 2) Contact.SyncEntryPoint(_night, $"Survive the war night at {Act5.WarName} (map waypoint)", Actors.Get("crew1"));
        }

        private static void Apply(QuestEntry e, int beat, int idx)
        {
            if (e == null) return;
            if (beat > idx) { if (e.State != QuestState.Completed) e.Complete(); }
            else if (beat == idx) { if (e.State == QuestState.Inactive) e.Begin(); }
        }
    }

    internal static class Act5
    {
        // The outsider crew is a stored per-run name, so its button label is "Side with <crew>"; handlers match the "Side with " prefix (not the name) so they survive a reload.
        private const string LabelBenzie = "Side with the Benzies", LabelBoth = "Play both sides", SidePrefix = "Side with ";
        private static string LabelCrew => SidePrefix + Variants.Crew;
        // seed-picked per run: win odds, win payouts, loss cap.
        private static double Odds(int mode) => mode == 1 ? Variants.Chance("A5.ob", 62, 78, 2) : mode == 2 ? Variants.Chance("A5.oc", 48, 62, 2) : Variants.Chance("A5.od", 42, 58, 2);
        private static int Payout(int mode) => mode == 1 ? Variants.Num("A5.pb", 2000, 3200, 100) : mode == 2 ? Variants.Num("A5.pc", 3000, 4500, 100) : Variants.Num("A5.pd", 3500, 5000, 100);
        private static int LossCap => Variants.Num("A5.loss", 800, 1400, 100);
        private const float Swing = 0.25f; // influence is a 0..1 fraction per region; shifted in Docks + Downtown
        
        public static int Beat { get => StoryState.GetInt("A5_Beat"); private set => StoryState.SetInt("A5_Beat", value); }
        /// <summary>Beat-1 choice: 0 none, 1 Benzies, 2 outsider crew, 3 both.</summary>
        public static int Mode { get => StoryState.GetInt("A5_Mode"); private set => StoryState.SetInt("A5_Mode", value); }
        private static bool Started => StoryState.GetFlag("A5_Started");
        private static bool Done => StoryState.GetFlag("A5_Done");
        private static bool Running => Started && !Done;

        public static void OnHour()
        {
            if (!Started && !Done && StoryState.Act == 5 && StoryState.GetFlag("A4_Done")) Start("act 4 complete");
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 2 && Act5Quest.Current == null) CreateQuest();
        }

        /// <summary>Co-op guest, ~1/s: mirror the host's quest from the synced state (local quest object only; no story mutation).</summary>
        internal static void ClientTick(bool force = false)
        {
            if (Running && QuestGuard.Ready && Beat >= 1 && Beat <= 2 && Act5Quest.Current == null && (force || StorySync.Every("q5", 3f))) CreateQuest();
            if (Running && Beat == 2)
            {
                foreach (var r in WarCrew.Concat(WarBen))
                    if (Actors.IsActive(r) && Actors.IsDown(r)) StorySync.SendActorDown("role:" + r);
            }
        }

        public static void Poll()
        {
            if (Act5Quest.NeedSync && Act5Quest.Current != null) { Act5Quest.NeedSync = false; Act5Quest.Current.SyncEntries(); }
        }

        public static bool Start(string why)
        {
            if (!Net.IsHost) return false;
            if (Started) { Log.Msg("Act 5 already started."); return false; }
            Log.Msg("Starting Act 5: " + why);
            StoryState.SetFlag("A5_Started", true);
            StoryState.Act = 5;
            Mode = 0;
            Beat = 1;
            Log.Msg($"Act 5 scenario: crew={Variants.Crew} odds benzie/crew/both={Odds(1):P0}/{Odds(2):P0}/{Odds(3):P0} payouts={Payout(1)}/{Payout(2)}/{Payout(3)} lossCap={LossCap}");
            CreateQuest();
            SendOffer();
            SideEvents.Schedule(5);
            return true;
        }

        private static void CreateQuest()
        {
            try { if (QuestGuard.Adopt<Act5Quest>("War", q => { Act5Quest.Current = q; Act5Quest.NeedSync = true; })) return; QuestManager.CreateQuest<Act5Quest>(); }
            catch (Exception e) { Log.Err("Act5 CreateQuest", e); }
        }

        // ---------- beat 1 ----------
        private static void SendOffer()
        {
            var b = new Response { Label = LabelBenzie, Text = "Side with the Benzies." };
            var c = new Response { Label = LabelCrew, Text = SidePrefix + Variants.CrewMid + "." }; // label keeps the stored form for matching
            var both = new Response { Label = LabelBoth, Text = "Play both sides." };
            AttachHandler(b); AttachHandler(c); AttachHandler(both);
            // flavour from earlier choices: A3 tribute/sabotage, A4 arrest, A2 violence, Vince
            string crew = Variants.Crew;
            string flavour = StoryState.GetInt("A3_Mode") == 2 ? " " + Lines.Pick("A5.fl.tribute", crew)
                           : StoryState.GetInt("A3_Mode") == 1 ? " " + Lines.Pick("A5.fl.sab", crew)
                           : "";
            if (StoryState.GetFlag("A4_Arrested")) flavour += " " + Lines.Pick("A5.fl.arrest");
            if (StoryState.GetFlag("A2_Violent")) flavour += " " + Lines.Pick("A5.fl.violent");
            else if (StoryState.WorkingWithVince) flavour += " " + Lines.Pick("A5.fl.vince");
            Contact.Offer("A5.off", "vince", Lines.Pick("A5.offer", crew, flavour), new[] { b, c, both }, "MEET.vince");
            Contact.Point(() => Act5Quest.Current, "_side", $"Pick a side with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            if (r.Label == LabelBenzie) r.OnTriggered = () => Choose(1);
            else if (r.Label == LabelBoth) r.OnTriggered = () => Choose(3);
            else if (r.Label != null && r.Label.StartsWith(SidePrefix)) r.OnTriggered = () => Choose(2);
        }

        public static void Choose(int mode)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 1 || Mode != 0) return;
                Contact.ClearIf("A5");
                Mode = mode;
                bool ok = Roll.Win(Variants.Rng("A5.roll"), Odds(mode)); // rolled once, stored
                StoryState.SetInt("A5_Success", ok ? 1 : 0);
                // Real game system: shift the Benzie cartel's regional influence.
                // Benzies +, Cuervos -, both = no net shift. Note: simplification, the Cuervos have no real faction in the game.
                if (mode == 1) Shift(Swing);
                else if (mode == 2) Shift(-Swing);
                string msg = mode == 1 ? Lines.Pick("A5.b") : mode == 2 ? Lines.Pick("A5.c", Variants.Crew) : Lines.Pick("A5.both");
                Beat = 2;
                Act5Quest.Current?.SyncEntries();
                Contact.Text(msg);
                StartWar(mode, true);
            }
            catch (Exception e) { Log.Err("A5 Choose", e); }
        }

        private static void Shift(float amount)
        {
            try
            {
                var inf = S1API.Cartel.Cartel.Instance.Influence;
                float before = inf.GetInfluence(Region.Docks);
                inf.ChangeInfluence(Region.Docks, amount);
                inf.ChangeInfluence(Region.Downtown, amount);
                Log.Msg($"A5 cartel influence Docks {before} -> {inf.GetInfluence(Region.Docks)}, Downtown {inf.GetInfluence(Region.Downtown)} (amount {amount})");
            }
            catch (Exception e) { Log.Err("A5 Shift", e); }
        }

        // ---------- the war in the street: crew1/2 vs ben1/2, hostile to the player depending on the side ----------
        private static readonly string[] WarCrew = { "crew1", "crew2" }, WarBen = { "ben1", "ben2" };
        private static readonly string[] BenNames = { "Mateo", "Hector", "Rolo", "Nico", "Santiago", "Beto" };
        private static float _nextOrders;
        internal static string WarName => (Places.Find(Variants.Stored("P.A5.war")) ?? Places.Pick("war", "A5.war")).Name;

        private static void Orders()
        {
            for (int i = 0; i < 2; i++)
            {
                if (!Actors.IsDown(WarCrew[i])) Actors.Attack(WarCrew[i], !Actors.IsDown(WarBen[i]) ? WarBen[i] : WarBen[1 - i]);
                if (!Actors.IsDown(WarBen[i])) Actors.Attack(WarBen[i], !Actors.IsDown(WarCrew[i]) ? WarCrew[i] : WarCrew[1 - i]);
            }
        }

        internal static void StartWar(int mode, bool announce)
        {
            try
            {
                // not on top of the player or Vince: the war once spawned on Vince's lot and the hostile side jumped the player mid-dialogue
                var vp = Actors.Vince?.Position ?? Places.PlayerPos();
                var sp = Places.Pick("war", "A5.war", s => Places.AnyPlayerNear(s.Pos, 40f) || UnityEngine.Vector3.Distance(s.Pos, vp) < 40f);
                var pool = BenNames.ToList();
                var cpool = new System.Collections.Generic.List<string> { "Rico", "Dante", "Kane", "Viper", "Luca", "Ivan" }; // drawn without repeats: both fighters were "Rico" in game
                for (int i = 0; i < 2; i++)
                {
                    string bn = Variants.Pick("A5.bn" + i, pool.ToArray()); pool.Remove(bn);
                    string cn = Variants.Pick("A5.cn" + i, cpool.ToArray()); cpool.Remove(cn);
                    bool crewHostile = mode == 1 || mode == 3, benHostile = mode == 2 || mode == 3;
                    var off = new UnityEngine.Vector3(-3.5f, 0f, 2.5f * i);
                    Actors.Place(WarCrew[i], sp.Pos + off, crewHostile, sp.Pos);
                    Actors.Place(WarBen[i], sp.Pos - off, benHostile, sp.Pos);
                    Actors.Rename(WarCrew[i], cn, Variants.Crew);
                    Actors.Rename(WarBen[i], bn, "Benzies");
                    Actors.Arm(WarCrew[i], Actors.Weapon(i == 0 ? "baton" : "bottle"));
                    Actors.Arm(WarBen[i], Actors.Weapon(i == 0 ? "knife" : "bottle"));
                }
                Orders();
                _nextOrders = UnityEngine.Time.realtimeSinceStartup + 8f;
                Contact.Point(() => Act5Quest.Current, "_night", $"Survive the war night at {sp.Name} (map waypoint)", Actors.Get(WarCrew[0]));
                Log.Msg($"Act 5 war on at {sp.Name} {Actors.Fmt(sp.Pos)} (mode {mode})");
                if (announce) Contact.Text(Lines.Pick("A5.war", sp.Name, Variants.Crew));
            }
            catch (Exception e) { Log.Err("A5 StartWar", e); }
        }

        internal static void RestoreWorld()
        {
            if (Running && Beat == 2 && Mode != 0) StartWar(Mode, false);
            if (Running && Beat == 1 && !Contact.HasPending) { Log.Msg("A5: no pending offer after load, re-sending"); SendOffer(); } // pre-in-person saves
            else if (Running && Beat == 1)
                Contact.Point(() => Act5Quest.Current, "_side", $"Pick a side with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        internal static void OnGuestActorDown(string role)
        {
            if (!Net.IsHost || !Running || Beat != 2) return;
            if (!WarCrew.Contains(role) && !WarBen.Contains(role)) return;
            Actors.Disengage(role);
            Log.Msg($"Coop: Act 5 war actor {role} reported down by guest");
            Orders();
        }

        internal static void TickWorld()
        {
            if (!Running || Beat != 2 || UnityEngine.Time.realtimeSinceStartup < _nextOrders) return;
            _nextOrders = UnityEngine.Time.realtimeSinceStartup + 8f;
            Orders();
        }

        // ---------- beat 2: the night of the war, resolved on the next day ----------
        public static void OnDay()
        {
            if (!Running || Beat != 2) return;
            Resolve();
        }

        private static void Resolve()
        {
            int mode = Mode;
            bool ok = StoryState.GetInt("A5_Success") == 1; // the street fight is spectacle; the stored roll decides
            if (!ok || mode == 3)
            {
                // ambush on the player: seeded delay, crew3 (outsiders) and/or ben2 (Benzies)
                var amb = mode == 1 ? new[] { "crew3" } : mode == 2 ? new[] { "ben2" } : new[] { "crew3", "ben2" };
                Actors.Rename("crew3", Variants.Pick("A5.am1", new[] { "Rico", "Dante", "Kane", "Viper" }), Variants.Crew);
                Actors.Rename("ben2", Variants.Pick("A5.am2", BenNames), "Benzies");
                Ambush.Schedule(mode == 3 ? "played both sides" : "lost the war", Variants.Num("A5.amb", 6, 40, 2), amb);
                Contact.Text(Lines.Pick("A5.ambush"));
            }
            if (ok)
            {
                int cash = Payout(mode);
                try { Cash.Change(cash, true, true); } catch (Exception e) { Log.Err("A5 win cash", e); }
                if (mode == 3) CaseFileSystem.Add(5, "double-dealing noticed");
                Contact.Text(mode == 1 ? Lines.Pick("A5.winb", cash, Variants.Crew) : mode == 2 ? Lines.Pick("A5.winc", cash, Variants.Crew) : Lines.Pick("A5.winboth", cash));
            }
            else
            {
                float have = Safe(() => Money.GetCashBalance(), 0f);
                int loss = (int)Math.Min((float)LossCap, have);
                try { if (loss > 0) Cash.Change(-loss, true, true); } catch (Exception e) { Log.Err("A5 loss cash", e); }
                CaseFileSystem.Add(mode == 3 ? 15 : 10, "war spilled into the streets");
                Contact.Text(mode == 3 ? Lines.Pick("A5.lossboth", loss) : Lines.Pick("A5.loss", loss));
            }
            Finish();
        }

        private static void Finish()
        {
            Contact.ClearIf("A5");
            Beat = 3;
            StoryState.SetFlag("A5_Done", true);
            Actors.ParkAll("crew1", "crew2", "ben1", "ben2");
            StoryState.Act = 6;
            try { Cash.Change(750, true, true); } catch (Exception e) { Log.Err("A5 reward cash", e); }
            try { LevelManager.AddXP(1500); } catch (Exception e) { Log.Err("A5 reward xp", e); }
            Act5Quest.Current?.SyncEntries();
            Contact.Text(Lines.Pick("A5.end"), null, 5f);
            Log.Msg("Act 5 complete. Act = 6");
        }

        // ---------- debug ----------
        public static void ForceNext(int n)
        {
            if (!Running) { Log.Msg("Act 5 is not running."); return; }
            switch (Beat)
            {
                case 1: Choose(n < 1 || n > 3 ? 1 : n); break;
                case 2: Resolve(); break;
                default: Log.Msg("Nothing to advance."); break;
            }
        }

        private static T Safe<T>(Func<T> f, T def) { try { return f(); } catch { return def; } }
    }
}




