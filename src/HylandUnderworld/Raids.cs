using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Console;
using S1API.Messaging;
using GPlayer = Il2CppScheduleOne.PlayerScripts.Player;
using GProperty = Il2CppScheduleOne.Property.Property;
using GStorage = Il2CppScheduleOne.Storage.StorageEntity;
using GProduct = Il2CppScheduleOne.Product.ProductItemInstance;

namespace HylandUnderworld
{
    /// <summary>
    /// Police raids from Act 2 on. One roll per night (seeded hour 22:00-03:00) once the Case File passes a seeded threshold and the 3-day cooldown is over;
    /// a raid then lands 2-3 game hours later on the owned property holding the most product. Optional tip-off from Vince with two phone replies
    /// (fixed labels; Raids.AttachHandler re-binds them after load, called from Contact.Attach).
    /// State (StoryState): RAID_Last (clock of the last raid), RAID_Night (last night rolled), RAID_Due (clock of the pending raid, 0 = none), RAID_Prop, RAID_Moved, RAID_Ans.
    /// </summary>
    internal static class Raids
    {
        private const string LabelMove = "Move the stash", LabelStay = "Let them come";
        private const int Cooldown = 72;

        private static int Clock => StoryState.GetInt("SE_Clock");
        private static int Threshold => Variants.Num("RAID.thr", 40, 55);

        internal static bool ForceInside; // debug: hu_raid now <name> inside
        internal static void ResetRuntime() { }

        // ---------- hour tick ----------
        internal static void OnHour()
        {
            if (!Net.IsHost) return;
            try
            {
                if (StoryState.Act < 2) return;
                int due = StoryState.GetInt("RAID_Due");
                if (due > 0)
                {
                    if (Clock >= due) Execute(StoryState.GetString("RAID_Prop"), StoryState.GetFlag("RAID_Moved"));
                    return;
                }
                int hour = S1API.GameTime.TimeManager.CurrentTime / 100;
                int off = (hour - 22 + 24) % 24;       // hours since 22:00
                if (off > 5) return;                    // 22:00-03:59 only
                int night = Clock - off;               // clock value at 22:00 of this night: unique per night
                if (StoryState.GetInt("RAID_Night", -1) == night) return;
                var rng = Variants.Rng("RAID.n" + night);
                if (off < rng.Next(0, 6)) return;       // not the seeded hour yet
                StoryState.SetInt("RAID_Night", night);
                int cf = StoryState.CaseFile, thr = Threshold;
                if (cf < thr || Clock - StoryState.GetInt("RAID_Last", -9999) < Cooldown) return;
                double p = Math.Max(0.15, Math.Min(0.7, (cf - thr) / 50.0 + 0.15));
                bool win = Roll.Win(rng, p);
                Log.Msg($"RAID roll: case {cf} thr {thr} p={p:F2} -> {(win ? "raid" : "quiet night")}");
                if (win) Schedule(rng.Next(2, 4), rng.Next(2) == 0, false);
            }
            catch (Exception e) { Log.Err("Raids.OnHour", e); }
        }

        // ---------- target ----------
        private sealed class Scan { public int Units; public int Storages; public double Value; }

        // shortcut: reflection because ItemInstance's base type lives in Il2CppScheduleOne.Core, which the csproj does not reference; add the reference to use TryCast directly.
        private static bool IsProduct(object inst)
        {
            try { return inst.GetType().GetMethod("TryCast").MakeGenericMethod(typeof(GProduct)).Invoke(inst, null) != null; } catch { return false; }
        }

