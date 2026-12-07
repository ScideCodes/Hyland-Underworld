using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone;
using Il2CppTMPro;
using S1API.Console;
using S1API.GameTime;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Programmatic WCAG contrast audit and viewport/UI-scale verification helpers.
    /// Reports every visible text element across active canvases whose effective contrast falls below 3.0:1.
    /// </summary>
    internal static class UiAudit
    {
        private static readonly Regex TagRx = new Regex("<[^>]+>", RegexOptions.Compiled);

        internal static void RunAudit(string label)
        {
            try
            {
                int checkedCount = 0, hitsBelow3 = 0, below45 = 0;
                var inspected = new HashSet<int>();
                var roots = new List<Transform>();
                var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
                foreach (var c in canvases)
                {
                    if (c == null || !c.isActiveAndEnabled || !c.gameObject.activeInHierarchy) continue;
                    roots.Add(c.transform);
                }
                // The phone renders into a texture. Its canvas need not be enabled as a screen-space canvas.
                if (Phone.Instance?.IsOpen == true)
                {
                    if (AppsCanvas.Instance != null) roots.Insert(0, AppsCanvas.Instance.transform);
                    if (HomeScreen.Instance != null) roots.Insert(0, HomeScreen.Instance.transform);
                }
                foreach (var root in roots)
                {
                    // Check TMP_Text
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        if (!ShouldInspect(t, root, out float alpha, out string plain) || !inspected.Add(t.GetInstanceID())) continue;
                        checkedCount++;
                        EvalElement(label, root.name, t.transform, plain, t.color, alpha, HasShadow(t), ref hitsBelow3, ref below45);
                    }
                    // Check legacy UnityEngine.UI.Text (Phone/InfoBar/Contacts etc.)
                    foreach (var t in root.GetComponentsInChildren<Text>(true))
                    {
                        if (!ShouldInspectLegacy(t, root, out float alpha, out string plain) || !inspected.Add(t.GetInstanceID())) continue;
                        checkedCount++;
                        EvalElement(label, root.name, t.transform, plain, t.color, alpha, false, ref hitsBelow3, ref below45);
                    }
                }
                Log.Msg($"UiAudit [{label}]: checked={checkedCount} hitsBelow3={hitsBelow3} below45={below45}");
            }
            catch (Exception e) { Log.Err("UiAudit.RunAudit", e); }
        }

        private static bool ShouldInspect(TMP_Text t, Transform root, out float alpha, out string plain)
        {
            alpha = 0f; plain = "";
            if (t == null || !t.enabled || !t.gameObject.activeInHierarchy) return false;
            if (t.fontSize <= 1f || string.IsNullOrWhiteSpace(t.text)) return false;
            alpha = EffectiveAlpha(t.transform, root, t.color.a);
            if (alpha < 0.30f) return false;
            if (IsCollapsed(t.transform, root)) return false;
            plain = TagRx.Replace(t.text, "").Trim();
            return !string.IsNullOrEmpty(plain);
        }

        private static bool ShouldInspectLegacy(Text t, Transform root, out float alpha, out string plain)
        {
            alpha = 0f; plain = "";
            if (t == null || !t.enabled || !t.gameObject.activeInHierarchy) return false;
            if (string.IsNullOrWhiteSpace(t.text)) return false;
            alpha = EffectiveAlpha(t.transform, root, t.color.a);
            if (alpha < 0.30f) return false;
            if (IsCollapsed(t.transform, root)) return false;
            plain = t.text.Trim();
            return !string.IsNullOrEmpty(plain);
        }

        private static bool IsCollapsed(Transform tf, Transform root)
        {
            for (var p = tf; p != null; p = p.parent)
            {
                if (p == root) break; // world-space phone canvases legitimately use a tiny root scale
                if (p.localScale.x < 0.05f || p.localScale.y < 0.05f) return true;
            }
            return false;
        }

        private static float EffectiveAlpha(Transform tf, Transform root, float selfA)
        {
            float a = selfA;
            for (var p = tf; p != null; p = p.parent)
            {
                var cg = p.GetComponent<CanvasGroup>();
                if (cg != null) a *= cg.alpha;
                if (p == root) break;
            }
            return a;
        }

        private static bool HasShadow(TMP_Text t)
        {
            try
            {
                var mat = t.fontSharedMaterial;
                return mat != null && mat.IsKeywordEnabled("UNDERLAY_ON");
            }
            catch { return false; }
        }

        private static Color EffectiveBackdrop(Transform tf, Transform canvasRoot, out bool isHud, out float localAlpha)
        {
            isHud = canvasRoot != null && (canvasRoot.name.IndexOf("HUD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                canvasRoot.name.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                canvasRoot.name.IndexOf("Compass", StringComparison.OrdinalIgnoreCase) >= 0);
            // Collect ancestor Image layers from outer -> inner, skipping item/avatar icons so they don't spoof white panel backgrounds.
            // Only CanvasGroups strictly below the nearest opaque background fade text relative to that background.
            var layers = new List<(Color col, bool opaque, float cgBelow)>();
            float cgAccum = 1f;
            localAlpha = 1f;
            bool hitBg = false;
            for (var p = tf.parent; p != null; p = p.parent)
            {
                var im = p.GetComponent<Image>();
                if (im != null && im.enabled && im.gameObject.activeInHierarchy && im.color.a > 0.04f && im.GetComponent<Mask>() == null &&
                    im.name != "Icon" && im.name != "Avatar")
                {
                    layers.Add((im.color, im.color.a > 0.85f, cgAccum));
                    if (!hitBg) { localAlpha = cgAccum; hitBg = true; }
                }
                var cg = p.GetComponent<CanvasGroup>();
                if (cg != null) cgAccum *= cg.alpha;
                if (p == canvasRoot) break;
            }
            if (!hitBg) localAlpha = cgAccum;
            Color bg = isHud ? new Color(0.28f, 0.28f, 0.28f, 1f) : new Color(0.06f, 0.06f, 0.07f, 1f);
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var c = layers[i].col;
                bg = Color.Lerp(bg, new Color(c.r, c.g, c.b, 1f), Mathf.Clamp01(c.a));
            }
            return bg;
        }

        private static void EvalElement(string label, string canvasName, Transform tf, string plain, Color fgRaw, float fgAlpha, bool hasShadow, ref int hitsBelow3, ref int below45)
        {
            var canvasRoot = tf.GetComponentInParent<Canvas>()?.transform;
            var bg = EffectiveBackdrop(tf, canvasRoot, out bool isHud, out float localAlpha);
            float relAlpha = Mathf.Clamp01(fgRaw.a * localAlpha);
            var fg = Color.Lerp(bg, new Color(fgRaw.r, fgRaw.g, fgRaw.b, 1f), relAlpha);
            float ratio = UiTheme.Contrast(fg, bg);
            if (isHud && (hasShadow || tf.GetComponent<Shadow>() != null || tf.GetComponent<Outline>() != null))
            {
                var shadowRim = Color.Lerp(bg, Color.black, 0.72f);
                ratio = Mathf.Max(ratio, UiTheme.Contrast(fg, shadowRim));
            }
            bool whiteOnWhite = UiTheme.Luminance(fg) > 0.65f && UiTheme.Luminance(bg) > 0.55f;
            if (ratio < 4.5f) below45++;
            if (ratio < 3.0f || whiteOnWhite)
            {
                hitsBelow3++;
                string sample = plain.Length > 34 ? plain.Substring(0, 34) + "..." : plain;
                Log.Warn($"UiAudit [{label}] FAIL ratio={ratio:F2} fg=#{ColorUtility.ToHtmlStringRGB(fg)} bg=#{ColorUtility.ToHtmlStringRGB(bg)} path={canvasName}/{PathOf(tf, canvasRoot)} txt='{sample}'");
            }
        }

        private static string PathOf(Transform t, Transform root)
        {
            var stack = new Stack<string>();
            for (var p = t; p != null && p != root; p = p.parent)
            {
                stack.Push(p.name);
                if (stack.Count >= 6) break;
            }
            return string.Join("/", stack);
        }

        internal static void CloseOverlayDialogue()
        {
            var dc = UnityEngine.Object.FindObjectOfType<DialogueCanvas>();
            if (dc != null && dc.IsOpen) { dc.OnClose(); dc.Container?.gameObject.SetActive(false); }
        }
    }

    public sealed class HuUiAuditCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_uiaudit";
        public override string CommandDescription => "Run WCAG contrast audit on all visible UI canvases: hu_uiaudit [label]";
        public override string ExampleUsage => "hu_uiaudit hud_day";
        public override void ExecuteCommand(List<string> args)
        {
            string lbl = (args != null && args.Count > 0) ? string.Join("_", args) : "screen";
            UiAudit.RunAudit(lbl);
        }
    }

    public sealed class HuUiScaleCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_uiscale";
        public override string CommandDescription => "Set game UI scale for testing: hu_uiscale <min|max|default|float>";
        public override string ExampleUsage => "hu_uiscale max";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                var st = Singleton<Settings>.Instance;
                if (st == null) { Log.Warn("hu_uiscale: Settings instance null"); return; }
                string v = (args != null && args.Count > 0) ? args[0].ToLowerInvariant() : "1.0";
                float s = v == "min" ? 0.7f : v == "max" ? 1.3f : v == "default" ? 1f : float.Parse(v, CultureInfo.InvariantCulture);
                var ds = st.DisplaySettings;
                ds.UIScale = Mathf.Clamp(s, 0.5f, 1.5f);
                ds.ActiveDisplayIndex = 1; // this test command must never reapply a saved primary-monitor preference
                ds.DisplayMode = DisplaySettings.EDisplayMode.Windowed;
                st.DisplaySettings = ds;
                st.ApplyDisplaySettings(ds);
                Log.Msg($"hu_uiscale -> {ds.UIScale:F2}");
            }
            catch (Exception e) { Log.Err("hu_uiscale", e); }
        }
    }

    public sealed class HuResCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_res";
        public override string CommandDescription => "Set game window resolution: hu_res <w> <h>";
        public override string ExampleUsage => "hu_res 1280 720";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count < 2) { Log.Msg("usage: hu_res <w> <h>"); return; }
                int w = int.Parse(args[0], CultureInfo.InvariantCulture);
                int h = int.Parse(args[1], CultureInfo.InvariantCulture);
                var st = Singleton<Settings>.Instance;
                var ds = st.DisplaySettings;
                var modes = DisplaySettings.GetResolutions();
                int index = -1;
                for(int i=0;i<modes.Count;i++) if(modes[i].width == w && modes[i].height == h) { index=i; break; }
                if(index < 0) { Log.Warn($"hu_res: native display has no {w}x{h} mode"); return; }
                // Keep the host on monitor 2. A co-op guest VM may expose only
                // one virtual display, so index 1 is not a valid guest target.
                int display = Net.Coop && !Net.IsHost && Display.displays.Length == 1 ? 0 : 1;
                ds.ResolutionIndex = index; ds.ActiveDisplayIndex = display; ds.DisplayMode = DisplaySettings.EDisplayMode.Windowed;
                st.DisplaySettings = ds; st.ApplyDisplaySettings(ds);
                Log.Msg($"hu_res requested {w}x{h} display={display}");
                PhoneStyle.Schedule(1f, () => Log.Msg($"hu_res actual {Screen.width}x{Screen.height}"));
            }
            catch (Exception e) { Log.Err("hu_res", e); }
        }
    }

    public sealed class HuTimeCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_time";
        public override string CommandDescription => "Set time of day (24h HHMM): hu_time <1300|2330>";
        public override string ExampleUsage => "hu_time 1300";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count == 0) { Log.Msg($"hu_time now={TimeManager.CurrentTime}"); return; }
                int t = int.Parse(args[0], CultureInfo.InvariantCulture);
                TimeManager.SetTime(t);
                Log.Msg($"hu_time -> {t}");
            }
            catch (Exception e) { Log.Err("hu_time", e); }
        }
    }
}
