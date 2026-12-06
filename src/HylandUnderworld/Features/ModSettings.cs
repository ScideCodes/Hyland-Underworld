using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Il2CppTMPro;
using S1API.Console;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Persistent mod settings in PlayerPrefs (read live by audio, FX, needs, paranoia, rivals, and HUD).
    /// Also exposes an interactive Phone app ("Mod Settings") and a Pause menu toggleable overlay.
    /// </summary>
    internal static class ModSettings
    {
        private const string P = "HU_Set_";
        internal static readonly string[] DiffLabels = { "Easy", "Normal", "Hard" };
        internal static readonly string[] AggrLabels = { "Low", "Normal", "High" };
        internal static float ScreenFxStrength { get => Mathf.Clamp01(PlayerPrefs.GetFloat(P + "FxStr", 1.0f)); set { PlayerPrefs.SetFloat(P + "FxStr", Mathf.Clamp01(value)); PlayerPrefs.Save(); } }
        internal static bool CameraShakeEnabled { get => PlayerPrefs.GetInt(P + "ShakeOn", 1) == 1; set { PlayerPrefs.SetInt(P + "ShakeOn", value ? 1 : 0); PlayerPrefs.Save(); } }
        internal static bool ParanoiaEnabled { get => PlayerPrefs.GetInt(P + "ParaOn", 1) == 1; set { PlayerPrefs.SetInt(P + "ParaOn", value ? 1 : 0); PlayerPrefs.Save(); } }
        internal static bool HudWidgetsEnabled { get => PlayerPrefs.GetInt(P + "HudOn", 1) == 1; set { PlayerPrefs.SetInt(P + "HudOn", value ? 1 : 0); PlayerPrefs.Save(); } }
        // 2026-12-05: HUD was too see-through at the old 0.46 default; move players still on it to 0.6 (once)
        private static bool _migrated;
        private static float? MigrateThen() { MigrateHud(); return null; }
        private static void MigrateHud()
        {
            if (_migrated) return; _migrated = true;
            if (PlayerPrefs.GetInt(P + "HudAlphaV3", 0) == 1) return;
            // players still on an old default (0.46, then 0.6) move to 0.66; a value they picked themselves stays
            if (PlayerPrefs.HasKey(P + "HudAlpha")) { float v = PlayerPrefs.GetFloat(P + "HudAlpha"); if (Mathf.Abs(v - 0.46f) < 0.005f || Mathf.Abs(v - 0.6f) < 0.005f) PlayerPrefs.SetFloat(P + "HudAlpha", 0.66f); }
            PlayerPrefs.SetInt(P + "HudAlphaV3", 1); PlayerPrefs.Save();
        }
        internal static float HudOpacity { get => MigrateThen() ?? Mathf.Clamp(PlayerPrefs.GetFloat(P + "HudAlpha", 0.66f), 0.2f, 1f); set { PlayerPrefs.SetFloat(P + "HudAlpha", Mathf.Clamp(value, 0.2f, 1f)); PlayerPrefs.Save(); } }
        internal static bool HudIdleFadeEnabled { get => PlayerPrefs.GetInt(P + "HudFade", 1) == 1; set { PlayerPrefs.SetInt(P + "HudFade", value ? 1 : 0); PlayerPrefs.Save(); } }
        internal static int NeedsDifficulty { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Diff", 1), 0, 2); set { PlayerPrefs.SetInt(P + "Diff", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); } }
        internal static int RivalAggression { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "RivalAggr", 1), 0, 2); set { PlayerPrefs.SetInt(P + "RivalAggr", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); } }

        internal static float DifficultyScale => NeedsDifficulty switch { 0 => 0.65f, 2 => 1.40f, _ => 1.0f };
        internal static float RivalAggressionScale => RivalAggression switch { 0 => 0.55f, 2 => 1.50f, _ => 1.0f };

        // Idle fade tracker shared across all on-screen HUD elements
        private static float _lastHudActivity;
        internal static void PingHudActivity() => _lastHudActivity = Time.realtimeSinceStartup;

        /// <summary>Returns 1.0 normally or on danger/activity, fading toward 0.66 after 9s of idle when HudIdleFadeEnabled is true.</summary>
        internal static float HudIdleAlphaMultiplier(bool danger)
        {
            if (danger || !HudIdleFadeEnabled) return 1f;
            float idle = Time.realtimeSinceStartup - _lastHudActivity;
            if (idle < 9f) return 1f;
            return Mathf.Lerp(1f, 0.66f, Mathf.Clamp01((idle - 9f) / 1.5f));
        }

        internal static void ResetDefaults()
        {
            ScreenFxStrength = 1.0f; CameraShakeEnabled = true;
            ParanoiaEnabled = true; HudWidgetsEnabled = true;
            HudOpacity = 0.66f; HudIdleFadeEnabled = true;
            NeedsDifficulty = 1; RivalAggression = 1;
            PingHudActivity();
            ModSettingsApp.Inst?.Refresh();
            ModSettingsOverlay.Refresh();
            Log.Msg("ModSettings: reset to defaults");
        }

        internal static string Summary() =>
            $"fx={ScreenFxStrength:F2} shake={CameraShakeEnabled} paranoia={ParanoiaEnabled} hud={HudWidgetsEnabled}(alpha={HudOpacity:F2},fade={HudIdleFadeEnabled}) diff={DiffLabels[NeedsDifficulty]} rivalAggr={AggrLabels[RivalAggression]}";

        internal static void Command(List<string> args)
        {
            if (args == null || args.Count == 0 || args[0] == "status") { Log.Msg("ModSettings: " + Summary()); return; }
            string k = args[0].ToLowerInvariant();
            if (k == "reset") { ResetDefaults(); return; }
            if (k == "overlay") { var pm = Il2CppScheduleOne.UI.PauseMenu.Instance; if (pm?.Container != null) ModSettingsOverlay.Toggle(pm.Container); return; }
            if (args.Count < 2) { Log.Msg("hu_settings <music|musicvol|fx|shake|paranoia|hud|hudalpha|hudfade|diff|rival|reset|status> [val]"); return; }
            string v = args[1].ToLowerInvariant();
            bool AsBool() => v is "1" or "true" or "on" or "yes";
            float AsFloat() => float.Parse(v, CultureInfo.InvariantCulture);
            switch (k)
            {
                case "fx": ScreenFxStrength = AsFloat(); break;
                case "shake": CameraShakeEnabled = AsBool(); break;
                case "paranoia": ParanoiaEnabled = AsBool(); break;
                case "hud": HudWidgetsEnabled = AsBool(); break;
                case "hudalpha": HudOpacity = AsFloat(); break;
                case "hudfade": HudIdleFadeEnabled = AsBool(); break;
                case "diff":
                    NeedsDifficulty = v is "easy" or "0" ? 0 : v is "hard" or "2" ? 2 : 1;
                    break;
                case "rival":
                    RivalAggression = v is "low" or "0" ? 0 : v is "high" or "2" ? 2 : 1;
                    break;
            }
            PingHudActivity();
            ModSettingsApp.Inst?.Refresh();
            ModSettingsOverlay.Refresh();
            Log.Msg("ModSettings: " + Summary());
        }

        internal sealed class OptRow
        {
            public string Key, Group, Title, Desc;
            public Func<string> GetVal;
            public Action<int> Step; // -1 left/off, +1 right/on, 0 toggle
        }

        internal static List<OptRow> Rows() => new List<OptRow>
        {
            new OptRow { Group="VISUALS", Key="fx", Title="Screen Effect Strength", Desc="Scale post-processing intensity (0-100%).", GetVal=()=>Mathf.RoundToInt(ScreenFxStrength * 100f) + "%", Step=d=>{ ScreenFxStrength += (d >= 0 ? 0.1f : -0.1f); } },
            new OptRow { Group="VISUALS", Key="shake", Title="Camera Shake", Desc="Molly jaw clench & heart pulse camera jitter.", GetVal=()=>CameraShakeEnabled ? "ON" : "OFF", Step=d=>{ CameraShakeEnabled = d == 0 ? !CameraShakeEnabled : d > 0; } },
            new OptRow { Group="HUD & VISIBILITY", Key="hud", Title="HU HUD Widgets", Desc="Show Case File, Needs, Quest & Fold HUD widgets.", GetVal=()=>HudWidgetsEnabled ? "ON" : "OFF", Step=d=>{ HudWidgetsEnabled = d == 0 ? !HudWidgetsEnabled : d > 0; } },
            new OptRow { Group="HUD & VISIBILITY", Key="hudalpha", Title="HUD Panel Opacity", Desc="Transparency of HUD cards (20-100%).", GetVal=()=>Mathf.RoundToInt(HudOpacity * 100f) + "%", Step=d=>{ HudOpacity += (d >= 0 ? 0.08f : -0.08f); } },
            new OptRow { Group="HUD & VISIBILITY", Key="hudfade", Title="HUD Idle Fade", Desc="Fade quiet HUD panels after 9s (warnings stay bright).", GetVal=()=>HudIdleFadeEnabled ? "ON" : "OFF", Step=d=>{ HudIdleFadeEnabled = d == 0 ? !HudIdleFadeEnabled : d > 0; } },
            new OptRow { Group="GAMEPLAY BALANCE", Key="paranoia", Title="Paranoia Encounters", Desc="Fake cops & sirens on stimulants or high Case File.", GetVal=()=>ParanoiaEnabled ? "ON" : "OFF", Step=d=>{ ParanoiaEnabled = d == 0 ? !ParanoiaEnabled : d > 0; } },
            new OptRow { Group="GAMEPLAY BALANCE", Key="diff", Title="Needs & Overdose", Desc="Easy / Normal / Hard dehydration & overdose speed.", GetVal=()=>DiffLabels[NeedsDifficulty], Step=d=>{ NeedsDifficulty = (NeedsDifficulty + (d < 0 ? 2 : 1)) % 3; } },
            new OptRow { Group="GAMEPLAY BALANCE", Key="rival", Title="Rival Aggression", Desc="Low / Normal / High rival dealer steals & ambushes.", GetVal=()=>AggrLabels[RivalAggression], Step=d=>{ RivalAggression = (RivalAggression + (d < 0 ? 2 : 1)) % 3; } },
        };
    }

    public sealed class HuSettingsCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_settings";
        public override string CommandDescription => "View or change mod settings: hu_settings [key value|reset|status]";
        public override string ExampleUsage => "hu_settings hudalpha 0.45";
        public override void ExecuteCommand(List<string> args)
        {
            try { ModSettings.Command(args); }
            catch (Exception e) { Log.Err("hu_settings", e); }
        }
    }

    /// <summary>S1API Phone app for live mod settings (HUD opacity, idle fade, audio, FX, difficulty, aggression).</summary>
    public class ModSettingsApp : PhoneApp
    {
        internal static ModSettingsApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private readonly List<(ModSettings.OptRow opt, TMP_Text val)> _ui = new List<(ModSettings.OptRow, TMP_Text)>();

        protected override string AppName => "HU_Settings";
        protected override string AppTitle => "Mod Settings";
        protected override string IconLabel => "Settings";
        protected override string IconFileName => "hu_settings.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var bg = UiTheme.H("242830"); var fg = UiTheme.Paper; var acc = UiTheme.Amber;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - 128f, y + 0.5f - 128f);
                    float r = p.magnitude;
                    float ang = Mathf.Atan2(p.y, p.x);
                    float teeth = Mathf.Cos(ang * 8f) * 10f;
                    float ring = Gfx.Cov(Mathf.Abs(r - (64f + (r > 52f ? teeth : 0f))) - 14f);
                    float dot = Gfx.Cov(r - 22f);
                    var c = Color.Lerp(bg, fg, ring);
                    c = Color.Lerp(c, acc, dot);
                    t.SetPixel(x, y, c);
                }
            return Gfx.Finish(t);
        }

        protected override void OnCreatedUI(GameObject container)
        {
            try
            {
                UiTheme.InitFonts(null);
                _root = container;
                _ui.Clear();
                var crt = container.GetComponent<RectTransform>();
                float W = Mathf.Max(crt.rect.width, 655f), H = Mathf.Max(crt.rect.height, 1201f), pad = 34f;
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316"); bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                UiTheme.Img(top, "Stripe", UiTheme.Red, 0, 0, W, 4f);
                var tagT = UiTheme.Txt(top, "TagT", "MOD CONFIG", UiTheme.Role.Tag, 18f, 0, 0, 170f, 28f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 30f, 160f, 28f);
                tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, 160f, 28f);
                UiTheme.Txt(top, "Title", "MOD SETTINGS", UiTheme.Role.Title, 52f, pad, 68f, W - 2 * pad - 150f, 60f);

                // Reset button top right
                var rstBtn = MakeBtn(top, "RST", "RESET", UiTheme.H("262930"), UiTheme.Edge, W - pad - 130f, 76f, 130f, 44f, () => ModSettings.ResetDefaults());
                rstBtn.gameObject.name = "HU_ResetBtn";

                float vy = 148f;
                var view = UiTheme.NewRect("HU_View", top); UiTheme.TopLeft(view, 0, vy, W, H - vy);
                var vimg = view.gameObject.AddComponent<Image>(); vimg.color = Color.white; vimg.raycastTarget = true;
                view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var content = UiTheme.NewRect("Content", view);
                content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);

                float y = 8f, rw = W - 2 * pad;
                string lastGrp = null;
                foreach (var opt in ModSettings.Rows())
                {
                    if (opt.Group != lastGrp)
                    {
                        lastGrp = opt.Group;
                        UiTheme.Img(content, "GBar", UiTheme.Red, pad, y + 6f, 4f, 24f);
                        UiTheme.Txt(content, "GT", opt.Group, UiTheme.Role.Caption, 18f, pad + 14f, y + 4f, rw - 20f, 28f, TextAlignmentOptions.MidlineLeft);
                        y += 40f;
                    }
                    var o = opt;
                    UiTheme.Img(content, "RBg", UiTheme.H("16181C"), pad, y, rw, 108f);
                    UiTheme.Img(content, "RLine", UiTheme.Edge, pad, y + 107f, rw, 1f);
                    UiTheme.Txt(content, "N", o.Title, UiTheme.Role.Body, 25f, pad + 16f, y + 10f, rw - 220f, 32f);
                    var d = UiTheme.Txt(content, "D", o.Desc, UiTheme.Role.Muted, 18f, pad + 16f, y + 46f, rw - 230f, 52f);
                    d.enableWordWrapping = true;

                    float bx = pad + rw - 196f, by = y + 30f;
                    MakeBtn(content, "M", "-", UiTheme.H("262930"), UiTheme.Edge, bx, by, 44f, 44f, () => { o.Step(-1); ModSettings.PingHudActivity(); Refresh(); ModSettingsOverlay.Refresh(); });
                    var vt = UiTheme.Txt(content, "V", "", UiTheme.Role.Heading, 22f, bx + 46f, by, 96f, 44f, TextAlignmentOptions.Midline);
                    MakeBtn(content, "P", "+", UiTheme.H("262930"), UiTheme.Edge, bx + 144f, by, 44f, 44f, () => { o.Step(1); ModSettings.PingHudActivity(); Refresh(); ModSettingsOverlay.Refresh(); });
                    _ui.Add((o, vt));
                    y += 116f;
                }
                content.sizeDelta = new Vector2(W, y + 20f);
                var sr = view.gameObject.AddComponent<ScrollRect>();
                sr.content = content; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f; sr.inertia = true;
                Refresh();
                Log.Msg($"ModSettingsApp UI built ({_ui.Count} options)");
            }
            catch (Exception e) { Log.Err("ModSettingsApp.OnCreatedUI", e); }
        }

        internal static Button MakeBtn(Transform parent, string name, string text, Color fill, Color outline, float x, float y, float w, float h, Action onClick)
        {
            var img = UiTheme.Img(parent, name, fill, x, y, w, h);
            img.raycastTarget = true;
            var ol = img.gameObject.AddComponent<Outline>(); ol.effectColor = outline; ol.effectDistance = new Vector2(1.5f, -1.5f);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener((UnityEngine.Events.UnityAction)onClick);
            var lbl = UiTheme.Txt(img.transform, "T", text, UiTheme.Role.Button, 20f, 0, 0, w, h, TextAlignmentOptions.Midline);
            lbl.color = UiTheme.Paper;
            lbl.alignment = TextAlignmentOptions.Center;
            return b;
        }

        internal void Refresh()
        {
            if (_root == null) return;
            foreach (var (opt, val) in _ui) if (val != null) val.text = opt.GetVal();
        }
    }

    /// <summary>Solid modal overlay accessible from Pause menu ("MOD SETTINGS" button) sharing ModSettings rows.</summary>
    internal static class ModSettingsOverlay
    {
        private static GameObject _panel;
        private static readonly List<(ModSettings.OptRow opt, TMP_Text val)> _ui = new List<(ModSettings.OptRow, TMP_Text)>();

        internal static void Toggle(Transform pauseContainer)
        {
            if (_panel != null)
            {
                _panel.SetActive(!_panel.activeSelf);
                if (_panel.activeSelf) Refresh();
                return;
            }
            Build(pauseContainer);
        }

        internal static void Hide() { if (_panel != null) _panel.SetActive(false); }

        private static void Build(Transform parent)
        {
            try
            {
                _ui.Clear();
                var overlay = UiTheme.NewRect("HU_ModSettingsOverlay", parent);
                UiTheme.Stretch(overlay);
                var shade = overlay.gameObject.AddComponent<Image>();
                shade.color = UiTheme.Bg.A(0.82f); shade.raycastTarget = true;
                var card = UiTheme.MakePanel(overlay, "Card", 480f, 90f, 960f, 880f);
                card.GetComponent<Image>().raycastTarget = true;
                card.Find("Fill").GetComponent<Image>().color = UiTheme.Panel.A(0.98f);
                UiTheme.Txt(card, "Title", "HYLAND MOD SETTINGS", UiTheme.Role.Title, 42f, 28f, 20f, 650f, 52f);
                ModSettingsApp.MakeBtn(card, "CloseBtn", "CLOSE", UiTheme.Red, UiTheme.Red2, 810f, 22f, 120f, 42f, Hide);
                ModSettingsApp.MakeBtn(card, "ResetBtn", "RESET", UiTheme.H("262930"), UiTheme.Edge, 678f, 22f, 120f, 42f, ModSettings.ResetDefaults);
                UiTheme.Img(card, "Rule", UiTheme.Edge, 28f, 80f, 904f, 1f);

                float y = 94f;
                foreach (var opt in ModSettings.Rows())
                {
                    var o = opt;
                    UiTheme.Img(card, "RowBg", UiTheme.Bg.A(0.85f), 28f, y, 904f, 70f);
                    UiTheme.Txt(card, "G", o.Group, UiTheme.Role.Caption, 11f, 40f, y + 6f, 260f, 16f);
                    UiTheme.Txt(card, "N", o.Title, UiTheme.Role.Body, 20f, 40f, y + 22f, 280f, 26f);
                    UiTheme.Txt(card, "D", o.Desc, UiTheme.Role.Muted, 14f, 40f, y + 46f, 600f, 20f);
                    ModSettingsApp.MakeBtn(card, "M", "-", UiTheme.H("262930"), UiTheme.Edge, 700f, y + 16f, 42f, 38f, () => { o.Step(-1); ModSettings.PingHudActivity(); Refresh(); ModSettingsApp.Inst?.Refresh(); });
                    var vt = UiTheme.Txt(card, "V", "", UiTheme.Role.Heading, 18f, 748f, y + 16f, 92f, 38f, TextAlignmentOptions.Midline);
                    ModSettingsApp.MakeBtn(card, "P", "+", UiTheme.H("262930"), UiTheme.Edge, 846f, y + 16f, 42f, 38f, () => { o.Step(1); ModSettings.PingHudActivity(); Refresh(); ModSettingsApp.Inst?.Refresh(); });
                    _ui.Add((o, vt));
                    y += 76f;
                }
                _panel = overlay.gameObject;
                Refresh();
                Log.Msg("ModSettingsOverlay built");
            }
            catch (Exception e) { Log.Err("ModSettingsOverlay.Build", e); }
        }

        internal static void Refresh()
        {
            if (_panel == null || !_panel.activeSelf) return;
            foreach (var (opt, val) in _ui) if (val != null) val.text = opt.GetVal();
        }
    }
}
