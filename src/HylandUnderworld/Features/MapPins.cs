using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Map;
using S1API.Console;
using S1API.Map;
using S1API.Shops;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 14: Map pins on the in-game Map app (S1API MapPOI) for plugs, mod shops/items,
    /// discovered stashes, raves, turf regions, and last-seen rival dealers, with per-category PlayerPrefs toggles.
    /// </summary>
    internal static class MapPins
    {
        internal static readonly string[] Categories = { "plugs", "shops", "stashes", "raves", "turf", "rivals" };
        private static readonly Dictionary<string, (string cat, MapPOI poi)> Active = new Dictionary<string, (string, MapPOI)>();
        private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>();
        private static float _nextRefresh;

        internal static bool IsCategoryOn(string cat) => PlayerPrefs.GetInt("HU_Pin_" + cat, 1) == 1;
        internal static void SetCategory(string cat, bool on)
        {
            PlayerPrefs.SetInt("HU_Pin_" + cat, on ? 1 : 0); PlayerPrefs.Save();
            ApplyVisibility();
            Log.Msg($"MapPins: {cat} -> {(on ? "ON" : "OFF")}");
        }

        internal static void ResetRuntime()
        {
            foreach (var kv in Active) try { kv.Value.poi?.Remove(); } catch { }
            Active.Clear();
            _nextRefresh = 0f;
        }

        private static Sprite Badge(string key, Color col, int shape) // 0=circle, 1=diamond, 2=square
        {
            if (Icons.TryGetValue(key, out var s) && s != null) return s;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var border = UiTheme.Bg;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f - 32f) / 24f, dy = (y + 0.5f - 32f) / 24f;
                    float d = shape == 1 ? (Mathf.Abs(dx) + Mathf.Abs(dy) - 0.95f)
                            : shape == 2 ? (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) - 0.85f)
                            : (Mathf.Sqrt(dx * dx + dy * dy) - 0.9f);
                    float outer = Gfx.Cov(d * 24f - 3f);
                    float inner = Gfx.Cov(d * 24f);
                    var c = Color.Lerp(new Color(0, 0, 0, 0), border, outer);
                    c = Color.Lerp(c, col, inner);
                    t.SetPixel(x, y, c);
                }
            return Icons[key] = Gfx.Finish(t);
        }

        private static void Upsert(string id, string cat, string label, Vector3 pos, Sprite icon)
        {
            bool vis = IsCategoryOn(cat);
            if (Active.TryGetValue(id, out var cur) && cur.poi != null && !cur.poi.IsRemoved)
            {
                cur.poi.SetLabel(label);
                cur.poi.SetPosition(pos);
                if (icon != null) cur.poi.SetIcon(icon);
                cur.poi.SetVisible(vis);
                return;
            }
            try
            {
                var poi = new MapPOIBuilder(id)
                    .WithLabel(label)
                    .WithPosition(pos)
                    .WithIcon(icon ?? Badge(cat, UiTheme.Amber, 0))
                    .WithTextVisibility(MapPOITextVisibility.OnHover)
                    .WithVisibility(vis)
                    .Build();
                Active[id] = (cat, poi);
            }
            catch (Exception e) { Log.Warn($"MapPins.Upsert {id}: {e.Message}"); }
        }

        private static void Drop(string id)
        {
            if (!Active.TryGetValue(id, out var cur)) return;
            try { cur.poi?.Remove(); } catch { }
            Active.Remove(id);
        }

        private static void ApplyVisibility()
        {
            foreach (var kv in Active)
            {
                try { if (kv.Value.poi != null && !kv.Value.poi.IsRemoved) kv.Value.poi.SetVisible(IsCategoryOn(kv.Value.cat)); }
                catch { }
            }
        }

        internal static void Poll()
        {
            if (!Core.WorldLoaded) return;
            if (Time.realtimeSinceStartup < _nextRefresh) return;
            _nextRefresh = Time.realtimeSinceStartup + 4f;
            RefreshNow();
        }

        internal static void RefreshNow()
        {
            try
            {
                // 1. Plugs
                foreach (var role in new[] { "dutch", "sable", "mouse" })
                {
                    if (!StoryState.GetFlag("PLUG_K_" + role)) { Drop("plug_" + role); continue; }
                    var actor = Actors.Get("plug_" + role);
                    if (actor != null && actor.gameObject.activeInHierarchy)
                        Upsert("plug_" + role, "plugs", $"Plug: {char.ToUpper(role[0])}{role.Substring(1)}", actor.Position, Badge("plug", UiTheme.Amber, 1));
                    else Drop("plug_" + role);
                }

                // 2. Mod shops (Gas-Mart & Oscar's Store carrying mod gear & neutralizers)
                if (Il2CppScheduleOne.UI.Shop.ShopInterface.AllShops != null)
                {
                    foreach (var sh in Il2CppScheduleOne.UI.Shop.ShopInterface.AllShops)
                    {
                        if (sh == null || sh.transform.position == Vector3.zero) continue;
                        string n = sh.ShopName;
                        if (n is "Gas-Mart (West)" or "Gas-Mart (Central)" or "Oscar's Store")
                            Upsert("shop_" + n, "shops", n == "Oscar's Store" ? "Oscar's (Lab & Narcan)" : $"{n} (Recovery)", sh.transform.position, Badge("shop", UiTheme.Money, 2));
                    }
                }

                // 3. Discovered stashes & player safe drop spots
                foreach (var pin in Stashes.GetMapPins()) Upsert(pin.id, "stashes", pin.label, pin.pos, Badge("stash", UiTheme.Paper, 1));
                foreach (var gone in Active.Where(k => k.Value.cat == "stashes").Select(k => k.Key).ToList())
                    if (!Stashes.GetMapPins().Any(p => p.id == gone)) Drop(gone);

                // 4. Raves
                var rave = Raves.ActivePin();
                if (rave.HasValue) Upsert("rave_active", "raves", rave.Value.label, rave.Value.pos, Badge("rave", UiTheme.H("C84BFF"), 0));
                else Drop("rave_active");

                // 5. Turf regions
                foreach (var tp in TurfMapApp.GetMapPins())
                    Upsert("turf_" + tp.id, "turf", tp.label, tp.pos, Badge("turf_" + tp.owner, tp.owner == "you" ? UiTheme.Money : tp.owner == "neutral" ? UiTheme.Muted : UiTheme.Red2, 2));

                // 6. Rivals seen
                foreach (var rp in Rivals.GetMapPins())
                    Upsert("rival_" + rp.id, "rivals", rp.label, rp.pos, Badge("rival", UiTheme.Red, 1));
                foreach (var gone in Active.Where(k => k.Value.cat == "rivals").Select(k => k.Key).ToList())
                    if (!Rivals.GetMapPins().Any(p => "rival_" + p.id == gone)) Drop(gone);
            }
            catch (Exception e) { Log.Warn("MapPins.Refresh: " + e.Message); }
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "list";
            if (a == "toggle" && args.Count > 1)
            {
                string cat = args[1].ToLowerInvariant();
                if (Categories.Contains(cat)) SetCategory(cat, !IsCategoryOn(cat));
            }
            else if (a == "all") { foreach (var c in Categories) SetCategory(c, true); }
            else if (a == "none") { foreach (var c in Categories) SetCategory(c, false); }
            RefreshNow();
            Log.Msg($"MapPins: total={Active.Count} toggles=[{string.Join(", ", Categories.Select(c => $"{c}={(IsCategoryOn(c) ? "on" : "off")}"))}]");
        }
    }

    public sealed class HuPinsCommand : S1API.Console.BaseConsoleCommand
    {
        public override string CommandWord => "hu_pins";
        public override string CommandDescription => "List or toggle map pin categories: hu_pins [list|toggle <cat>|all|none]";
        public override string ExampleUsage => "hu_pins toggle plugs";
        public override void ExecuteCommand(List<string> args)
        {
            try { MapPins.Command(args); }
            catch (Exception e) { Log.Err("hu_pins", e); }
        }
    }
}
