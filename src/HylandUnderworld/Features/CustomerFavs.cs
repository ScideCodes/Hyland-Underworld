using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.UI.Phone.ContactsApp;
using Il2CppTMPro;
using S1API.Console;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 13 (QoL): Customer Favourites.
    /// Shows each unlocked customer's learned favourite lab drugs (from LabDemand), stock affinities/properties,
    /// spend, and deal progress inside the Phone Contacts Detail Panel once 1-2 deals have been closed with them.
    /// Deal counts tracked both via native CompletedDeliveries and StoryState ("CUST_Deals_<id>").
    /// </summary>
    internal static class CustomerFavs
    {
        private static bool _patched;

        internal static void Init()
        {
            if (_patched) return;
            _patched = true;
            try
            {
                var h = new HarmonyLib.Harmony("HylandUnderworld.CustomerFavs");
                var m = AccessTools.Method(typeof(ContactsDetailPanel), nameof(ContactsDetailPanel.Open), new[] { typeof(NPC) });
                if (m != null) h.Patch(m, postfix: new HarmonyMethod(typeof(CustomerFavs), nameof(DetailPostfix)));
                Log.Msg("CustomerFavs: patched ContactsDetailPanel.Open");
            }
            catch (Exception e) { Log.Warn("CustomerFavs patch failed: " + e.Message); }
        }

        internal static void RecordDeal(string npcId, float payment = 0f)
        {
            if (string.IsNullOrEmpty(npcId) || !Net.IsHost) return;
            string k = "CUST_D_" + npcId;
            StoryState.SetInt(k, StoryState.GetInt(k) + 1);
            if (payment > 0f)
            {
                string sk = "CUST_S_" + npcId;
                StoryState.SetInt(sk, StoryState.GetInt(sk) + Mathf.RoundToInt(payment));
            }
        }

        internal static int DealCount(Customer c)
        {
            if (c?.NPC == null) return 0;
            return Mathf.Max(c.CompletedDeliveries, StoryState.GetInt("CUST_D_" + c.NPC.ID));
        }

        internal static string SummaryFor(Customer c)
        {
            if (c?.NPC == null) return "";
            int deals = DealCount(c);
            if (deals < 1) return "Street intel: Close 1-2 deals to learn favourites.";

            var wanted = LabDemand.TopWantedDrugs(c);
            int spend = StoryState.GetInt("CUST_S_" + c.NPC.ID);
            string props = c.CustomerData?.PreferredProperties != null && c.CustomerData.PreferredProperties.Count > 0
                ? string.Join(", ", c.CustomerData.PreferredProperties.ToArray().Select(p => p.Name))
                : "-";
            if (deals == 1)
                return $"Street intel (1 deal): Seems drawn to {wanted.FirstOrDefault() ?? "new stuff"} · Effects: {props}";
            return $"Favourites: {string.Join(", ", wanted.Take(3))}\nLikes: {props}\n{deals} deals" + (spend > 0 ? $" · Est. spend: ${spend:N0}" : "");
        }

        private static void DetailPostfix(ContactsDetailPanel __instance, NPC npc)
        {
            try
            {
                if (__instance == null || npc == null) return;
                Customer cust = null;
                if (Customer.UnlockedCustomers != null)
                    foreach (var c in Customer.UnlockedCustomers) if (c?.NPC == npc || c?.NPC?.ID == npc.ID) { cust = c; break; }
                string line = cust != null ? SummaryFor(cust) : "";
                var box = __instance.transform.Find("HU_CustomerIntel");
                if (string.IsNullOrEmpty(line)) { if (box != null) box.gameObject.SetActive(false); return; }

                TMP_Text existing;
                if (box == null)
                {
                    var rt = UiTheme.NewRect("HU_CustomerIntel", __instance.transform);
                    rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.offsetMin = new Vector2(14f, 4f); rt.offsetMax = new Vector2(-14f, 66f);
                    var bg = rt.gameObject.AddComponent<Image>();
                    bg.color = UiTheme.Bg.A(0.92f); bg.raycastTarget = false;
                    var tr = UiTheme.NewRect("T", rt); UiTheme.Stretch(tr, 8f, 4f, 8f, 4f);
                    existing = tr.gameObject.AddComponent<TextMeshProUGUI>();
                    UiTheme.Style(existing, UiTheme.Role.Body, 12f);
                    existing.enableWordWrapping = true; existing.overflowMode = TextOverflowModes.Ellipsis;
                    existing.color = UiTheme.Amber;
                    box = rt;
                }
                else
                {
                    existing = box.Find("T")?.GetComponent<TMP_Text>();
                }
                box.gameObject.SetActive(true);
                if (existing != null) existing.text = line;
            }
            catch (Exception e) { Log.Warn("CustomerFavs.DetailPostfix: " + e.Message); }
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "list";
            if (a == "reveal" && args.Count > 1)
            {
                RecordDeal(args[1], 150f);
                RecordDeal(args[1], 200f);
            }
            int shown = 0;
            foreach (var c in Customer.UnlockedCustomers.ToArray().Take(12))
            {
                if (c?.NPC == null) continue;
                Log.Msg($"CustomerFavs [{c.NPC.ID} '{GameNpcs.FullName(c.NPC)}']: {SummaryFor(c)}");
                shown++;
            }
            if (shown == 0) Log.Msg("CustomerFavs: 0 unlocked customers");
        }
    }

    public sealed class HuCustCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_cust";
        public override string CommandDescription => "Customer favourites debug: hu_cust [list|reveal <npcId>]";
        public override string ExampleUsage => "hu_cust list";
        public override void ExecuteCommand(List<string> args)
        {
            try { CustomerFavs.Command(args); }
            catch (Exception e) { Log.Err("hu_cust", e); }
        }
    }
}

