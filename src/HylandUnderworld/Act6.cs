using System;
using S1API.Leveling;
using S1API.Money;
using S1API.Messaging;
using S1API.Quests;
using S1API.Quests.Constants;

namespace HylandUnderworld
{
    /// <summary>Act 6 "Endgame". Beat: 0 idle, 1 Vince offers the endings, 2 done (Act = 7, StoryState string "Ending" set).</summary>
    public sealed class Act6Quest : Quest
    {
        internal static Act6Quest Current;
        internal static bool NeedSync;

        protected override string Title => "Endgame";
        protected override string Description => "Everything you built is coming due. Decide how this ends.";

        private QuestEntry _decide;

        protected override void OnCreated()
        {
            base.OnCreated();
            Current = this;
            _decide = AddEntry("Decide how it ends (meet Vince)");
            NeedSync = true;
        }

        internal void SyncEntries()
        {
            int beat = Act6.Beat;
            if (_decide == null) return;
            if (beat > 1) { if (_decide.State != QuestState.Completed) _decide.Complete(); }
            else if (beat == 1)
            {
                if (_decide.State == QuestState.Inactive) _decide.Begin();
                Contact.SyncEntryPoint(_decide, $"Decide how it ends with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
            }
        }
    }

    internal static class Act6
    {
        // Rules in one place. Kingpin: won the war + cash on hand. Clean Exit: pay the sum. Informant: always. Prison: forced by the Case File.
        // seed-picked per run: Kingpin gate/payout 8000-14000, Clean Exit price 12000-20000, Prison threshold 88-94, fine 4000-6000.
        private static int PrisonCase => Variants.Num("A6.prison", 88, 94);
        private static int KingpinCash => Variants.Num("A6.king", 8000, 14000, 1000);
        private static int CleanCost => Variants.Num("A6.clean", 12000, 20000, 1000);
        private static int PrisonFine => Variants.Num("A6.fine", 4000, 6000, 500);
        // The Clean Exit price changes per run, so its button label is "Cash out clean ($N)"; handlers match the prefix.
        private const string LabelKing = "Take the whole city", LabelCleanPrefix = "Cash out clean", LabelInform = "Flip on the cartel";
        private static string LabelClean => $"{LabelCleanPrefix} (${CleanCost:N0})";

        public static int Beat { get => StoryState.GetInt("A6_Beat"); private set => StoryState.SetInt("A6_Beat", value); }
        private static bool Started => StoryState.GetFlag("A6_Started");
        private static bool Done => StoryState.GetFlag("A6_Done");
        private static bool Running => Started && !Done;
        public static string Ending => StoryState.GetString("Ending");

        private static float Held => Safe(() => Money.GetCashBalance(), 0f);
        private static bool CanKing => StoryState.GetInt("A5_Success") == 1 && Held >= KingpinCash;
        private static bool CanClean => Held >= CleanCost;

        public static void OnHour()
        {
            if (!Started && !Done && StoryState.Act == 6 && StoryState.GetFlag("A5_Done")) Start("act 5 complete");
            if (!Running) return;
            if (QuestGuard.Ready && Beat == 1 && Act6Quest.Current == null) CreateQuest();
            if (Beat == 1 && StoryState.CaseFile >= PrisonCase) { Finish("Prison"); return; } // the file filled up while Vince waited
            // player earned enough since the last offer: Vince texts again with the new option
            int cur = (CanKing ? 1 : 0) | (CanClean ? 2 : 0);
            if (Beat == 1 && (cur & ~StoryState.GetInt("A6_Offer")) != 0) { Log.Msg("A6: new ending unlocked, re-offering"); SendOffer(); }
        }

        /// <summary>Co-op guest, ~1/s: mirror the host's quest from the synced state (local quest object only; no story mutation).</summary>
        internal static void ClientTick(bool force = false)
        {
            if (Running && QuestGuard.Ready && Beat == 1 && Act6Quest.Current == null && (force || StorySync.Every("q6", 3f))) CreateQuest();
        }

        public static void Poll()
        {
            if (Act6Quest.NeedSync && Act6Quest.Current != null) { Act6Quest.NeedSync = false; Act6Quest.Current.SyncEntries(); }
        }

        public static bool Start(string why)
        {
            if (!Net.IsHost) return false;
            if (Started) { Log.Msg("Act 6 already started."); return false; }
            Log.Msg("Starting Act 6: " + why);
            StoryState.SetFlag("A6_Started", true);
            StoryState.Act = 6;
            Beat = 1;
            Log.Msg($"Act 6 scenario: kingpin gate={KingpinCash} clean={CleanCost} prisonAt={PrisonCase} fine={PrisonFine}");
            CreateQuest();
            SideEvents.Schedule(6);
            if (StoryState.CaseFile >= PrisonCase) { Contact.Text(Lines.Pick("A6.arrest")); Finish("Prison"); return true; }
            SendOffer();
            return true;
        }

        private static void CreateQuest()
        {
            try { if (QuestGuard.Adopt<Act6Quest>("Endgame", q => { Act6Quest.Current = q; Act6Quest.NeedSync = true; })) return; QuestManager.CreateQuest<Act6Quest>(); }
            catch (Exception e) { Log.Err("Act6 CreateQuest", e); }
        }

        internal static void RestoreWorld()
        {
            if (Running && Beat == 1 && !Contact.HasPending) { Log.Msg("A6: no pending offer after load, re-sending"); SendOffer(); } // pre-in-person saves
        }

