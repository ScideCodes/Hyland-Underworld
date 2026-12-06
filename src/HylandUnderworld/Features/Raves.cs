using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using S1API.Console;
using S1API.Money;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 9: Underground Raves.
    /// Seeded nocturnal venue, event name, map pin, 
    /// visual lights/speakers/crowd, ~2x payout for Molly/Blotter/Ketamine, and higher police/OD heat.
    /// </summary>
    internal static class Raves
    {
        private static readonly (string spot, string label, string style)[] Venues =
        {
            ("s_chem", "VAT ROOM RAVE", "molly"),
            ("w_west", "OVERPASS BASEMENT", "ketamine"),
            ("s_billy", "HARBOR AFTERHOURS", "blotter"),
        };
        private static readonly string[] Names = { "SUBTERRANEAN 04", "STATIC WAREHOUSE", "CONCRETE PULSE", "REDLINE SESSION", "ACID ALLEY" };

        private static GameObject _rig;
        private static readonly List<Transform> Dancers = new List<Transform>();

        internal static bool IsActive => StoryState.GetFlag("RAVE_On");
        internal static string ActiveSpot => StoryState.GetString("RAVE_Spot") ?? "";
        internal static string ActiveName => StoryState.GetString("RAVE_Name") ?? "";
        internal static string ActiveStyle => StoryState.GetString("RAVE_Style") ?? "molly";
        private static int Clock => StoryState.GetInt("SE_Clock");

        internal static void ResetRuntime()
        {
            DestroyRig();
        }

        internal static (string label, Vector3 pos)? ActivePin()
        {
            if (!IsActive) return null;
            var sp = Places.Find(ActiveSpot);
            return sp != null ? ($"Rave: {ActiveName} (2x Club Drugs)", sp.Pos) : null;
        }

        internal static void RestoreWorld()
        {
            if (IsActive) EnsureVisuals();
            else DestroyRig();
        }

        internal static void StartRave(string forcedSpot = null)
        {
            if (!Net.IsHost) return;
            var pick = string.IsNullOrEmpty(forcedSpot)
                ? Venues.FirstOrDefault(v => v.spot == Variants.Pick("RAVE.spot." + Clock, Venues.Select(x => x.spot).ToArray()))
                : Venues.FirstOrDefault(v => v.spot == forcedSpot);
            if (string.IsNullOrEmpty(pick.spot)) pick = Venues[0];
            string evName = Variants.Pick("RAVE.name." + Clock, Names);

            StoryState.SetFlag("RAVE_On", true);
            StoryState.SetString("RAVE_Spot", pick.spot);
            StoryState.SetString("RAVE_Name", evName);
            StoryState.SetString("RAVE_Style", pick.style);
            StoryState.SetInt("RAVE_EndAt", Clock + 8);
            StoryState.SetInt("RAVE_Sales", 0);

            EnsureVisuals();
            var sp = Places.Find(pick.spot);
            FeatureUtil.Text($"Underground rave tonight: {evName} at {sp?.Name ?? pick.spot}. Club drugs (Molly, Blotter, Ketamine) going for 2x price. Watch for patrols.");
            FeatureUtil.Notify("Underground Rave", $"{evName} live at {sp?.Name ?? pick.spot} (2x prices)!");
            MapPins.RefreshNow();
            Log.Msg($"Raves: started '{evName}' at {pick.spot} style={pick.style}");
        }

        internal static void StopRave()
        {
            if (!Net.IsHost) return;
            StoryState.SetFlag("RAVE_On", false);
            DestroyRig();
            MapPins.RefreshNow();
            Log.Msg("Raves: ended");
        }

        private static void EnsureVisuals()
        {
            var sp = Places.Find(ActiveSpot);
            if (sp == null || _rig != null) return;
            _rig = new GameObject("HU_RaveRig");
            _rig.transform.position = sp.Pos;
            Dancers.Clear();

            // Two subwoofer speaker stacks + colored strobe point light + 6 crowd silhouettes
            for (int side = -1; side <= 1; side += 2)
            {
                var box = FeatureArt.Prop("speaker");
                if (box == null) continue;
                box.transform.SetParent(_rig.transform, false);
                box.transform.localPosition = new Vector3(side * 3.2f, 0f, 2.2f);
            }
            var lgo = new GameObject("HU_RaveLight");
            lgo.transform.SetParent(_rig.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point; lt.range = 18f; lt.intensity = 2.6f; lt.color = new Color(0.85f, 0.25f, 0.95f);

            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI * 2f / 6f;
                var customers = Il2CppScheduleOne.Economy.Customer.UnlockedCustomers.ToArray().Where(c => c?.NPC?.Avatar != null && !GameNpcs.IsDown(c.NPC)).ToArray();
                if (customers.Length == 0) break;
                var d = FeatureArt.Figure(customers[i % customers.Length].NPC.Avatar, true, UiTheme.Panel);
                if (d == null) continue;
                d.transform.SetParent(_rig.transform, false);
                d.transform.localPosition = new Vector3(Mathf.Cos(ang) * 2.5f, 0f, Mathf.Sin(ang) * 2.5f);
                d.transform.localRotation = Quaternion.Euler(0, -ang * Mathf.Rad2Deg - 90, 0);
                Dancers.Add(d.transform);
            }
        }

        private static void DestroyRig()
        {
            Dancers.Clear();
            if (_rig != null) { FeatureArt.Destroy(_rig); _rig = null; }
        }

        internal static void Tick()
        {
            if (!Core.WorldLoaded || !IsActive)
            {
                if (_rig != null) DestroyRig();
                return;
            }
            if (_rig == null) EnsureVisuals();
            var sp = Places.Find(ActiveSpot);
            if (sp == null) return;
            float dist = Vector3.Distance(Places.PlayerPos(), sp.Pos);

            float t = Time.time;
            for (int i = 0; i < Dancers.Count; i++)
            {
                var tr = Dancers[i]; if (tr == null) continue;
                var lp = tr.localPosition;
                lp.y = Mathf.Abs(Mathf.Sin(t * 7f + i * 0.8f)) * 0.14f;
                tr.localPosition = lp;
            }
        }

        internal static void OnHour()
        {
            if (!Net.IsHost) return;
            if (IsActive)
            {
                if (Clock >= StoryState.GetInt("RAVE_EndAt")) { StopRave(); return; }
                // Higher police scrutiny during an active rave
                if (Variants.Rng("RAVE.heat." + Clock).NextDouble() < 0.25) CaseFileSystem.Add(1, "rave patrol heat");
                return;
            }
            int hour = S1API.GameTime.TimeManager.CurrentTime / 100;
            if (StoryState.Act >= 1 && (hour >= 21 || hour <= 2) && Variants.Rng("RAVE.roll." + Clock).NextDouble() < 0.18)
                StartRave();
        }

        internal static (string id, int qty)? FindSale(string preferredDrug = null)
        {
            if (FeatureTransactions.IsRemote) return FeatureTransactions.ReservedSale();
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            if (inv == null) return null;
            foreach (var slot in inv.hotbarSlots)
            {
                string id = slot?.ItemInstance?.ID;
                if (new[] { "molly", "blotter", "ketamine" }.Any(d => id == LabContent.FullId(d) &&
                    (string.IsNullOrEmpty(preferredDrug) || preferredDrug == d || preferredDrug == id))) return (id, Mathf.Min(slot.Quantity, 2));
            }
            return null;
        }

        internal static bool TrySellClubDrug(string preferredDrug = null)
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("rave.sell:" + (preferredDrug ?? "")); return true; }
            if (!IsActive) { FeatureUtil.Notify("No Active Rave", "Wait for a rave night."); return false; }

            var venue = Places.Find(ActiveSpot);
            if(venue == null || Vector3.Distance(FeatureTransactions.Position,venue.Pos)>20f) { FeatureUtil.Notify("Visit the Rave", "Bring your club drugs to the marked venue."); return false; }
            var sale = FindSale(preferredDrug);
            if (sale.HasValue)
            {
                string id = sale.Value.id;
                string match = new[] { "molly", "blotter", "ketamine" }.FirstOrDefault(d => id == LabContent.FullId(d));
                if (match == null || sale.Value.qty <= 0 || sale.Value.qty > 2) return false;
                var def = Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<ProductDefinition>();
                float unitMv = def != null && def.MarketValue > 0f ? def.MarketValue : 65f;
                int qty = sale.Value.qty;
                int pay = Mathf.RoundToInt(unitMv * 2.0f * qty); // 2x rave bonus
                if (!FeatureTransactions.Take(id, qty)) return false;
                FeatureTransactions.ChangeCash(pay);
                StoryState.SetInt("RAVE_Sales", StoryState.GetInt("RAVE_Sales") + qty);
                if (Variants.Rng("RAVE.od." + Clock + qty).NextDouble() < 0.18 * ModSettings.DifficultyScale)
                    CaseFileSystem.Add(3, "rave patrol / buyer collapsed");
                FeatureUtil.Notify("Rave Sale (2x)", $"Sold {qty}x {match} for ${pay:N0}!");
                Log.Msg($"Raves: sold {qty}x {match} at rave '{ActiveName}' for ${pay} (2x market)");
                return true;
            }
            FeatureUtil.Notify("No Club Drugs", "Bring Molly, Blotter, or Ketamine to sell 2x at the rave.");
            return false;
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            switch (a)
            {
                case "start": StartRave(args.Count > 1 ? args[1] : null); break;
                case "tp":
                    var sp = Places.Find(ActiveSpot);
                    if (sp != null)
                    {
                        var dst = sp.Pos + new Vector3(1.5f, 0.2f, -4.5f);
                        Places.Teleport(dst);
                        PhoneStyle.Schedule(0.5f, () => PlayerSingleton<PlayerCamera>.Instance?.LookAt(sp.Pos + Vector3.up, .15f));
                        var p = Player.Local;
                        if (p != null)
                        {
                            var dir = sp.Pos - dst; dir.y = 0f;
                            if (dir.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(dir);
                        }
                    }
                    break;
                case "sell": TrySellClubDrug(args.Count > 1 ? args[1] : null); break;
                case "stop": StopRave(); break;
            }
            Log.Msg($"Rave: active={IsActive} name='{ActiveName}' spot='{ActiveSpot}' style={ActiveStyle} sales={StoryState.GetInt("RAVE_Sales")}");
        }
    }

    public sealed class HuRaveCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_rave";
        public override string CommandDescription => "Underground raves: hu_rave [status|start [spot]|tp|sell|stop]";
        public override string ExampleUsage => "hu_rave start";
        public override void ExecuteCommand(List<string> args)
        {
            try { Raves.Command(args); }
            catch (Exception e) { Log.Err("hu_rave", e); }
        }
    }
}
