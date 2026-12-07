using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Console;
using S1API.Money;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 7: Hidden stashes (world seeded drops with clues, map pins & loot) + Safe Player Stash
    /// (raid-proof storage spots tracked in StoryState "STASH_*").
    /// </summary>
    internal static class Stashes
    {
        internal sealed class WorldStash
        {
            public string Id, Name, Hint, RewardItem;
            public int Cash, Qty;
            public Vector3 Pos;
        }

        private static readonly (string id, string name, string hint, Vector3 pos, string item, int qty, int cash)[] Pool =
        {
            ("st_chem", "Chemical Alley Pipe", "Behind the rusted vats at the old chemical plant.", new Vector3(-108.5f, -3.9f, 94.2f), "safrole_oil", 3, 420),
            ("st_billy", "Billy's Loading Crate", "Tucked beside the back dumpsters behind Billy's.", new Vector3(-54.8f, -2.5f, -79.2f), "alprazolam_powder", 3, 380),
            ("st_const", "Scaffolding Corner", "Under the west steel framing at the construction site.", new Vector3(-46.2f, 0.0f, 106.5f), "mimosa_root_bark", 3, 450),
            ("st_west", "Overpass Pillar Box", "Edge of the west parking lot by the concrete barrier.", new Vector3(-136.8f, -3.9f, 51.0f), "narcan", 2, 320),
            ("st_docks", "Pizzeria Alley Tote", "Behind the north corner fence at the Pizzeria lot.", new Vector3(-25.2f, -3.9f, 132.4f), "ketamine_powder", 3, 500),
        };

        private static readonly List<WorldStash> Active = new List<WorldStash>();
        private static readonly Dictionary<string, GameObject> Visuals = new Dictionary<string, GameObject>();
        private static float _nextCheck;
        private static int? _builtSeed;

        internal static void ResetRuntime()
        {
            Active.Clear(); _builtSeed = null; _nextCheck = 0f;
            foreach (var g in Visuals.Values) if (g != null) UnityEngine.Object.Destroy(g);
            Visuals.Clear();
        }

        private static void EnsureBuilt()
        {
            if (!Core.WorldLoaded || (!Net.IsHost && !StorySync.HaveSnap)) return;
            Run.Ensure();
            if (_builtSeed == Run.Seed) return;
            ResetRuntime();
            _builtSeed = Run.Seed;
            var picks = new List<int>();
            var rng = Variants.Rng("STASH.picks");
            var indices = Enumerable.Range(0, Pool.Length).OrderBy(_ => rng.Next()).Take(4).ToArray();
            foreach (var i in indices)
            {
                var p = Pool[i];
                Active.Add(new WorldStash { Id = p.id, Name = p.name, Hint = p.hint, Pos = p.pos, RewardItem = p.item, Qty = p.qty, Cash = p.cash });
            }
        }

        internal static bool IsClued(string id) => StoryState.GetFlag("STASH_Clue_" + id);
        internal static bool IsLooted(string id) => StoryState.GetFlag("STASH_Loot_" + id);
        internal static int SafeUnits => StoryState.GetInt("STASH_SafeUnits");
        internal static string SafeItem => StoryState.GetString("STASH_SafeItem") ?? "molly";

        internal static IEnumerable<(string id, string label, Vector3 pos)> GetMapPins()
        {
            EnsureBuilt();
            foreach (var s in Active)
                if (IsClued(s.Id) && !IsLooted(s.Id))
                    yield return (s.Id, $"Hidden Stash: {s.Name}", s.Pos);
            if (SafeUnits > 0)
                yield return ("safe_spot", $"Safe Drop ({SafeUnits}x {SafeItem})", new Vector3(-43.5f, 0.0f, 103.0f));
        }

        internal static void SendNextClue()
        {
            if (!Net.IsHost) return;
            EnsureBuilt();
            var next = Active.FirstOrDefault(s => !IsClued(s.Id) && !IsLooted(s.Id));
            if (next == null) return;
            StoryState.SetFlag("STASH_Clue_" + next.Id, true);
            FeatureUtil.Text($"Stash tip: {next.Hint} Might still be unclaimed.");
            FeatureUtil.Notify("Stash Clue Found", next.Name + " marked on map.");
            MapPins.RefreshNow();
            Log.Msg($"Stashes: clue sent for {next.Id} ({next.Name}) at {next.Pos}");
        }

        internal static void SpawnVisuals()
        {
            EnsureBuilt();
            foreach (var s in Active)
            {
                if (IsLooted(s.Id)) { if (Visuals.TryGetValue(s.Id, out var old) && old != null) UnityEngine.Object.Destroy(old); Visuals.Remove(s.Id); continue; }
                if (Visuals.ContainsKey(s.Id) && Visuals[s.Id] != null) continue;
                var go = FeatureArt.Prop("crate");
                if (go == null) continue;
                go.name = "HU_Stash_" + s.Id;
                go.transform.position = s.Pos;
                Visuals[s.Id] = go;
            }
        }

        internal static void Poll()
        {
            if (!Core.WorldLoaded || Time.realtimeSinceStartup < _nextCheck) return;
            _nextCheck = Time.realtimeSinceStartup + 1.2f;
            EnsureBuilt();
            SpawnVisuals();
            if (Places.PlayerPos() == Vector3.zero) return;
            var pos = Places.PlayerPos();
            foreach (var s in Active)
            {
                if (IsLooted(s.Id)) continue;
                if (Vector3.Distance(pos, s.Pos) < 2.3f) Loot(s.Id);
            }
        }

        internal static void Loot(string id)
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("stash.loot:" + id); return; }
            EnsureBuilt();
            var s = Active.FirstOrDefault(x => x.Id == id);
            if (s == null || IsLooted(s.Id)) return;
            StoryState.SetFlag("STASH_Loot_" + s.Id, true);
            StoryState.SetFlag("STASH_Clue_" + s.Id, true);
            FeatureTransactions.ChangeCash(s.Cash);
            FeatureTransactions.Give(s.RewardItem, s.Qty);
            if (Visuals.TryGetValue(s.Id, out var go) && go != null) UnityEngine.Object.Destroy(go);
            Visuals.Remove(s.Id);
            FeatureUtil.Notify("Stash Looted", $"+${s.Cash} and {s.Qty}x {s.RewardItem}.");
            Log.Msg($"Stashes: looted {s.Id} ({s.Name}) -> +${s.Cash}, {s.Qty}x {s.RewardItem}");
        }

        internal static void HideSafe(string itemShort, int qty)
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send($"stash.hide:{itemShort}:{qty}"); return; }
            if (qty <= 0 || qty > 10000) return;
            var def = Il2CppScheduleOne.Registry.GetItem(itemShort.Contains(':') ? itemShort : LabContent.FullId(itemShort))?.TryCast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
            if (def == null) { Log.Msg("Stashes: rejected unknown safe-drop item " + itemShort); return; }
            string id = def.ID;
            string storedId = SafeItem.Contains(':') ? SafeItem : LabContent.FullId(SafeItem);
            if (SafeUnits > 0 && storedId != id) { FeatureUtil.Notify("Safe Drop Occupied", "Claim the stored product before depositing a different item."); Log.Msg("Stashes: mixed-item deposit rejected"); return; }
            var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
            if (FeatureTransactions.Count(id) < qty) { FeatureUtil.Notify("Not Enough Product", $"Bring {qty}x {def.Name} to store."); Log.Msg("Stashes: insufficient inventory for deposit"); return; }
            var batches = SafeBatches();
            var incoming = FeatureTransactions.Snapshot(id,qty);
            if (incoming == null || !FeatureTransactions.Take(id, qty)) return;
            batches.AddRange(incoming);
            StoryState.SetString("STASH_Batches", System.Text.Json.JsonSerializer.Serialize(batches));
            StoryState.SetString("STASH_SafeItem", id);
            StoryState.SetInt("STASH_SafeUnits", SafeUnits + qty);
            FeatureUtil.Notify("Safe Stash", $"Stored {qty}x {itemShort} (raid-proof: {SafeUnits} total).");
            Log.Msg($"Stashes: safe drop stored {qty}x {itemShort} (raid-proof total={SafeUnits})");
        }

        private static List<string> SafeBatches()
        {
            string saved=StoryState.GetString("STASH_Batches");
            if(!string.IsNullOrEmpty(saved)) return System.Text.Json.JsonSerializer.Deserialize<List<string>>(saved) ?? new List<string>();
            if(SafeUnits <= 0) return new List<string>();
            var def=Il2CppScheduleOne.Registry.GetItem(FeatureTransactions.ResolveId(SafeItem));
            return def==null ? new List<string>() : new List<string>{def.GetDefaultInstance(SafeUnits).GetItemData().GetJson(false)};
        }
        internal static void ConsumeSafe(int qty)
        {
            if(!Net.IsHost || qty<=0 || qty>SafeUnits) return;
            var kept=new List<string>(); int left=qty;
            foreach(var json in SafeBatches()) { var item=Il2CppScheduleOne.Persistence.ItemDeserializer.LoadItem(json); if(item==null) continue; int taken=Math.Min(left,item.Quantity); left-=taken; if(item.Quantity>taken) kept.Add(item.GetCopy(item.Quantity-taken).GetItemData().GetJson(false)); }
            StoryState.SetInt("STASH_SafeUnits",SafeUnits-qty);
            StoryState.SetString("STASH_Batches",System.Text.Json.JsonSerializer.Serialize(kept));
        }
        internal static void TakeSafe()
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("stash.take"); return; }
            int n = SafeUnits;
            if (n <= 0) { FeatureUtil.Notify("Safe Stash Empty", "Nothing stored in hidden safe spot."); return; }
            string item = SafeItem;
            string id = item.Contains(':') ? item : LabContent.FullId(item);
            var def = Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
            var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
            var batches=SafeBatches();
            if (def == null || !FeatureTransactions.CanFitSerialized(batches)) { FeatureUtil.Notify("Bag Full", "Make space before claiming the safe drop."); Log.Msg("Stashes: withdrawal kept in safe drop (bag full or item unavailable)"); return; }
            StoryState.SetInt("STASH_SafeUnits", 0);
            StoryState.SetString("STASH_Batches", "[]");
            FeatureTransactions.GiveSerialized(batches);
            FeatureUtil.Notify("Safe Stash Claimed", $"Withdrew {n}x {item}.");
            Log.Msg($"Stashes: withdrew {n}x {item} from raid-proof stash");
        }

        internal static void Command(List<string> args)
        {
            EnsureBuilt();
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "list";
            switch (a)
            {
                case "clue": SendNextClue(); break;
                case "spawn": SpawnVisuals(); break;
                case "loot": Loot(args.Count > 1 ? args[1] : Active.FirstOrDefault(x => !IsLooted(x.Id))?.Id); break;
                case "hide": HideSafe(args.Count > 1 ? args[1] : "molly", args.Count > 2 && int.TryParse(args[2], out var q) ? q : 5); break;
                case "take": TakeSafe(); break;
                case "clear":
                    foreach (var p in Pool) { StoryState.SetFlag("STASH_Clue_" + p.id, false); StoryState.SetFlag("STASH_Loot_" + p.id, false); }
                    StoryState.SetInt("STASH_SafeUnits", 0); StoryState.SetString("STASH_Batches", "[]");
                    break;
            }
            foreach (var s in Active)
                Log.Msg($"Stash[{s.Id}]: '{s.Name}' clued={IsClued(s.Id)} looted={IsLooted(s.Id)} reward=${s.Cash}+{s.Qty}x{s.RewardItem}");
            Log.Msg($"Stash SafeSpot: {SafeUnits}x {SafeItem} (immune to police raids)");
        }
    }

    public sealed class HuStashCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_stash";
        public override string CommandDescription => "Hidden & safe stashes: hu_stash [list|clue|spawn|loot [id]|hide [item qty]|take|clear]";
        public override string ExampleUsage => "hu_stash clue";
        public override void ExecuteCommand(List<string> args)
        {
            try { Stashes.Command(args); }
            catch (Exception e) { Log.Err("hu_stash", e); }
        }
    }
}
