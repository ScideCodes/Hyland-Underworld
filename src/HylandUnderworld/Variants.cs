using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MelonLoader.Utils;
using S1API.Money;
using GCustomer = Il2CppScheduleOne.Economy.Customer;

namespace HylandUnderworld
{
    /// <summary>Cross-playthrough memory: UserData\HylandUnderworld\history.json keeps the picks of the last 3 runs (hand-rolled JSON, no extra libs).</summary>
    internal static class History
    {
        private sealed class RunRec { public int Seed; public Dictionary<string, string> Picks = new Dictionary<string, string>(); }
        private static List<RunRec> _runs; // oldest first
        private static string PathFile => System.IO.Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "history.json");
        private static string Clean(string s) => (s ?? "").Replace("\"", "'").Replace("\\", "/");

        private static void Load()
        {
            if (_runs != null) return;
            _runs = new List<RunRec>();
            try
            {
                if (!File.Exists(PathFile)) return;
                string txt = File.ReadAllText(PathFile);
                foreach (Match m in Regex.Matches(txt, "\\{\"seed\":(-?\\d+),\"picks\":\\{(.*?)\\}\\}", RegexOptions.Singleline))
                {
                    var r = new RunRec { Seed = int.Parse(m.Groups[1].Value) };
                    foreach (Match p in Regex.Matches(m.Groups[2].Value, "\"([^\"]*)\":\"([^\"]*)\"")) r.Picks[p.Groups[1].Value] = p.Groups[2].Value;
                    _runs.Add(r);
                }
            }
            catch (Exception e) { Log.Err("History.Load", e); }
        }