        /// <summary>Walks every storage in the property; with frac > 0 removes that fraction of each product stack.</summary>
        private static Scan Walk(GProperty prop, double frac)
        {
            var res = new Scan();
            var seen = new HashSet<IntPtr>();
            foreach (var bi in prop.BuildableItems)
            {
                if (bi == null) continue;
                foreach (var st in bi.GetComponentsInChildren<GStorage>(true))
                {
                    if (st == null || !seen.Add(st.Pointer)) continue;
                    res.Storages++;
                    foreach (var slot in st.ItemSlots)
                    {
                        object inst = slot?.ItemInstance;
                        if (inst == null || !IsProduct(inst)) continue;
                        int q = slot.Quantity; if (q <= 0) continue;
                        double unit = 40;
                        try { double mv = Convert.ToDouble(inst.GetType().GetMethod("GetMonetaryValue").Invoke(inst, null)); if (mv > 0) unit = mv / q; } catch { } // GetMonetaryValue prices the whole stack
                        int n = frac > 0 ? Math.Min(q, Math.Max(1, (int)Math.Round(q * frac))) : q;
                        if (frac > 0) slot.ChangeQuantity(-n, false);
                        res.Units += n; res.Value += unit * n;
                        if (frac <= 0) Log.Msg($"RAID scan: '{st.StorageEntityName}' slot product x{q} monetary {unit:F0}");
                    }
                }
            }
            return res;
        }

        /// <summary>Owned property with the most stored product (needs a storage); anyAllowed = debug fallback to any owned property.</summary>
        private static GProperty BestTarget(bool anyAllowed)
        {
            GProperty best = null; int bestUnits = -1;
            foreach (var p in GProperty.OwnedProperties)
            {
                if (p == null || !p.IsOwned) continue;
                try
                {
                    var s = Walk(p, 0);
                    Log.Msg($"RAID target '{p.PropertyName}': {s.Storages} storages, {s.Units} product units");
                    if (s.Storages == 0 && !anyAllowed) continue;
                    int score = s.Units * 1000 + s.Storages;
                    if (score > bestUnits) { best = p; bestUnits = score; }
                }
                catch (Exception e) { Log.Err("Raids.BestTarget " + p.PropertyName, e); }
            }
            return best;
        }

        private static GProperty Find(string name) => GProperty.OwnedProperties.ToArray().FirstOrDefault(p => p != null && p.PropertyName == name);

        // ---------- scheduling + tip ----------
        internal static bool Schedule(int delay, bool tip, bool debug)
        {
            if (!Net.IsHost) return false;
            var t = BestTarget(debug);
            if (t == null) { Log.Msg("RAID: no owned property with storage, skipped"); return false; }
            StoryState.SetInt("RAID_Due", Clock + delay);
            StoryState.SetString("RAID_Prop", t.PropertyName);
            StoryState.SetFlag("RAID_Moved", false); StoryState.SetFlag("RAID_Ans", false);
            Log.Msg($"RAID scheduled at clock {Clock + delay} on '{t.PropertyName}' (tip={(tip || StoryState.WorkingWithVince)})");
            StoryState.SetFlag("RAID_Tip", tip || StoryState.WorkingWithVince);
            if (tip || StoryState.WorkingWithVince)
            {
                var rs = new[] { LabelMove, LabelStay }.Select(l => { var r = new Response { Label = l, Text = l + "." }; AttachHandler(r); return r; }).ToArray();
                string body = Lines.Pick("RAID.tip", t.PropertyName);
                if (Net.Coop) { Contact.TextLocal(body, rs); JobsRaidsSync.RaidTip(body); }
                else Contact.Text(body, rs);
            }
            return true;
        }

        private static int MoveCost() => (int)(Math.Round(Variants.Num("RAID.mv", 400, 900, 50) * (1.0 + 0.25 * Math.Max(0, StoryState.Act - 1)) / 10.0) * 10);

        /// <summary>Re-binds a saved reply button by label (called from Contact.Attach after a load).</summary>
        public static void AttachHandler(Response r)
        {
            if (r == null) return;
            int due = StoryState.GetInt("RAID_Due");
            string property = StoryState.GetString("RAID_Prop");
            Action<bool> answer = move =>
            {
                if (!Net.Coop || (due == StoryState.GetInt("RAID_Due") && property == StoryState.GetString("RAID_Prop"))) Answer(move);
            };
            if (r.Label == LabelMove) r.OnTriggered = () => answer(true);
            else if (r.Label == LabelStay) r.OnTriggered = () => answer(false);
        }

