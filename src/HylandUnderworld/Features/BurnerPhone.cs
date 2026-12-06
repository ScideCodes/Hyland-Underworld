using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Input;
using S1API.Console;
using S1API.Items;
using S1API.Lifecycle;
using S1API.Shops;
using UnityEngine;
using GameEquippable = Il2CppScheduleOne.Equipping.Equippable;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 4: Burner Phone item ("hyland:burner_phone", sold in Oscar's Store for $450 + plugs).
    /// Using it slashes Case File (-22), consumes the phone and wipes 2-3 unlocked customer contacts
    /// temporarily ("BURN_Lost"), with a 48h game cooldown tracked in StoryState and shown in Phone Crew/Ops.
    /// </summary>
    internal static class BurnerPhone
    {
        internal const string ItemId = "hyland:burner_phone";
        private const int CooldownHours = 48;
        private const int DropAmount = 22;
        private static S1API.Items.Storable.StorableItemDefinition _def;
        private static bool _preloaded, _equipped;
        private static InputPromptsData _prompt;
        private static int Clock => StoryState.GetInt("SE_Clock");

        internal static int CooldownRemaining => Mathf.Max(0, StoryState.GetInt("BURN_ReadyAt") - Clock);
        internal static string LostSummary => StoryState.GetString("BURN_Lost") ?? "";

        internal static void Init()
        {
            GameLifecycle.OnPreLoad += PreLoad;
            OnLoadComplete();
        }

        private static void OnLoadComplete()
        {
            S1API.Lifecycle.GameLifecycle.OnLoadComplete += () =>
            {
                try
                {
                    if (_def == null) return;
                    var sh = ShopManager.GetShopByName("Oscar's Store") ?? ShopManager.FindShopsByItem("acid").FirstOrDefault();
                    if (sh != null && !sh.HasItem(_def.ID))
                    {
                        sh.AddItem(_def, 450f);
                        Log.Msg($"BurnerPhone: added {ItemId} ($450) to {sh.Name}");
                    }
                }
                catch (Exception e) { Log.Warn("BurnerPhone shop add: " + e.Message); }
            };
        }

        private static void PreLoad()
        {
            if (_preloaded) return;
            _preloaded = true;
            try
            {
                var donor = ItemManager.IsItemRegistered("battery") ? "battery" : "cuke";
                var b = S1API.Items.Storable.ItemCreator.CloneFrom(donor)
                    .WithBasicInfo(ItemId, "Burner Phone", "Disposable encrypted phone. Cuts heat (-22 Case File) but drops 2-3 customer contacts on wipe.", ItemCategory.Tools)
                    .WithStackLimit(3)
                    .WithPricing(450f, 0.4f)
                    .WithLegalStatus(LegalStatus.Legal);
                var icon = LabArt.Icon("burner_phone");
                if (icon != null) b = b.WithIcon(icon);
                _def = b.Build();
                Log.Msg("BurnerPhone: registered item " + ItemId);
            }
            catch (Exception e) { Log.Err("BurnerPhone.PreLoad", e); }
        }

        internal static void Tick()
        {
            if (!Core.WorldLoaded) { _equipped = false; return; }
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            var cur = inv?.Equippable;
            bool isBurner = cur?.itemInstance?.ID == ItemId;
            if (isBurner && !_equipped)
            {
                _equipped = true;
                ShowPrompt(true);
            }
            else if (!isBurner && _equipped)
            {
                _equipped = false;
                ShowPrompt(false);
            }
            if (!isBurner) return;
            if (GameInput.IsTyping || Il2CppScheduleOne.UI.PauseMenu.Instance?.IsPaused == true) return;
            if (Il2CppScheduleOne.UI.Phone.Phone.Instance?.IsOpen == true) return;
            if (GameInput.GetButtonDown(GameInput.ButtonCode.PrimaryClick)) UseHeld();
        }

        private static void ShowPrompt(bool on)
        {
            try
            {
                var ipm = InputPromptsManager.Instance;
                if (ipm == null) return;
                if (_prompt == null) foreach (var p in Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.Product.Product_Equippable>())
                    if (p?._consumeInputPrompt != null) { _prompt = UnityEngine.Object.Instantiate(p._consumeInputPrompt); _prompt.Id = "HU_BurnerUse"; break; }
                var prompt = _prompt;
                if (prompt == null) return;
                ipm._promptTextOverrides?.Remove(prompt.Id);
                if (on)
                {
                    ipm.LoadModule(prompt, prompt.Position, "Smash Burner");
                    ipm.UpdateDisplayTextOverride(prompt.Id, "Smash Burner");
                }
                else
                {
                    ipm.ShowHideActivePrompt(prompt.Id, false);
                    ipm.UnloadModule(prompt.Id);
                }
                ipm.RefreshInputPrompts();
            }
            catch { }
        }

        internal static bool UseHeld()
        {
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            var held=inv?.Equippable?.itemInstance;
            if (held?.ID==ItemId && inv.GetAmountOfItem(ItemId)>0)
            {
                if (!ExecuteUse()) return false;
                inv.RemoveAmountOfItem(ItemId,1);
                return true;
            }
            return false;
        }

        internal static bool ExecuteUse()
        {
            if (Net.Coop && !Net.IsHost)
            {
                FeatureSync.Send("burner.use");
                return false; // requester inventory is consumed only by the transaction reservation
            }
            if (CooldownRemaining > 0)
            {
                FeatureUtil.Notify("Burner On Cooldown", $"Wait {CooldownRemaining}h before burning another line.");
                Log.Msg($"BurnerPhone: blocked (cooldown {CooldownRemaining}h left)");
                return false;
            }
            int drop = Mathf.Min(DropAmount, StoryState.CaseFile);
            CaseFileSystem.Add(-DropAmount, "burned phone line");
            StoryState.SetInt("BURN_ReadyAt", Clock + CooldownHours);

            // Drop 2-3 unlocked customers temporarily (never Vince/story actors; can be re-approached)
            var dropped = new List<string>();
            try
            {
                var list = Customer.UnlockedCustomers.ToArray().Where(c => c?.NPC != null && c.NPC.ID != Act2.RatId).ToList();
                var rng = Variants.Rng("BURN." + Clock);
                int want = Math.Min(list.Count, rng.Next(2, 4));
                for (int i = 0; i < want; i++)
                {
                    int idx = rng.Next(list.Count);
                    var c = list[idx]; list.RemoveAt(idx);
                    Customer.UnlockedCustomers.Remove(c);
                    if (!Customer.LockedCustomers.Contains(c)) Customer.LockedCustomers.Add(c);
                    dropped.Add(GameNpcs.FullName(c.NPC));
                }
            }
            catch { }
            StoryState.SetString("BURN_Lost", string.Join(", ", dropped));
            StoryState.SetInt("BURN_Count", StoryState.GetInt("BURN_Count") + 1);
            FeatureUtil.Notify("Burner Destroyed", $"Case File -{drop}. Lost contacts: {(dropped.Count > 0 ? string.Join(", ", dropped) : "none")}.");
            FeatureUtil.Text($"Burned the old line (-{drop} Case File). You lost touch with {(dropped.Count > 0 ? string.Join(", ", dropped) : "a few buyers")} and need to earn them back.");
            Log.Msg($"BurnerPhone: used -> CaseFile -{drop} (now {StoryState.CaseFile}), dropped=[{string.Join(", ", dropped)}], cooldown={CooldownHours}h");
            return true;
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            switch (a)
            {
                case "give": LabContent.Give(ItemId, 1); break;
                case "use": ExecuteUse(); break;
                case "cooldown":
                    StoryState.SetInt("BURN_ReadyAt", args.Count > 1 && int.TryParse(args[1], out var h) && h > 0 ? Clock + h : 0);
                    break;
            }
            Log.Msg($"BurnerPhone: readyIn={CooldownRemaining}h uses={StoryState.GetInt("BURN_Count")} lastLost=[{LostSummary}]");
        }
    }

    public sealed class HuBurnerCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_burner";
        public override string CommandDescription => "Burner phone: hu_burner [status|give|use|cooldown 0]";
        public override string ExampleUsage => "hu_burner use";
        public override void ExecuteCommand(List<string> args)
        {
            try { BurnerPhone.Command(args); }
            catch (Exception e) { Log.Err("hu_burner", e); }
        }
    }
}

