using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using Il2CppTMPro;
using S1API.Console;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 2: Turf Map phone app.
    /// Splits town by Schedule I's regions (EMapRegion / Map.Regions). Tracks control % (0-100),
    /// owner (You / Rival / Contested), customers per neighborhood, +12% price bonus when owned (>=60%),
    /// and rival contest events that players can defend. Synced via StoryState ("TURF_*").
    /// </summary>
    public class TurfMapApp : PhoneApp
    {
        internal static TurfMapApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private TMP_Text _sum, _pinTxt;
        private Transform _content;
        private RectTransform _contentRt;

        protected override string AppName => "HU_TurfMap";
        protected override string AppTitle => "Turf Map";
        protected override string IconLabel => "Turf Map";
        protected override string IconFileName => "hu_turf.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var bg = UiTheme.H("182026"); var road = UiTheme.Edge; var own = UiTheme.Money; var enemy = UiTheme.Red2;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float z1 = Gfx.Cov(Gfx.BoxDist(px, py, 50, 134, 124, 206));
                    float z2 = Gfx.Cov(Gfx.BoxDist(px, py, 132, 134, 206, 206));
                    float z3 = Gfx.Cov(Gfx.BoxDist(px, py, 50, 50, 206, 126));
                    var c = Color.Lerp(bg, own, Mathf.Max(z1, z3 * 0.6f));
                    c = Color.Lerp(c, enemy, z2);
                    if (Mathf.Abs(px - 128) < 4 || Mathf.Abs(py - 130) < 4) c = road;
                    t.SetPixel(x, y, c);
                }
            return Gfx.Finish(t);
        }

        private static readonly (EMapRegion reg, string label, Vector3 center)[] Regions =
        {
            (EMapRegion.Northtown, "Northtown", new Vector3(-40f, 0f, 110f)),
            (EMapRegion.Westville, "Westville", new Vector3(-115f, -3f, 55f)),
            (EMapRegion.Downtown, "Downtown", new Vector3(45f, 0f, 70f)),
            (EMapRegion.Docks, "Docks", new Vector3(-55f, -2f, -72f)),
            (EMapRegion.Suburbia, "Suburbia", new Vector3(55f, 0f, -15f)),
            (EMapRegion.Uptown, "Uptown", new Vector3(115f, 0f, 65f)),
        };

        internal static int ControlOf(EMapRegion reg) => StoryState.GetInt("TURF_" + reg, reg == EMapRegion.Northtown ? 55 : 25);

        internal static string OwnerOf(EMapRegion reg)
        {
            int pct = ControlOf(reg);
            if (pct >= 60) return "you";
            if (pct <= 20) return "rival";
            return "neutral";
        }

        internal static float PriceBonusFor(EMapRegion reg) => ControlOf(reg) >= 60 ? 0.12f : 0f;

        internal static string ContestRegion => StoryState.GetString("TURF_Contest") ?? "";

        internal static void Shift(EMapRegion reg, int delta, string why)
        {
            if (!Net.IsHost) return;
            int before = ControlOf(reg);
            int after = Mathf.Clamp(before + delta, 0, 100);
            if (after == before) return;
            StoryState.SetInt("TURF_" + reg, after);
            Log.Msg($"Turf: {reg} {before}% -> {after}% ({why})");
            Inst?.Refresh();
        }

        internal static void OnCustomerDeal(Customer c)
        {
            if (!Net.IsHost || c?.NPC == null) return;
            Shift(c.NPC.Region, 4, "deal with " + GameNpcs.FullName(c.NPC));
            if (ContestRegion == c.NPC.Region.ToString() && ControlOf(c.NPC.Region) >= 55)
                FinishContest(true);
        }

        internal static void StartContest(EMapRegion reg)
        {
            if (!Net.IsHost) return;
            StoryState.SetString("TURF_Contest", reg.ToString());
            var r = Rivals.AllCrews().FirstOrDefault(c => c.HomeRegion == reg) ?? Rivals.AllCrews().FirstOrDefault();
            if (r != null) Rivals.SpawnPhysical(r);
            FeatureUtil.Notify("Turf Contested", $"Rivals are moving on {reg}! Beat {r?.BossFirst ?? "them"} or close deals there.");
            FeatureUtil.Text($"Heads up: {r?.CrewName ?? "a rival crew"} is contesting {reg}. Push back or lose your price bonus.");
            Log.Msg($"Turf: contest started in {reg}");
            Inst?.Refresh();
        }

        internal static void FinishContest(bool defended)
        {
            if (!Net.IsHost) return;
            string cr = ContestRegion;
            if (string.IsNullOrEmpty(cr)) return;
            if (Enum.TryParse<EMapRegion>(cr, out var reg))
                Shift(reg, defended ? 12 : -15, defended ? "contest defended" : "contest lost");
            StoryState.SetString("TURF_Contest", "");
            FeatureUtil.Notify(defended ? "Turf Defended" : "Turf Lost", defended ? $"Held {cr} (+12% control)." : $"Rivals took control in {cr}.");
            Log.Msg($"Turf: contest ended defended={defended} region={cr}");
            Inst?.Refresh();
        }

        internal static IEnumerable<(string id, string label, string owner, Vector3 pos)> GetMapPins()
        {
            foreach (var (reg, label, center) in Regions)
            {
                string ow = OwnerOf(reg);
                int pct = ControlOf(reg);
                yield return (reg.ToString(), $"{label} ({pct}% {ow.ToUpperInvariant()})", ow, center);
            }
        }

        protected override void OnCreatedUI(GameObject container)
        {
            try
            {
                UiTheme.InitFonts(null);
                _root = container;
                var crt = container.GetComponent<RectTransform>();
                float W = Mathf.Max(crt.rect.width, 655f), H = Mathf.Max(crt.rect.height, 1201f), pad = 32f, rw = W - 2 * pad;
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316"); bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                UiTheme.Img(top, "Stripe", UiTheme.Red, 0, 0, W, 4f);
                var tagT = UiTheme.Txt(top, "TagT", "TERRITORY", UiTheme.Role.Tag, 18f, 0, 0, 160f, 28f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 30f, 150f, 28f);
                tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, 150f, 28f);
                UiTheme.Txt(top, "Title", "HYLAND TURF MAP", UiTheme.Role.Title, 48f, pad, 66f, rw - 170f, 56f);
                var pinBtn = ModSettingsApp.MakeBtn(top, "PinBtn", "PINS", UiTheme.H("242830"), UiTheme.Edge, W - pad - 150f, 70f, 150f, 44f, () =>
                {
                    MapPins.SetCategory("turf", !MapPins.IsCategoryOn("turf"));
                    Refresh();
                });
                _pinTxt = pinBtn.GetComponentInChildren<TMP_Text>();
                _sum = UiTheme.Txt(top, "Sum", "", UiTheme.Role.Caption, 18f, pad, 128f, rw, 26f);

                float vy = 166f;
                var view = UiTheme.NewRect("HU_View", top); UiTheme.TopLeft(view, 0, vy, W, H - vy);
                var vimg = view.gameObject.AddComponent<Image>(); vimg.color = Color.white; vimg.raycastTarget = true;
                view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _contentRt = UiTheme.NewRect("Content", view);
                _contentRt.anchorMin = new Vector2(0, 1); _contentRt.anchorMax = new Vector2(0, 1); _contentRt.pivot = new Vector2(0, 1);
                _content = _contentRt;
                var sr = view.gameObject.AddComponent<ScrollRect>();
                sr.content = _contentRt; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f; sr.inertia = true;

                Refresh();
                Log.Msg("TurfMapApp UI built");
            }
            catch (Exception e) { Log.Err("TurfMapApp.OnCreatedUI", e); }
        }

        internal void Refresh()
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);

            if (_pinTxt != null) _pinTxt.text = MapPins.IsCategoryOn("turf") ? "PINS: ON" : "PINS: OFF";
            int owned = Regions.Count(r => ControlOf(r.reg) >= 60);
            if (_sum != null) _sum.text = $"{owned}/{Regions.Length} NEIGHBOURHOODS CONTROLLED (+12% BONUS AT >=60%)";

            float W = 655f, pad = 32f, rw = W - 2 * pad, y = 8f;
            var allCust = Customer.UnlockedCustomers.ToArray();
            var crews = Rivals.AllCrews();
            foreach (var (reg, label, _) in Regions)
            {
                int pct = ControlOf(reg);
                string own = OwnerOf(reg);
                Color cCol = own == "you" ? UiTheme.Money : own == "rival" ? UiTheme.Red2 : UiTheme.Amber;
                int custs = allCust.Count(c => c?.NPC != null && c.NPC.Region == reg);
                var rival = crews.FirstOrDefault(r => r.HomeRegion == reg && !Rivals.IsBeaten(r.Index));
                bool contested = ContestRegion == reg.ToString();

                UiTheme.Img(_content, "Bg_" + reg, UiTheme.H("16181C"), pad, y, rw, 146f);
                UiTheme.Img(_content, "Bar_" + reg, cCol, pad, y, 5f, 146f);
                UiTheme.Txt(_content, "Name_" + reg, label.ToUpperInvariant(), UiTheme.Role.Heading, 28f, pad + 18f, y + 10f, 300f, 34f);
                string badge = contested ? "CONTESTED!" : own == "you" ? "YOUR TURF (+12%)" : own == "rival" ? "RIVAL HELD" : "CONTESTED / OPEN";
                var bt = UiTheme.Txt(_content, "Own_" + reg, badge, UiTheme.Role.Caption, 18f, pad + rw - 240f, y + 14f, 224f, 26f, TextAlignmentOptions.TopRight);
                bt.color = contested ? UiTheme.Red2 : cCol;
                UiTheme.Txt(_content, "Pct_" + reg, $"{pct}%", UiTheme.Role.Title, 32f, pad + rw - 110f, y + 46f, 94f, 38f, TextAlignmentOptions.TopRight).color = cCol;

                UiTheme.Img(_content, "Edge_" + reg, UiTheme.Edge, pad + 18f, y + 60f, rw - 140f, 12f);
                UiTheme.Img(_content, "Fill_" + reg, cCol, pad + 18f, y + 60f, Mathf.Max(4f, (rw - 140f) * pct / 100f), 12f, UiTheme.GradientLeftToRight());

                string rivalTxt = rival != null ? $"Rival: {rival.CrewName} (-{rival.UndercutPct}%)" : "No active rival crew";
                UiTheme.Txt(_content, "Meta_" + reg, $"Unlocked customers: {custs}  ·  {rivalTxt}", UiTheme.Role.Muted, 18f, pad + 18f, y + 88f, rw - 36f, 44f).enableWordWrapping = true;

                y += 158f;
            }
            _contentRt.sizeDelta = new Vector2(W, y + 20f);
        }

        internal static void DebugOpen()
        {
            var ph = Il2CppScheduleOne.UI.Phone.Phone.Instance; if (ph == null) return;
            ph.SetIsOpen(true);
            PhoneStyle.Schedule(1.2f, () => { if (Inst == null) return; Inst.OpenApp(); Inst.Refresh(); });
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            if (a == "open") { DebugOpen(); return; }
            if (a == "set" && args.Count >= 3 && Enum.TryParse<EMapRegion>(args[1], true, out var r) && int.TryParse(args[2], out var v))
                StoryState.SetInt("TURF_" + r, Mathf.Clamp(v, 0, 100));
            else if (a == "contest")
                StartContest(args.Count > 1 && Enum.TryParse<EMapRegion>(args[1], true, out var cr) ? cr : EMapRegion.Northtown);
            else if (a == "defend")
                FinishContest(true);
            else if (a == "clear")
                foreach (var (rg, _, _) in Regions) StoryState.SetInt("TURF_" + rg, rg == EMapRegion.Northtown ? 55 : 25);

            Inst?.Refresh();
            foreach (var (rg, label, _) in Regions)
                Log.Msg($"Turf[{rg}]: control={ControlOf(rg)}% owner={OwnerOf(rg)} priceBonus=+{PriceBonusFor(rg) * 100f:F0}% contest={ContestRegion == rg.ToString()}");
        }
    }

    public sealed class HuTurfCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_turf";
        public override string CommandDescription => "Turf map: hu_turf [status|open|set <region> <pct>|contest [region]|defend|clear]";
        public override string ExampleUsage => "hu_turf status";
        public override void ExecuteCommand(List<string> args)
        {
            try { TurfMapApp.Command(args); }
            catch (Exception e) { Log.Err("hu_turf", e); }
        }
    }
}