        internal static void Answer(bool move)
        {
            if (!Net.IsHost) { JobsRaidsSync.AnswerRaid(move); return; }
            try
            {
                if (StoryState.GetInt("RAID_Due") <= 0 || StoryState.GetFlag("RAID_Ans")) return;
                StoryState.SetFlag("RAID_Ans", true);
                string name = StoryState.GetString("RAID_Prop"); int cost = MoveCost();
                if (!move) { Log.Msg("RAID tip: let them come"); return; }
                if (Cash.Balance < cost) { Log.Msg("RAID tip: cannot afford movers"); Contact.Text(Lines.Pick("RAID.short", name, cost)); return; }
                Cash.Change(-cost);
                StoryState.SetFlag("RAID_Moved", true);
                CaseFileSystem.Add(2, "moved the stash");
                Log.Msg($"RAID tip: stash moved for ${cost}");
                Contact.Text(Lines.Pick("RAID.moved", name, cost));
            }
            catch (Exception e) { Log.Err("Raids.Answer", e); }
        }

        // ---------- the raid ----------
        internal static void Execute(string name, bool moved)
        {
            if (!Net.IsHost) return;
            try
            {
                StoryState.SetInt("RAID_Due", 0); StoryState.SetInt("RAID_Last", Clock);
                var prop = string.IsNullOrEmpty(name) ? null : Find(name);
                if (prop == null) { Log.Msg($"RAID: property '{name}' no longer owned, cancelled"); return; }
                int units = 0; double value = 0;
                if (!moved) { var s = Walk(prop, Variants.Num("RAID.frac", 40, 70, 5) / 100.0); units = s.Units; value = s.Value; }
                bool inside = false; string curName = "-";
                var occupants = new List<GPlayer>();
                try { var cur = Il2CppScheduleOne.PlayerScripts.Player.Local?.CurrentProperty; curName = cur?.PropertyName ?? "none"; inside = cur != null && cur.Pointer == prop.Pointer; } catch { }
                if (Net.Coop)
                {
                    foreach (var player in Places.Players())
                        if (player.CurrentProperty != null && player.CurrentProperty.Pointer == prop.Pointer) occupants.Add(player);
                    inside = occupants.Count > 0;
                    curName = string.Join(", ", occupants.Select(p => p.PlayerName));
                }
                else if (inside && GPlayer.Local != null) occupants.Add(GPlayer.Local);
                if (ForceInside)
                {
                    inside = true; ForceInside = false;
                    if (occupants.Count == 0 && GPlayer.Local != null) occupants.Add(GPlayer.Local);
                }
                int fine = 0;
                if (moved) { }
                else if (inside)
                {
                    CaseFileSystem.Add(5, "raid with the player inside");
                    foreach (var player in occupants) CallPolice(player);
                }
                else
                {
                    CaseFileSystem.Add(3, "raid on " + prop.PropertyName);
                    fine = Math.Min(Variants.Num("RAID.fine", 300, 800, 50), (int)Cash.Balance);
                    if (fine > 0) Cash.Change(-fine);
                }
                if (value > 2000) CaseFileSystem.Add(4, "big seizure");
                Log.Msg($"RAID on '{prop.PropertyName}': moved={moved} inside={inside} (player in '{curName}') seized {units} units (~${value:F0}) fine ${fine}");
                string key = moved || units == 0 ? "RAID.empty" : inside ? "RAID.hit.home" : "RAID.hit";
                Contact.Text(Lines.Pick(key, units, prop.PropertyName, fine));
            }
            catch (Exception e) { Log.Err("Raids.Execute", e); }
        }

        private static void CallPolice(GPlayer player)
        {
            if (!Net.IsHost || player == null) return;
            try
            {
                var law = Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.Law.LawManager>.Instance;
                law.PoliceCalled(player, new Il2CppScheduleOne.Law.DrugTrafficking());
                Log.Msg($"Police: raid PoliceCalled(DrugTrafficking) target={player.PlayerName ?? "player"} isLocal={player.IsLocalPlayer} role=host");
                MelonLoader.MelonCoroutines.Start(PursuitLog(player));
            }
            catch (Exception e) { Log.Err("Raids.CallPolice", e); }
        }

