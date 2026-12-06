using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Shared look for every Hyland Underworld UI (main menu now; pause menu, loading screen, phone, HUD later).
    /// Palette, fonts, runtime gradient sprites, panel/button/text styling and a tiny hover-colour engine.
    /// All helpers are best-effort and never throw into Unity.
    /// </summary>
    internal static class UiTheme
    {
        internal const string ModVersion = "0.2";

        // ---- palette (docs/UI_STYLE.md) ----
        internal static Color H(string hex, float a = 1f)
        {
            int v = Convert.ToInt32(hex, 16);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, a);
        }
        internal static readonly Color Bg = H("0E0F11");
        internal static readonly Color Panel = H("16181C", 0.92f);
        internal static readonly Color Edge = H("2A2D33");
        internal static readonly Color Red = H("B3261E");
        internal static readonly Color Red2 = H("D93A2F");
        internal static readonly Color Amber = H("E8B923");
        internal static readonly Color Paper = H("E9E4D8");
        internal static readonly Color Muted = H("8C8A84");
        internal static readonly Color Money = H("6FAF5A");
        internal static readonly Color Good = Money;
        internal static readonly Color Warn = Amber;
        internal static readonly Color Danger = Red;
        internal static readonly Color DangerText = H("F2554B");
        internal static readonly Color HudBg = H("0C0D10");

        private static Material _hudTitleMat, _hudBodyMat;

        internal static Color HudPanel(float? alpha = null) => HudBg.A(alpha ?? ModSettings.HudOpacity);
        internal static Color HudEdge() => Edge.A(Mathf.Clamp(ModSettings.HudOpacity * 0.45f, 0.14f, 0.35f));

        internal static float Luminance(Color c)
        {
            static float Lin(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        }

        internal static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return la > lb ? (la + 0.05f) / (lb + 0.05f) : (lb + 0.05f) / (la + 0.05f);
        }

        private static Material GetShadowMat(TMP_FontAsset f, ref Material cache)
        {
            if (f == null || f.material == null) return null;
            if (cache != null) return cache;
            var m = new Material(f.material);
            m.EnableKeyword("UNDERLAY_ON");
            if (m.HasProperty("_UnderlayColor")) m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.92f));
            if (m.HasProperty("_UnderlayOffsetX")) m.SetFloat("_UnderlayOffsetX", 0.65f);
            if (m.HasProperty("_UnderlayOffsetY")) m.SetFloat("_UnderlayOffsetY", -0.80f);
            if (m.HasProperty("_UnderlaySoftness")) m.SetFloat("_UnderlaySoftness", 0.38f);
            if (m.HasProperty("_UnderlayDilate")) m.SetFloat("_UnderlayDilate", 0.24f);
            UnityEngine.Object.DontDestroyOnLoad(m);
            cache = m;
            return cache;
        }

        /// <summary>Applies a cloned TMP underlay drop shadow for floating HUD readability without altering solid UI materials.</summary>
        internal static void ApplyHudShadow(TMP_Text t)
        {
            if (t == null) return;
            InitFonts(null);
            bool isTitle = t.font == _title;
            var mat = isTitle ? GetShadowMat(_title, ref _hudTitleMat) : GetShadowMat(_body ?? _title, ref _hudBodyMat);
            if (mat != null) t.fontSharedMaterial = mat;
        }
        internal static Color A(this Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ---- fonts ----
        private static TMP_FontAsset _title, _body;
        private static bool _fontsInit;
        internal static TMP_FontAsset TitleFont => _title ?? _body;
        internal static TMP_FontAsset BodyFont => _body;

        /// <summary>Logs every TMP font asset, picks the body font (game's OpenSans SemiBold) and builds a condensed title font from Windows.</summary>
        internal static void InitFonts(TMP_FontAsset fallback)
        {
            if (_fontsInit) return;
            _fontsInit = true;
            try
            {
                var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                Log.Msg("TMP fonts: " + string.Join(", ", all.Select(f => f.name)));
                _body = all.FirstOrDefault(f => f.name == "OpenSans-SemiBold SDF") ?? fallback;
                foreach (var file in new[] { "impact.ttf", "bahnschrift.ttf" })
                {
                    string path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", file);
                    if (!System.IO.File.Exists(path)) { Log.Warn($"font file missing: {path}"); continue; }
                    TMP_FontAsset fa = null;
                    try { fa = TMP_FontAsset.CreateFontAsset(path, 0, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true); }
                    catch (Exception e) { Log.Warn($"CreateFontAsset(path) {file}: {e.Message}"); }
                    if (fa != null && fa.HasCharacter('H', true)) { _title = fa; Log.Msg($"title font = {file}"); break; }
                    Log.Warn($"{file} unusable as TMP asset");
                }                if (_title == null)
                {
                    _title = all.FirstOrDefault(f => f.name == "OpenSans-Bold SDF") ?? _body;
                    Log.Msg("title font = game fallback " + _title?.name);
                }
            }
            catch (Exception e) { Log.Err("InitFonts", e); }
        }

        // ---- runtime sprites ----
        private static Sprite _gradH, _vignette;

        private static Sprite Make(Texture2D t)
        {
            return Gfx.Finish(t);
        }

        /// <summary>White, alpha 1 on the left fading to 0 on the right (tint with Image.color). Mockup: solid to 50%, 80% at 72%, clear at 100%.</summary>
        internal static Sprite GradientLeftToRight()
        {
            if (_gradH != null) return _gradH;
            var t = new Texture2D(256, 1, TextureFormat.RGBA32, true);
            for (int x = 0; x < 256; x++)
            {
                float u = x / 255f, a;
                if (u < 0.5f) a = 1f;
                else if (u < 0.72f) a = Mathf.Lerp(1f, 0.8f, (u - 0.5f) / 0.22f);
                else a = Mathf.Lerp(0.8f, 0f, (u - 0.72f) / 0.28f);
                t.SetPixel(x, 0, new Color(1, 1, 1, a));
            }
            return _gradH = Make(t);
        }

        /// <summary>Black radial vignette: clear in the middle, ~80% at the corners.</summary>
        internal static Sprite Vignette()
        {
            if (_vignette != null) return _vignette;
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x / (n - 1f) - 0.5f) * 2f, dy = (y / (n - 1f) - 0.5f) * 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;
                    float a = Mathf.SmoothStep(0f, 0.9f, Mathf.Clamp01((d - 0.33f) / 0.62f));
                    t.SetPixel(x, y, new Color(0, 0, 0, a));
                }
            return _vignette = Make(t);
        }

        private static Sprite _grain;
        /// <summary>128px static noise, tile it with Image.type = Tiled at ~5% alpha.</summary>
        internal static Sprite Grain()
        {
            if (_grain != null) return _grain;
            var t = new Texture2D(128, 128, TextureFormat.RGBA32, true);
            var rnd = new System.Random(7);
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { float v = (float)rnd.NextDouble(); t.SetPixel(x, y, new Color(v, v, v, 1f)); }
            t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Bilinear; t.Apply(true, false); t.hideFlags = HideFlags.HideAndDontSave;
            var s = Sprite.Create(t, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            return _grain = s;
        }

        // ---- element builders (top-left anchored: x right, y DOWN) ----
        internal static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, new[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() });
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        internal static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        internal static void TopRight(RectTransform rt, float rightPad, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-rightPad, -y); rt.sizeDelta = new Vector2(w, h);
        }

        internal static void TopCenter(RectTransform rt, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 1); rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = new Vector2(0f, -y); rt.sizeDelta = new Vector2(w, h);
        }

        internal static void Stretch(RectTransform rt, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        internal static Image Img(Transform parent, string name, Color c, float x, float y, float w, float h, Sprite sprite = null)
        {
            var rt = NewRect(name, parent);
            TopLeft(rt, x, y, w, h);
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = sprite; i.color = c; i.raycastTarget = false;
            return i;
        }

        internal static TMP_Text Txt(Transform parent, string name, string text, Role role, float size, float x, float y, float w, float h, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rt = NewRect(name, parent);
            TopLeft(rt, x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.raycastTarget = false; t.alignment = align;
            t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Overflow;
            Style(t, role, size);
            return t;
        }

        // ---- text ----
        /// <summary>Rendered width of text; works inside inactive screens (where preferredWidth is 0) via GetPreferredValues, with a generous per-character fallback.</summary>
        internal static float TextWidth(TMP_Text t, string text = null)
        {
            text ??= t.text ?? "";
            float w = 0f;
            try { w = t.GetPreferredValues(text).x; } catch { }
            // Inactive screens return a too-small (not zero) measurement, so never go below the per-char estimate.
            return Mathf.Max(w, text.Length * t.fontSize * 0.68f);
        }

        internal enum Role { Title, Heading, Button, Body, Muted, Tag, Caption }

        internal static void Style(TMP_Text t, Role role, float size = -1f)
        {
            if (t == null) return;
            try
            {
                bool caps = role != Role.Body && role != Role.Muted;
                t.font = (role == Role.Title || role == Role.Heading || role == Role.Button) ? TitleFont : BodyFont ?? t.font;
                t.enableAutoSizing = false;
                if (size > 0) t.fontSize = size;
                switch (role)
                {
                    case Role.Title: t.color = Paper; t.characterSpacing = 8f; break;
                    case Role.Heading: t.color = Paper; t.characterSpacing = 6f; break;
                    case Role.Button: t.color = Muted; t.characterSpacing = 6f; break;
                    case Role.Body: t.color = Paper; t.characterSpacing = 0f; break;
                    case Role.Muted: t.color = Muted; t.characterSpacing = 0f; break;
                    case Role.Tag: t.color = H("111111"); t.characterSpacing = 2f; t.fontStyle = FontStyles.Bold; break;
                    case Role.Caption: t.color = Muted; t.characterSpacing = 4f; break;
                }
                if (caps) t.fontStyle |= FontStyles.UpperCase;
            }
            catch (Exception e) { Log.Err("UiTheme.Style", e); }
        }

        // ---- panels ----
        /// <summary>New standalone panel: 1px edge, 92% slate fill, 3px red top stripe. Content goes in the returned rect (top-left coords).</summary>
        internal static RectTransform MakePanel(Transform parent, string name, float x, float y, float w, float h)
        {
            var root = NewRect(name, parent);
            TopLeft(root, x, y, w, h);
            var edge = root.gameObject.AddComponent<Image>(); edge.color = Edge; edge.raycastTarget = true;
            var fill = NewRect("Fill", root); Stretch(fill, 1, 1, 1, 1);
            var fi = fill.gameObject.AddComponent<Image>(); fi.color = Panel; fi.raycastTarget = false;
            Img(root, "Stripe", Red, 0, 0, w, 3f);
            return root;
        }

        /// <summary>Restyle one of the game's screens (child with Background + Title): panel colour, red stripe, title, text colours.</summary>
        internal static int StyleScreen(Transform screen)
        {
            int n = 0;
            try
            {
                var bg = screen.Find("Background")?.GetComponent<Image>();
                if (bg != null)
                {
                    bg.color = Panel; n++;
                    if (screen.Find("HU_Stripe") == null)
                    {
                        var s = Img(screen, "HU_Stripe", Red, 0, 0, 0, 3f);
                        var rt = s.rectTransform; rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(0, 3f); rt.anchoredPosition = Vector2.zero;
                        var e = Img(screen, "HU_Edge", Edge, 0, 0, 0, 0);
                        Stretch(e.rectTransform, -1, -1, -1, -1); e.transform.SetSiblingIndex(0); // behind everything: 1px border showing around the background
                    }
                }
                var title = screen.Find("Title")?.GetComponent<TMP_Text>();
                if (title != null) { Style(title, Role.Heading, 40f); n++; }
                foreach (var t in screen.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t == title) continue;
                    var c = t.color;
                    if (c.r > 0.85f && c.g > 0.85f && c.b > 0.85f) { t.color = Paper.A(c.a); n++; }
                    else if (Mathf.Abs(c.r - c.g) < 0.04f && Mathf.Abs(c.g - c.b) < 0.04f && c.r < 0.8f) { t.color = Muted.A(c.a); n++; }
                    else if (c.g > c.r + 0.2f && c.g > c.b + 0.2f) { t.color = Money.A(c.a); n++; } // original green accents -> money green
                    t.font = BodyFont ?? t.font;
                }
            }
            catch (Exception e) { Log.Err("StyleScreen " + screen.name, e); }
            return n;
        }

        // ---- hover engine (colours driven by EventTrigger entries added next to the game's own) ----
        private class Part { public Graphic G; public Color Idle, Hover, Down; }
        private class Fx { public GameObject Go; public List<Part> Parts = new List<Part>(); public bool Hover, Down; }
        private static readonly List<Fx> _fx = new List<Fx>();

        internal static void ClearFx() => _fx.Clear();

        /// <summary>Tracks pointer hover/press on go and eases each part between its idle/hover/down colour.</summary>
        internal static void AddHover(GameObject go, params (Graphic g, Color idle, Color hover, Color down)[] parts)
        {
            try
            {
                var fx = new Fx { Go = go };
                foreach (var p in parts) { fx.Parts.Add(new Part { G = p.g, Idle = p.idle, Hover = p.hover, Down = p.down }); p.g.color = p.idle; }
                var trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
                void Hook(EventTriggerType type, Action act)
                {
                    var e = new EventTrigger.Entry { eventID = type };
                    e.callback.AddListener((UnityAction<BaseEventData>)(_ => { try { act(); } catch { } }));
                    trig.triggers.Add(e);
                }
                Hook(EventTriggerType.PointerEnter, () => fx.Hover = true);
                Hook(EventTriggerType.Select, () => fx.Hover = true);
                Hook(EventTriggerType.PointerExit, () => { fx.Hover = false; fx.Down = false; });
                Hook(EventTriggerType.Deselect, () => { fx.Hover = false; fx.Down = false; });
                Hook(EventTriggerType.PointerDown, () => fx.Down = true);
                Hook(EventTriggerType.PointerUp, () => fx.Down = false);
                _fx.Add(fx);
            }
            catch (Exception e) { Log.Err("AddHover", e); }
        }

        internal static void Tick()
        {
            if (_fx.Count == 0) return;
            float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var fx = _fx[i];
                if (fx.Go == null) { _fx.RemoveAt(i); continue; }
                foreach (var p in fx.Parts)
                {
                    if (p.G == null) continue;
                    var target = fx.Down ? p.Down : fx.Hover ? p.Hover : p.Idle;
                    p.G.color = Color.Lerp(p.G.color, target, k);
                }
            }
        }

        // ---- full-screen overlays ----
        internal static Image MakeVignette(Transform parent, int siblingIndex)
        {
            var rt = NewRect("HU_Vignette", parent); Stretch(rt);
            var i = rt.gameObject.AddComponent<Image>(); i.sprite = Vignette(); i.color = Color.white; i.raycastTarget = false;
            rt.SetSiblingIndex(siblingIndex);
            var g = NewRect("HU_Grain", parent); Stretch(g);
            var gi = g.gameObject.AddComponent<Image>(); gi.sprite = Grain(); gi.type = Image.Type.Tiled; gi.color = new Color(1, 1, 1, 0.05f); gi.raycastTarget = false;
            g.SetSiblingIndex(siblingIndex);
            return i;
        }
    }
}
