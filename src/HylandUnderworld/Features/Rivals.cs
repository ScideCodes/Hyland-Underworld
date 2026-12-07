using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using S1API.Console;
using S1API.Entities.Equippables;
using S1API.Money;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 1: Rival dealers (2-3 seeded crews per run).
    /// Undercut prices, steal customers in weakly held neighborhoods, and fight back when confronted.
    /// Counters: beat down in person, scare via dialogue, report to police, or undercut on quality/turf.
    /// Rivals can retaliate (ambush or rob a player dealer). Synced via StoryState ("RIV_*").
    /// </summary>
    internal static class Rivals
    {
        internal sealed class CrewDef
        {
            public int Index;
            public string Role => "rival_" + Index;
            public string CrewName, BossFirst, BossLast, FocusDrug, SpotId;
            public EMapRegion HomeRegion;
            public int UndercutPct;
        }

        private static readonly string[] CrewNames = { "Southside Cartel", "Harbor Boys", "Redline Outfit", "Eastgate Syndicate", "Docks Kings", "Nightshade Crew" };
        private static readonly string[] Firsts = { "Marco", "Devon", "Nikita", "Hector", "Zane", "Victor", "Rico", "Julian" };
        private static readonly string[] Lasts = { "Reyes", "Cole", "Vance", "Moreno", "Kovacs", "Diaz", "Mercer", "Santos" };
        private static readonly string[] Drugs = { "molly", "crack", "lean", "ketamine", "oxy", "xanax", "tar" };
        private static readonly (EMapRegion reg, string spot)[] TurfSpots =
        {
            (EMapRegion.Northtown, "m_pizza"),
            (EMapRegion.Westville, "w_west"),
            (EMapRegion.Downtown, "m_plaza"),
            (EMapRegion.Docks, "s_billy"),
            (EMapRegion.Suburbia, "m_deal"),
            (EMapRegion.Uptown, "m_med"),
        };

        private static readonly List<CrewDef> ActiveCrews = new List<CrewDef>();
        private static int? _builtSeed;
        private static int Clock => StoryState.GetInt("SE_Clock");

        internal static void ResetRuntime() { ActiveCrews.Clear(); _builtSeed = null; }

        private static int CrewCount => Variants.Num("RIV.count", 2, 3);

        private static void EnsureBuilt()
        {
            if (!Core.WorldLoaded || (!Net.IsHost && !StorySync.HaveSnap)) return;
            Run.Ensure();
            if (_builtSeed == Run.Seed) return;
            ActiveCrews.Clear(); _builtSeed = Run.Seed;
            int count = CrewCount;
            var usedReg = new HashSet<EMapRegion>();
            var usedCrews = new HashSet<string>();
            var usedFirst = new HashSet<string>();
            var usedLast = new HashSet<string>();
            var usedDrug = new HashSet<string>();
            for (int i = 0; i < count; i++)
            {
                string[] Avail(string[] pool, HashSet<string> used) { var a = pool.Where(x => !used.Contains(x)).ToArray(); return a.Length > 0 ? a : pool; }
                string cName = Variants.Pick($"RIV.{i}.name", Avail(CrewNames, usedCrews)); usedCrews.Add(cName);
                string first = Variants.Pick($"RIV.{i}.fn", Avail(Firsts, usedFirst)); usedFirst.Add(first);
                string last = Variants.Pick($"RIV.{i}.ln", Avail(Lasts, usedLast)); usedLast.Add(last);
                string drug = Variants.Pick($"RIV.{i}.drug", Avail(Drugs, usedDrug)); usedDrug.Add(drug);
                int cut = Variants.Num($"RIV.{i}.cut", 12, 24, 2);
                var candidates = TurfSpots.Where(s => !usedReg.Contains(s.reg)).ToArray();
                if (candidates.Length == 0) candidates = TurfSpots;
                string pickSpot = Variants.Pick($"RIV.{i}.spot", candidates.Select(c => c.spot).ToArray());
                var ts = TurfSpots.FirstOrDefault(c => c.spot == pickSpot);
                if (string.IsNullOrEmpty(ts.spot)) ts = candidates[0];
                usedReg.Add(ts.reg);
                ActiveCrews.Add(new CrewDef
                {
                    Index = i,
                    CrewName = cName,
                    BossFirst = first,
                    BossLast = last,
                    FocusDrug = drug,
                    SpotId = ts.spot,
                    HomeRegion = ts.reg,
                    UndercutPct = cut
                });
            }
        }

        internal static IReadOnlyList<CrewDef> AllCrews() { EnsureBuilt(); return ActiveCrews; }
        internal static bool IsBeaten(int i) => StoryState.GetInt($"RIV_{i}_DownUntil") > Clock;
        internal static int StealsOf(int i) => StoryState.GetInt($"RIV_{i}_Steals");
        internal static string StatusWord(int i) => IsBeaten(i) ? $"OUT ({StoryState.GetInt($"RIV_{i}_DownUntil") - Clock}h)" : "ACTIVE";

        internal static void RestoreWorld()
        {
            if (!Net.IsHost) return;
            EnsureBuilt();
            foreach (var c in ActiveCrews)
            {
                if (StoryState.GetFlag($"RIV_{c.Index}_Spawned") && !IsBeaten(c.Index))
                    SpawnPhysical(c);
                else
                    Actors.Park(c.Role);
            }
        }

        internal static void SpawnPhysical(CrewDef c)
        {
            if (!Net.IsHost || c == null) return;
            var sp = Places.Find(c.SpotId) ?? Places.All[0];
            Actors.Rename(c.Role, c.BossFirst, c.BossLast);
            Actors.Place(c.Role, sp.Pos, false);
            Actors.Arm(c.Role, Actors.Weapon(c.Index == 0 ? "knife" : "baton"));
            StoryState.SetFlag($"RIV_{c.Index}_Spawned", true);
            StoryState.SetInt($"RIV_{c.Index}_Seen", 1);
            Talk.Set(c.Role, $"{c.CrewName} runs this block. You're overcharging.", new List<Talk.Opt>
            {
                new Talk.Opt { Text = "Back off our turf (Scare)", Reply = "Alright... keep the block, we're moving.", Do = () => ResolveScare(c) },
                new Talk.Opt { Text = "Drop the prices now (Fight)", Reply = "Bad move.", Do = () => StartFight(c) },
                new Talk.Opt { Text = "I'll call the cops on your stash", Reply = "You rat...", Do = () => ReportRival(c) }
            });
            Log.Msg($"Rivals: spawned {c.CrewName} leader '{c.BossFirst} {c.BossLast}' at {c.HomeRegion} ({sp.Name}, -{c.UndercutPct}%)");
        }

        internal static void OnHour()
        {
            if (!Net.IsHost || StoryState.Act < 1) return;
            EnsureBuilt();

            // Check beaten rival recovery or active rival knocked out
            foreach (var c in ActiveCrews)
            {
                if (StoryState.GetFlag($"RIV_{c.Index}_Spawned") && !IsBeaten(c.Index) && Actors.IsActive(c.Role) && Actors.IsDown(c.Role))
                    ResolveBeaten(c);

                if (StoryState.GetFlag($"RIV_{c.Index}_Spawned") && !IsBeaten(c.Index) && !Actors.IsActive(c.Role))
                    SpawnPhysical(c);
            }

            // Rival activity roll every few hours scaled by ModSettings.RivalAggressionScale
            var rng = Variants.Rng("RIV.h" + Clock);
            double chance = 0.14 * ModSettings.RivalAggressionScale;
            if (Roll.Win(rng, chance))
            {
                var avail = ActiveCrews.Where(c => !IsBeaten(c.Index)).ToArray();
                if (avail.Length > 0)
                {
                    var pick = avail[rng.Next(avail.Length)];
                    if (!StoryState.GetFlag($"RIV_{pick.Index}_Spawned")) SpawnPhysical(pick);
                    StealCustomerTick(pick, rng);
                }
            }
        }

        internal static void StealCustomerTick(CrewDef c, System.Random rng = null)
        {
            if (!Net.IsHost || c == null) return;
            rng ??= Variants.Rng("RIV.steal." + Clock);
            int turfPct = TurfMapApp.ControlOf(c.HomeRegion);
            // High player turf control reduces rival steals dramatically
            double stealChance = turfPct >= 65 ? 0.25 : 0.75;
            if (!Roll.Win(rng, stealChance))
            {
                TurfMapApp.Shift(c.HomeRegion, -2, c.CrewName + " pushed product");
                return;
            }
            var custs = Customer.UnlockedCustomers.ToArray().Where(cu => cu?.NPC != null && cu.NPC.Region == c.HomeRegion).ToArray();
            if (custs.Length == 0) custs = Customer.UnlockedCustomers.ToArray();
            var victim = custs.Length > 0 ? custs[rng.Next(custs.Length)] : null;
            StoryState.SetInt($"RIV_{c.Index}_Steals", StealsOf(c.Index) + 1);
            TurfMapApp.Shift(c.HomeRegion, -6, $"{c.CrewName} stole a deal");
            string cname = victim?.NPC != null ? GameNpcs.FullName(victim.NPC) : "A regular";
            if (victim?.NPC != null)
                FeatureUtil.CustomerText(victim.NPC.ID, cname, $"{c.CrewName} sold me {c.FocusDrug} for {c.UndercutPct}% less in {c.HomeRegion}. Match that price or I'm buying from them.");
            else
                FeatureUtil.Text($"{c.CrewName} is undercutting {c.FocusDrug} (-{c.UndercutPct}%) in {c.HomeRegion}. Deal with {c.BossFirst} {c.BossLast}.");
            FeatureUtil.Notify("Rival Undercut", $"{c.CrewName} poached {cname} in {c.HomeRegion}.");
            Log.Msg($"Rivals: {c.CrewName} undercut {c.FocusDrug} (-{c.UndercutPct}%) and stole {cname} in {c.HomeRegion}");
        }

        internal static void ResolveScare(CrewDef c)
        {
            if (!Net.IsHost || c == null) return;
            int bonus = StoryState.CaseFile >= 30 || StoryState.Act >= 3 ? 65 : 50;
            bool ok = Variants.Rng("RIV.scare." + Clock).Next(100) < bonus;
            if (ok)
            {
                StoryState.SetInt($"RIV_{c.Index}_DownUntil", Clock + 24);
                TurfMapApp.Shift(c.HomeRegion, 10, $"Scared off {c.CrewName}");
                Actors.Park(c.Role);
                FeatureUtil.Notify("Rival Backed Off", $"{c.CrewName} cleared out of {c.HomeRegion} for 24h.");
                Log.Msg($"Rivals: {c.CrewName} scared off (+10% {c.HomeRegion})");
            }
            else
            {
                StartFight(c);
            }
        }

        internal static void StartFight(CrewDef c)
        {
            if (!Net.IsHost || c == null) return;
            if (!Actors.IsActive(c.Role)) SpawnPhysical(c);
            Actors.SetHostile(c.Role, true);
            Actors.AttackPlayer(c.Role);
            FeatureUtil.Notify("Rival Fight", $"{c.BossFirst} {c.BossLast} ({c.CrewName}) attacked!");
            Log.Msg($"Rivals: {c.CrewName} engaged player in combat");
        }

        internal static void ResolveBeaten(CrewDef c)
        {
            if (!Net.IsHost || c == null) return;
            StoryState.SetInt($"RIV_{c.Index}_DownUntil", Clock + 36);
            Actors.SetHostile(c.Role, false);
            Actors.Park(c.Role);
            int cash = 180 + c.UndercutPct * 6;
            try { Money.ChangeCashBalance(cash); } catch { }
            TurfMapApp.Shift(c.HomeRegion, 16, $"Beat {c.CrewName}");
            FeatureUtil.Notify("Rival Defeated", $"Took ${cash} and +16% turf in {c.HomeRegion}.");
            Log.Msg($"Rivals: {c.CrewName} defeated -> +${cash}, +16% {c.HomeRegion}, out 36h");
        }

        internal static void ReportRival(CrewDef c)
        {
            if (!Net.IsHost || c == null) return;
            StoryState.SetInt($"RIV_{c.Index}_DownUntil", Clock + 48);
            Actors.SetHostile(c.Role, false);
            Actors.Park(c.Role);
            CaseFileSystem.Add(2, "snitched on rival " + c.CrewName);
            TurfMapApp.Shift(c.HomeRegion, 12, $"Reported {c.CrewName}");
            FeatureUtil.Notify("Rival Busted", $"{c.CrewName} pinched by patrol (+2 Case File).");
            Log.Msg($"Rivals: reported {c.CrewName} -> out 48h, +12% turf, CaseFile +2");
        }

        internal static void Retaliate(CrewDef c = null)
        {
            if (!Net.IsHost) return;
            EnsureBuilt();
            c ??= ActiveCrews.FirstOrDefault(x => !IsBeaten(x.Index)) ?? ActiveCrews[0];
            // Try robbing a recruited player dealer if one has cash; otherwise spawn rival ambush
            var dealers = Dealer.AllPlayerDealers?.ToArray();
            var targetDealer = dealers?.FirstOrDefault(d => d != null && d.IsRecruited);
            if (targetDealer != null)
            {
                try { targetDealer.TryRobDealer(); } catch { }
                string dn = GameNpcs.FullName(targetDealer);
                FeatureUtil.Notify("Rival Retaliation", $"{c.CrewName} jumped your dealer {dn}!");
                Log.Msg($"Rivals: {c.CrewName} retaliated against dealer {dn}");
            }
            else
            {
                Ambush.Schedule("rival_" + c.CrewName, 2, c.Role);
                Actors.Rename(c.Role, c.BossFirst, c.BossLast);
                FeatureUtil.Notify("Rival Ambush", $"{c.CrewName} sent hitters after you!");
                Log.Msg($"Rivals: {c.CrewName} launched street retaliation ambush");
            }
        }

        internal static IEnumerable<(string id, string label, Vector3 pos)> GetMapPins()
        {
            EnsureBuilt();
            foreach (var c in ActiveCrews)
            {
                if (IsBeaten(c.Index) || StoryState.GetInt($"RIV_{c.Index}_Seen") == 0) continue;
                var sp = Places.Find(c.SpotId);
                var act = Actors.Get(c.Role);
                Vector3 pos = (act != null && act.gameObject.activeInHierarchy) ? act.Position : (sp?.Pos ?? Vector3.zero);
                if (pos != Vector3.zero) yield return (c.Index.ToString(), $"Rival: {c.CrewName} (-{c.UndercutPct}%)", pos);
            }
        }

        internal static void Command(List<string> args)
        {
            EnsureBuilt();
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            int idx = args != null && args.Count > 1 && int.TryParse(args[1], out var n) ? Mathf.Clamp(n, 0, ActiveCrews.Count - 1) : 0;
            var crew = ActiveCrews[idx];
            switch (a)
            {
                case "spawn": SpawnPhysical(crew); break;
                case "steal": StealCustomerTick(crew); break;
                case "scare": ResolveScare(crew); break;
                case "fight": StartFight(crew); break;
                case "beat": ResolveBeaten(crew); break;
                case "report": ReportRival(crew); break;
                case "retaliate": Retaliate(crew); break;
                case "clear":
                    foreach (var c in ActiveCrews) { StoryState.SetInt($"RIV_{c.Index}_DownUntil", 0); StoryState.SetFlag($"RIV_{c.Index}_Spawned", false); Actors.Park(c.Role); }
                    break;
            }
            foreach (var c in ActiveCrews)
                Log.Msg($"Rival[{c.Index}]: '{c.CrewName}' boss={c.BossFirst} {c.BossLast} region={c.HomeRegion} drug={c.FocusDrug} (-{c.UndercutPct}%) steals={StealsOf(c.Index)} state={StatusWord(c.Index)}");
        }
    }

    public sealed class HuRivalCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_rival";
        public override string CommandDescription => "Rival dealers: hu_rival [status|spawn|steal|scare|fight|beat|report|retaliate|clear] [idx]";
        public override string ExampleUsage => "hu_rival spawn 0";
        public override void ExecuteCommand(List<string> args)
        {
            try { Rivals.Command(args); }
            catch (Exception e) { Log.Err("hu_rival", e); }
        }
    }
}
