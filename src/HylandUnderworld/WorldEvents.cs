using System;
using System.Linq;
using S1API.Law;

namespace HylandUnderworld
{
    /// <summary>Daily random world events (Act >= 2). One at a time, reverted at the next day pass.</summary>
    internal static class WorldEvents
    {
        private const double DailyChance = 0.35;
        
        public static readonly string[] Names = { "Police crackdown", "Supply shortage", "Festival in town", "Market crash", "Quiet streets", "Press attention" };

        public static string Active => StoryState.GetString("WE_Active");

        public static void OnDay()
        {
            string prev = Active;
            End();
            // seeded: the draw depends on the run seed and a per-run day counter (no extra Random state to save)
            int n = StoryState.GetInt("WE_N"); StoryState.SetInt("WE_N", n + 1);
            var rng = Variants.Rng("WE." + n);
            if (StoryState.Act < 2 || rng.NextDouble() >= DailyChance) return;
            var choices = Names.Where(x => x != prev).ToArray(); // never the same event two days running
            Start(choices[rng.Next(choices.Length)]);
        }

        public static void End()
        {
            string a = Active;
            if (string.IsNullOrEmpty(a)) return;
            try
            {
                int delta = StoryState.GetInt("WE_Delta");
                if (delta != 0) LawController.ChangeIntensity(-delta);
                Log.Msg($"World event over: {a} (law intensity {-delta:+#;-#;0})");
            }
            catch (Exception e) { Log.Err("WorldEvents.End", e); }
            StoryState.SetString("WE_Active", "");
            StoryState.SetInt("WE_Delta", 0);
        }

        public static bool Start(string name)
        {
            string ev = Names.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))
                        ?? Names.FirstOrDefault(n => n.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
            if (ev == null) { Log.Msg("Unknown event. Options: " + string.Join(", ", Names) + ", none"); return false; }
            End();
            StoryState.SetString("WE_Active", ev);
            StoryState.SetInt("WE_Delta", 0);
            Log.Msg("World event: " + ev);
            try
            {
                switch (ev)
                {
                    case "Police crackdown":
                        int before = LawController.Intensity;
                        LawController.ChangeIntensity(2f);
                        StoryState.SetInt("WE_Delta", LawController.Intensity - before); // actual change, in case of clamping
                        Contact.Text(Lines.Pick("WE.crackdown"));
                        break;
                    case "Supply shortage":
                        // shortcut: flavour only; real effect needs a writable supplier-stock/price API (ProductManager.GetPrice is read-only).
                        Contact.Text(Lines.Pick("WE.shortage"));
                        break;
                    case "Festival in town":
                        // shortcut: no customer-demand API; only the extra-eyes Case File bump is real.
                        CaseFileSystem.Add(3, "festival crowds");
                        Contact.Text(Lines.Pick("WE.festival"));
                        break;
                    case "Market crash":
                        // shortcut: flavour only; real effect needs a writable street-price/demand API.
                        Contact.Text(Lines.Pick("WE.crash"));
                        break;
                    case "Quiet streets":
                        CaseFileSystem.Add(-3, "quiet streets");
                        Contact.Text(Lines.Pick("WE.quiet"));
                        break;
                    case "Press attention":
                        CaseFileSystem.Add(4, "press attention");
                        Contact.Text(Lines.Pick("WE.press"));
                        break;
                }
            }
            catch (Exception e) { Log.Err("WorldEvents.Start", e); }
            return true;
        }
    }
}

