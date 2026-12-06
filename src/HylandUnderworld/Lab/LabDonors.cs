using System;
using System.Linq;
using S1API.Items;
using S1API.Shops;

namespace HylandUnderworld
{
    /// <summary>Resolves native donor items/shops and dumps them to the log.</summary>
    internal static class LabDonors
    {
        static bool _dumped;
        static string Pick(params string[] ids) => ids.FirstOrDefault(i => ItemManager.IsItemRegistered(i)) ?? ids[0];
        internal static string IngredientDonor() => Pick("acid", "phosphorus", "pseudo", "lowqualitypseudo", "motoroil");
        // item whose shop(s) also sell stations
        internal static string MachineShopProbe() => Pick("chemistrystation", "brickpress", "dryingrack", "laboven");

        internal static void DumpOnce()
        {
            if (_dumped) return; _dumped = true;
            try
            {
                foreach (var s in ShopManager.GetAllShops())
                    Log.Msg($"Lab dump shop '{s.Name}' items={s.GetItemIds().Count()}: {string.Join(",", s.GetItemIds().Take(60))}");
                foreach (var cat in new[] { ItemCategory.Ingredient, ItemCategory.Equipment })
                    Log.Msg($"Lab dump {cat}: " + string.Join(",", ItemManager.GetAllItemDefinitions().Where(d => d.Category == cat).Select(d => d.ID)));
            }
            catch (Exception e) { Log.Err("Lab dump", e); }
        }
    }
}