        private static void SendOffer()
        {
            var opts = new System.Collections.Generic.List<Response>();
            if (CanKing) opts.Add(new Response { Label = LabelKing, Text = "I'm taking the whole city." });
            if (CanClean) opts.Add(new Response { Label = LabelClean, Text = "Wipe my file. I'm out." });
            opts.Add(new Response { Label = LabelInform, Text = "I'll flip on the cartel." });
            foreach (var r in opts) AttachHandler(r);
            Log.Msg($"A6 offer: case={StoryState.CaseFile} cash={Held} won_war={StoryState.GetInt("A5_Success")} -> kingpin={CanKing} clean={CanClean} informant=True");
            string head = Lines.Pick("A6.intro");
            bool wonWar = StoryState.GetInt("A5_Success") == 1;
            head += CanKing ? Lines.Pick("A6.k1") : wonWar ? Lines.Pick("A6.k2", KingpinCash) : "";
            head += CanClean ? Lines.Pick("A6.c1", CleanCost) : Lines.Pick("A6.c2", CleanCost);
            head += Lines.Pick(CanKing || CanClean ? "A6.inf.a" : "A6.inf.b") + Lines.Pick(StoryState.CaseFile >= 60 ? "A6.hurry" : "A6.choose");
            StoryState.SetInt("A6_Offer", (CanKing ? 1 : 0) | (CanClean ? 2 : 0)); // re-offered on the hour when a new option unlocks
            Contact.Offer("A6.end", "vince", head, opts.ToArray(), "MEET.vince");
            Contact.Point(() => Act6Quest.Current, "_decide", $"Decide how it ends with Vince at {Contact.VinceWhere()} (map waypoint)", Actors.Vince);
        }

        // Also used by VinceNpc.OnResponseLoaded after a save/load.
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            if (r.Label == LabelKing) r.OnTriggered = () => Choose("Kingpin");
            else if (r.Label != null && r.Label.StartsWith(LabelCleanPrefix)) r.OnTriggered = () => Choose("Clean Exit");
            else if (r.Label == LabelInform) r.OnTriggered = () => Choose("Informant");
        }

        public static void Choose(string ending, bool force = false)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!Running || Beat != 1) return;
                if (!force)
                {
                    if (StoryState.CaseFile >= PrisonCase) { Finish("Prison"); return; }
                    if (ending == "Kingpin" && !CanKing) { Contact.Text(Lines.Pick("A6.noking")); return; }
                    if (ending == "Clean Exit" && !CanClean) { Contact.Text(Lines.Pick("A6.noclean", CleanCost)); return; }
                }
                Finish(ending);
            }
            catch (Exception e) { Log.Err("A6 Choose", e); }
        }

        private static void Finish(string ending)
        {
            if (Done) return;
            string card, text;
            switch (ending)
            {
                case "Kingpin":
                    Cash2(KingpinCash); XP(5000);
                    text = Lines.Pick("A6.tk");
                    card = "You won the war and kept the cash. Nobody moves product in Hyland Point without your say. The file is still open, but nobody dares to read it.";
                    break;
                case "Clean Exit":
                    Cash2(-CleanCost); CaseFileSystem.Add(-100, "clean exit: file wiped"); XP(3000);
                    text = Lines.Pick("A6.tc");
                    card = $"${CleanCost:N0} bought a clean slate. No file, no empire, no enemies. You walk out of Hyland Point as nobody, exactly as you wanted.";
                    break;
                case "Informant":
                    Cash2(-(int)(Held * 0.5f)); CaseFileSystem.Add(-100, "informant: file reset"); XP(2000);
                    text = Lines.Pick("A6.ti");
                    card = "The task force took the cartel apart on your word. Your file is closed, your money half gone, and nobody in the city will ever trust you again.";
                    break;
                default: // Prison
                    ending = "Prison";
                    Cash2(-(int)Math.Min(PrisonFine, Held)); CaseFileSystem.Add(-100, "prison: sentence served");
                    text = Lines.Pick("A6.tp");
                    card = "The Case File hit the ceiling. The raid came at dawn. You paid the fine, did the time, and walked out into a city that moved on without you.";
                    break;
            }
            StoryState.SetString("EndingCard", card); // guests show the same card (StorySync)
            StoryState.SetString("Ending", ending);
            StoryState.SetFlag("A6_Done", true);
            Beat = 2;
            Actors.ParkAll("crew1", "crew2", "crew3", "ben1", "ben2", "det"); Ambush.Cancel();
            StoryState.Act = 7; // story complete, free roam from here
            Contact.ClearPending(true);
            Act6Quest.Current?.SyncEntries();
            Contact.Text(text);
            EndingCard.Show(ending.ToUpperInvariant(), card);
            Log.Msg($"Act 6 complete. Ending = {ending}. Act = 7");
        }

        private static void Cash2(int amount)
        {
            try { if (amount != 0) Cash.Change(amount, true, true); } catch (Exception e) { Log.Err("A6 cash", e); }
        }
        private static void XP(int n) { try { LevelManager.AddXP(n); } catch (Exception e) { Log.Err("A6 xp", e); } }

        // ---------- debug ----------
        /// <summary>1 kingpin, 2 clean, 3 informant, 4 prison. Rules apply unless the second arg is "force".</summary>
        public static void ForceNext(int n, bool force)
        {
            if (!Running) { Log.Msg("Act 6 is not running."); return; }
            if (Beat != 1) { Log.Msg("Nothing to advance."); return; }
            if (n == 4) { Finish("Prison"); return; }
            Choose(n == 1 ? "Kingpin" : n == 2 ? "Clean Exit" : "Informant", force);
        }

        private static T Safe<T>(Func<T> f, T def) { try { return f(); } catch { return def; } }
    }
}




