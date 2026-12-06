using System;
using System.Collections.Generic;
using System.Linq;
using S1API.GameTime;
using S1API.Money;

namespace HylandUnderworld
{
    /// <summary>
    /// Plugs: suppliers of the Lab drugs/precursors. Fallback implementation (no NPC bodies): a plug is a data entry
    /// sold via console (hu_plug). Each has its own access rule. Cash is charged, items go to the player's inventory.
    /// </summary>
    internal static class Plugs
    {
        sealed class Plug { public string Id, Name, How; public float Mult; public bool Drugs, Precursors; public int DailyCap; public bool NeedsUnlock; }

        static readonly Plug[] All =
        {
            new Plug { Id="mouse", Name="Mouse", How="phone order, delivered to a dead drop (simulated: handed over)", Mult=1.3f, Drugs=true, Precursors=false, DailyCap=0 },
            new Plug { Id="dutch", Name="Dutch", How="in person, limited stock of 12 units a day", Mult=1.15f, Drugs=true, Precursors=true, DailyCap=12 },
            new Plug { Id="sable", Name="Sable", How="only after the drug is unlocked (LAB_<id>), pricey", Mult=1.8f, Drugs=true, Precursors=true, DailyCap=0, NeedsUnlock=true },
        };

        static int Day() { try { return (int)TimeManager.ElapsedDays; } catch { return 0; } }

        internal static void List()
        {
            foreach (var p in All) Log.Msg($"Plug {p.Id} ({p.Name}) x{p.Mult}: {p.How}");
            Log.Msg("Items: " + string.Join(", ", LabContent.DrugList().Select(d => $"{d.id} ${d.price}")) + " | precursors: " + string.Join(", ", LabContent.IngredientList().Select(g => g.id)));
        }

        internal static void Buy(string plugId, string item, int qty)
        {
            if(!Net.IsHost) { Log.Msg("Use the plug's conversation for a co-op purchase."); return; }
            if(qty < 1 || qty > 10000) { Log.Msg("Invalid plug quantity."); return; }
            var p = All.FirstOrDefault(x => x.Id == plugId);
            if (p == null) { Log.Msg("Unknown plug. Try hu_plug list"); return; }
            if (qty < 1) qty = 1;
            string itemId; float basePrice;
            var d = LabContent.DrugList().FirstOrDefault(x => x.id == item);
            var g = LabContent.IngredientList().FirstOrDefault(x => x.id == item);
            var c = Consumables.List().FirstOrDefault(x => x.id == item);
            if (d.id != null && p.Drugs) { itemId = $"hyland:products/{d.id}"; basePrice = d.price * p.Mult; if (p.NeedsUnlock && !LabContent.IsUnlocked(d.id)) { Log.Msg($"{p.Name} won't deal {d.id} yet (locked)."); return; } }
            else if (g.id != null && p.Precursors) { itemId = $"hyland:{g.id}"; basePrice = g.price * p.Mult * 1.5f; }
            else if (c.id != null) { itemId = $"{Consumables.Ns}:{c.id}"; basePrice = c.price * p.Mult; }
            else if (item == "burner_phone") { itemId = BurnerPhone.ItemId; basePrice = 450f; }
            else { Log.Msg($"{p.Name} doesn't carry '{item}'."); return; }
            if (p.DailyCap > 0)
            {
                int day = Day(); string key = "PLUG_" + p.Id + "_stock_" + day; int used = StoryState.GetInt(key);
                if (used + qty > p.DailyCap) { Log.Msg($"{p.Name} has {p.DailyCap - used} units left today."); return; }

            }
            float total = (float)Math.Round(basePrice * qty);
            if (Money.GetCashBalance() < total) { Log.Msg($"Need ${total} cash."); return; }
            string resolved=FeatureTransactions.ResolveId(itemId);
            if(resolved==null || !FeatureTransactions.CanFit(resolved,qty)) { Log.Msg("Make bag space before buying."); return; }
            if(p.DailyCap>0) { string key="PLUG_"+p.Id+"_stock_"+Day(); StoryState.SetInt(key,StoryState.GetInt(key)+qty); }
            Money.ChangeCashBalance(-total, true, true);
            LabContent.Give(itemId, qty);
            Log.Msg($"Plug {p.Name}: {qty}x {item} for ${total}");
        }
    }
}