        /// <summary>Debug: copy the first product stack from the hotbar into empty slots of the named property's storages.</summary>
        internal static void DebugStock(string part, int qty)
        {
            if (!Net.IsHost) return;
            var name = BestName(part);
            var prop = GProperty.OwnedProperties.ToArray().FirstOrDefault(p => p != null && p.PropertyName == name);
            if (prop == null) { Log.Msg("RAID stock: no property"); return; }
            Il2CppScheduleOne.ItemFramework.ItemInstance src = null;
            foreach (var hs in Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance.hotbarSlots)
                if (hs?.ItemInstance != null && IsProduct(hs.ItemInstance)) { src = hs.ItemInstance; break; }
            if (src == null) { Log.Msg("RAID stock: no product on hotbar"); return; }
            int filled = 0;
            foreach (var bi in prop.BuildableItems)
            {
                if (bi == null) continue;
                foreach (var st in bi.GetComponentsInChildren<GStorage>(true))
                    foreach (var slot in st.ItemSlots)
                        if (filled < 3 && slot != null && slot.ItemInstance == null) { slot.InsertItem(src.GetCopy(qty)); filled++; }
            }
            Log.Msg($"RAID stock: {filled} slots x{qty} of {src.Name} in '{prop.PropertyName}'");
        }

        private static System.Collections.IEnumerator PursuitLog(GPlayer player)
        {
            yield return new UnityEngine.WaitForSeconds(5f);
            try
            {
                if (!Net.IsHost || player == null) yield break;
                var cd = player.CrimeData;
                Log.Msg($"Police: raid pursuit 5s after call player={player.PlayerName ?? "player"} isLocal={player.IsLocalPlayer} level={cd.CurrentPursuitLevel}");
                // PoliceCalled alone left the player untouched: start a search so officers actually come to the raid
                // a remote player's CrimeData is not ours to set (desyncs their police state): only force it for the host's own player
                if (player.IsLocalPlayer && cd.CurrentPursuitLevel == Il2CppScheduleOne.PlayerScripts.PlayerCrimeData.EPursuitLevel.None && !PoliceFix.IsSleepOrSummaryOpen())
                { cd.SetPursuitLevel(Il2CppScheduleOne.PlayerScripts.PlayerCrimeData.EPursuitLevel.Investigating); Log.Msg($"Police: raid pursuit forced -> {cd.CurrentPursuitLevel}"); }
            }
            catch (Exception e) { Log.Err("PursuitLog", e); }
        }

        internal static string BestName(string part) => GProperty.OwnedProperties.ToArray().FirstOrDefault(p => p != null && p.IsOwned && !string.IsNullOrEmpty(part) && p.PropertyName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)?.PropertyName ?? BestTarget(true)?.PropertyName;

        internal static string State()
            => $"RAID thr={Threshold} case={StoryState.CaseFile} clock={Clock} last={StoryState.GetInt("RAID_Last", -9999)} cooldownLeft={Math.Max(0, Cooldown - (Clock - StoryState.GetInt("RAID_Last", -9999)))} due={StoryState.GetInt("RAID_Due")} prop='{StoryState.GetString("RAID_Prop")}' moved={StoryState.GetFlag("RAID_Moved")} night={StoryState.GetInt("RAID_Night", -1)} act={StoryState.Act}";
    }

    public sealed class HuRaidCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_raid";
        public override string CommandDescription => "Police raid debug: now (raid immediately), tip (schedule with tip-off), state.";
        public override string ExampleUsage => "hu_raid now";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "state";
                if (a == "now")
                {
                    var t = Raids.BestName(args.Count > 1 ? string.Join(" ", args.Skip(1).Where(x => x != "inside")) : null);
                    if (t == null) { Log.Msg("RAID: no owned property"); return; }
                    Raids.ForceInside = args.Contains("inside"); Raids.Execute(t, false);
                }
                else if (a == "tip") Raids.Schedule(2, true, true);
                else if (a == "stock") Raids.DebugStock(args.Count > 1 ? args[1] : null, 20);
                else Log.Msg(Raids.State());
            }
            catch (Exception e) { Log.Err("hu_raid", e); }
        }
            }
}