        private static void Save()
        {
            try
            {
                var sb = new StringBuilder("{\"runs\":[");
                sb.Append(string.Join(",", _runs.Select(r => "{\"seed\":" + r.Seed + ",\"picks\":{" + string.Join(",", r.Picks.Select(kv => $"\"{Clean(kv.Key)}\":\"{Clean(kv.Value)}\"")) + "}}")));
                sb.Append("]}");
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PathFile));
                File.WriteAllText(PathFile, sb.ToString());
            }
            catch (Exception e) { Log.Err("History.Save", e); }
        }

        private static void Trim() { while (_runs.Count > 3) _runs.RemoveAt(0); }

        public static void StartRun(int seed)
        {
            Load();
            _runs.RemoveAll(r => r.Seed == seed);
            _runs.Add(new RunRec { Seed = seed });
            Trim(); Save();
        }

        public static void Record(int seed, string key, string val)
        {
            Load();
            var r = _runs.LastOrDefault(x => x.Seed == seed);
            if (r == null) { r = new RunRec { Seed = seed }; _runs.Add(r); Trim(); }
            r.Picks[key] = val;
            Save();
        }

        /// <summary>Picks of the runs before this one, newest first (at most 2).</summary>
        public static List<Dictionary<string, string>> Previous(int seed)
        {
            Load();
            return _runs.Where(r => r.Seed != seed).Reverse().Take(2).Select(r => r.Picks).ToList();
        }
    }

    /// <summary>The run profile: one seed per playthrough, stored in the save.</summary>
    internal static class Run
    {
        internal static int? Forced;
        public static int Seed => StoryState.GetInt("RunSeed");
        private static int NewSeed() => new Random(Guid.NewGuid().GetHashCode()).Next(1, int.MaxValue);

        /// <summary>Old saves (and fresh ones) without a seed get one on load.</summary>
        public static void Ensure()
        {
            if (!Core.WorldLoaded || Seed != 0 || (Net.Coop && !Net.IsHost)) return; // wait until the saved seed has loaded
            StoryState.SetInt("RunSeed", Forced ?? NewSeed());
            Log.Msg("Run seed created: " + Seed);
        }

        /// <summary>Act 1 start: new seed, previous picks cleared, run registered in history.json.</summary>
        public static void NewRun()
        {
            int s = Forced ?? NewSeed();
            Forced = null;
            StoryState.RemovePrefix("V_"); StoryState.RemovePrefix("SE_");
            StoryState.SetInt("RunSeed", s);
            History.StartRun(s);
            Log.Msg("New run, seed " + s);
        }

        /// <summary>hu_seed: force a seed. Before Act 1 it is used by the next NewRun; afterwards it applies to every pick made from now on.</summary>
        public static void Set(int s)
        {
            if (!StoryState.Act1Started) Forced = s;
            StoryState.SetInt("RunSeed", s);
            History.StartRun(s);
            Log.Msg("Run seed forced: " + s);
        }
    }

    /// <summary>Seeded, saved, history-avoiding picks. Every variant ever chosen is stored in StoryState (keys V_*), so save/reload is stable.</summary>
    internal static class Variants
    {
        private static int Fnv(string s) { unchecked { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return (int)h; } }
        public static Random Rng(string key) { Run.Ensure(); return new Random(unchecked(Run.Seed * 7919 + Fnv(key))); }

        public static string Stored(string key) => StoryState.GetString("V_" + key);

        public static string Pick(string key, params string[] ids)
        {
            if (ids == null || ids.Length == 0) return null;
            Run.Ensure();
            string st = Stored(key);
            if (st != null && ids.Contains(st)) return st;
            if (Net.Coop && !Net.IsHost) return ids[0]; // co-op guest: only the host picks; until its snapshot has the value, show a stable placeholder and store nothing
            var prev = History.Previous(Run.Seed);
            bool Used(Dictionary<string, string> p, string id) => p.TryGetValue(key, out var v) && v == id;
            var cands = ids.Where(i => !prev.Any(p => Used(p, i))).ToArray();                  // avoid the last 2 runs
            if (cands.Length == 0 && prev.Count > 0) cands = ids.Where(i => !Used(prev[0], i)).ToArray(); // else avoid the last run
            if (cands.Length == 0) cands = ids;
            string pick = cands[Rng(key).Next(cands.Length)];
            StoryState.SetString("V_" + key, pick);
            History.Record(Run.Seed, key, pick);
            return pick;
        }

        public static int Num(string key, int lo, int hi, int step = 1)
        {
            var ids = new List<string>();
            for (int v = lo; v <= hi; v += step) ids.Add(v.ToString());
            return int.Parse(Pick(key, ids.ToArray()));
        }

        public static double Chance(string key, int loPct, int hiPct, int step = 5) => Num(key, loPct, hiPct, step) / 100.0;

        public static readonly string[] CrewPool = { "Los Cuervos", "The Black Sparrows", "The Red Harbor Boys", "The Ironjaws", "Los Hermanos Vega" };
        public static readonly string[] LeadPool = { "Agent Reyes", "Captain Dunmore", "Inspector Kessler", "Marshal Voss", "Detective Hale" };
        /// <summary>Outsider crew for this run, stored; every act and reply button uses it.</summary>
        public static string Crew => Pick("A3.crew", CrewPool);
        /// <summary>Crew name for mid-sentence use: "The Red Harbor Boys" -> "the Red Harbor Boys".</summary>
        public static string CrewMid { get { var c = Crew; return c != null && c.StartsWith("The ") ? "the " + c.Substring(4) : c; } }
        public static string Lead => Pick("A4.lead", LeadPool);

        public static string Describe()
        {
            var picks = StoryState.AllStrings().Where(kv => kv.Key.StartsWith("V_")).OrderBy(kv => kv.Key).Select(kv => $"{kv.Key.Substring(2)}={kv.Value}");
            return $"seed={Run.Seed} picks[{string.Join(", ", picks)}]";
        }
    }

    /// <summary>Every Vince message has several written variants; the variant is a stored, history-avoiding pick.</summary>
    internal static class Lines
    {
        public static string Pick(string key, params object[] args)
        {
            if (!LineTable.T.TryGetValue(key, out var v)) { Log.Warn("Lines: missing key " + key); return key; }
            string idx = Variants.Pick("T." + key, Enumerable.Range(0, v.Length).Select(i => i.ToString()).ToArray());
            try
            {
                var s = string.Format(v[int.Parse(idx)], args);
                var cr = Variants.Crew; if (cr != null && cr.StartsWith("The ")) s = System.Text.RegularExpressions.Regex.Replace(s, @"(?<![.!?]) " + System.Text.RegularExpressions.Regex.Escape(cr), " " + Variants.CrewMid); // "Side with The X" mid-sentence, but keep "region. The X"
                return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s; // "{0} is a war zone" with "the fast food lot"
            }
            catch (Exception e) { Log.Err("Lines.Pick " + key, e); return v[0]; }
        }
    }

    /// <summary>All story cash changes go through here so the Act 1/3 goals and Vince's cut ignore mod rewards.</summary>
    internal static class Cash
    {
        public static bool Suppress;
        public static float Balance { get { try { return Money.GetCashBalance(); } catch { return 0f; } } }
        public static void Change(float amount, bool visualize = true, bool sound = true)
        {
            // Flush real earnings before changing cash, then update poll baselines while suppression is still active.
            // Money.OnBalanceChanged does not fire for every native cash edit.
            if (!Suppress && Core.WorldLoaded) CashSync.Poll();
            bool wasSuppressed = Suppress;
            Suppress = true;
            float before = Balance;
            try { Money.ChangeCashBalance(amount, visualize, sound); }
            finally { Act1.OnBalanceChanged(); Act3.OnBalanceChanged(); CashSync.Resync(); Cut.Resync(); Suppress = wasSuppressed; Log.Msg($"cash {before:F2} {amount:+0;-0} -> {Balance:F2}"); }
        }
    }

    /// <summary>Act 1 choice consequence: with Vince, 10% of each day's cash earnings (balance increases, mod rewards skipped) goes to him; Case File decay is doubled (CaseFileSystem).</summary>
    internal static class Cut
    {
        private static float _last = -1f;
        public static bool Active => StoryState.WorkingWithVince && StoryState.Act1Done;
        public static void Resync() { _last = Cash.Balance; }

        public static void OnBalanceChanged()
        {
            float now = Cash.Balance;
            if (_last >= 0f && now > _last && !Cash.Suppress && Active)
                StoryState.SetInt("Cut_Day", StoryState.GetInt("Cut_Day") + (int)(now - _last));
            _last = now;
        }

        public static void OnDay()
        {
            int earned = StoryState.GetInt("Cut_Day");
            StoryState.SetInt("Cut_Day", 0);
            if (!Active) return;
            int cut = Math.Min((int)(earned * 0.10f), (int)Cash.Balance);
            if (cut < 1) return;
            Cash.Change(-cut);
            Log.Msg($"Vince's cut: ${cut} of ${earned} earned today");
            Contact.Text(Lines.Pick("Cut.take", cut, earned));
        }
    }

    /// <summary>Beat-1 goals shared by Acts 1 and 3: earn $X (balance increases) or complete N deals (Customer.onDealCompleted).</summary>
    internal static class Goal
    {
        public static string Kind(string p) => Variants.Pick(p + ".kind", "cash", "deals");
        public static int Target(string p)
        {
            bool cash = Kind(p) == "cash";
            return p == "A1" ? (cash ? Variants.Num("A1.cash", 800, 1500, 100) : Variants.Num("A1.deals", 6, 12))
                             : (cash ? Variants.Num("A3.cash", 1200, 2000, 100) : Variants.Num("A3.deals", 10, 16));
        }
        public static string Ask(string p, bool lower)
        {
            string s = Kind(p) == "cash" ? $"Clear ${Target(p):N0} in cash" : $"Close {Target(p)} deals";
            return lower ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;
        }
        public static string Title(string p, int progress)
        {
            int t = Target(p);
            return Kind(p) == "cash" ? $"Earn ${t:N0} in cash ({Math.Min(t, progress)}/{t})" : $"Close {t} deals ({Math.Min(t, progress)}/{t})";
        }
        public static string Objective(string p) => Kind(p) == "cash" ? $"Earn ${Target(p):N0} in cash." : $"Complete {Target(p)} deals.";
    }

    /// <summary>Counts real customer deals via Customer.onDealCompleted (listener per customer, hooked once).</summary>
    internal static class DealHook
    {
        private static readonly HashSet<string> Hooked = new HashSet<string>();
        private static readonly List<Action> Unhook = new();
        public static void Clear() {
            foreach(var detach in Unhook) { try { detach(); } catch { /* Native object can be destroyed before pre-scene callback. */ } }
            Unhook.Clear(); Hooked.Clear(); LastHostDeal = -999f;
        }

        public static void HookAll()
        {
            try
            {
                foreach (var src in new[] { GCustomer.UnlockedCustomers, GCustomer.LockedCustomers })
                {
                    if (src == null) continue;
                    for (int i = 0; i < src.Count; i++)
                    {
                        var c = src[i]; string id = c?.NPC?.ID;
                        if (c == null || string.IsNullOrEmpty(id) || !Hooked.Add(id)) continue;
                        try
                        {
                            var ev = c.onDealCompleted;
                            if (ev == null) { Hooked.Remove(id); continue; }
                            var cust = c;
                            UnityEngine.Events.UnityAction callback = (UnityEngine.Events.UnityAction)(() => OnCustomerDeal(cust));
                            ev.AddListener(callback); Unhook.Add(() => ev.RemoveListener(callback));
                        }
                        catch (Exception e) { Hooked.Remove(id); Log.Err("hook deal", e); }
                    }
                }
            }
            catch (Exception e) { Log.Err("DealHook.HookAll", e); }
        }

        internal static float LastHostDeal = -999f;
        public static void OnDeal() => OnCustomerDeal(null);
        public static void OnCustomerDeal(GCustomer cust)
        {
            try
            {
                string cid = cust?.NPC?.ID ?? "";
                if (!Net.IsHost) { Net.Send("story.deal", cid); Log.Msg($"DealHook: deal ({cid}) -> host"); return; } // the host counts guests' deals
                LastHostDeal = UnityEngine.Time.realtimeSinceStartup;
                Act1.OnDeal(); Act3.OnDeal();
                if (cust != null)
                {
                    TurfMapApp.OnCustomerDeal(cust);
                    CustomerFavs.RecordDeal(cid, cust.CurrentContract != null ? cust.CurrentContract.Payment : 0f);
                    Overdose.OnCustomerDeal(cust);
                }
            }
            catch (Exception e) { Log.Err("OnDeal", e); }
        }
    }
}
