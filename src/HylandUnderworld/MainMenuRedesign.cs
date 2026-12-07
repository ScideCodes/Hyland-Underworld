using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Main menu layout from docs/mockup screen 01. Restyles the game's own objects (buttons keep their listeners),
    /// adds the title block, left gradient, vignette, version line and colour-grades the 3D scene.
    /// Hierarchy: MainMenu/Home/{Bank/{Title,Panel/{Continue,NewGame,Settings,Credits,Quit}},Socials}; screens are siblings of Home.
    /// </summary>
    internal static class MainMenuRedesign
    {
        internal const float Left = 96f, RowH = 56f, Gap = 4f, ColW = 520f;

        /// <returns>true when done (or nothing more to do), false to retry later.</returns>
        internal static bool Apply()
        {
            var texts = UnityEngine.Object.FindObjectsOfType<TextMeshProUGUI>();
            var buttons = UnityEngine.Object.FindObjectsOfType<Button>();
            var ver = texts.FirstOrDefault(t => (t.text ?? "").StartsWith("v0.") && t.name == "Text" && t.transform.parent != null && t.transform.parent.name == "Title");
            var credits = buttons.FirstOrDefault(b => b.name == "Credits" && b.transform.parent.name == "Panel");
            var settings = buttons.FirstOrDefault(b => b.name == "Settings" && b.transform.parent.name == "Panel");
            if (ver == null || credits == null || settings == null) { Log.Warn($"menu not ready (ver={ver != null}, credits={credits != null}, settings={settings != null})"); return false; }

            var panel = credits.transform.parent;
            var bank = panel.parent;
            var home = bank.parent;
            var root = home.parent;
            if (home.Find("HU_Brand") != null) return true; // already applied to this menu instance

            // the menu mannequin by the RV stands there in underwear (outfit not loaded in the menu); the scene reads better without it
            foreach (var av in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.AvatarFramework.Avatar>())
                try { av.gameObject.SetActive(false); Log.Msg($"menu: hid avatar '{av.name}'"); } catch { }

            UiTheme.InitFonts(ver.font);
            string gameVersion = ver.text.Trim();
            var info = StoryInfo.Load();

            // 1. background layers: vignette over the 3D scene, left gradient behind the column
            UiTheme.MakeVignette(root, Math.Min(1, root.childCount));
            var brand = UiTheme.NewRect("HU_Brand", home);
            UiTheme.Stretch(brand);
            brand.SetAsFirstSibling();
            var grad = UiTheme.Img(brand, "HU_Gradient", UiTheme.Bg, 0, 0, 760f, 1080f, UiTheme.GradientLeftToRight());
            var gr = grad.rectTransform;
            gr.anchorMin = new Vector2(0, 0); gr.anchorMax = new Vector2(0, 1); gr.pivot = new Vector2(0, 0.5f);
            gr.anchoredPosition = Vector2.zero; gr.sizeDelta = new Vector2(760f, 0f);            var watermark = root.Find("Background")?.GetComponent<Image>();
            if (watermark != null) watermark.color = watermark.color.A(0.05f);

            // 2. original logo sprite hidden (not destroyed), title block
            bank.Find("Title")?.gameObject.SetActive(false);
            UiTheme.Txt(brand, "HU_T1", "HYLAND", UiTheme.Role.Title, 118f, Left, 52f, 800f, 120f);
            var t2 = UiTheme.Txt(brand, "HU_T2", "UNDERWORLD", UiTheme.Role.Title, 118f, Left, 148f, 800f, 120f);
            t2.color = UiTheme.Red2;
            t2.ForceMeshUpdate();
            if (t2.preferredWidth > 640f) { float f = 640f / t2.preferredWidth; var t1 = brand.Find("HU_T1").GetComponent<TMP_Text>(); t1.fontSize *= f; t2.fontSize *= f; }
            UiTheme.Txt(brand, "HU_Tagline", "a Schedule I story", UiTheme.Role.Caption, 22f, Left + 4f, 276f, 600f, 30f);
            UiTheme.Img(brand, "HU_Rule", UiTheme.Red, Left + 4f, 322f, 420f, 2f);
            UiTheme.Txt(brand, "HU_Version", $"Schedule I {gameVersion} · Hyland Underworld {UiTheme.ModVersion}", UiTheme.Role.Caption, 18f, Left + 4f, 1030f, 900f, 24f, TextAlignmentOptions.BottomLeft).fontStyle = FontStyles.Normal;

            // 3. Story button (clone of Credits, before Settings) -> then style the whole column
            if (panel.Find("HU_StoryButton") == null)
            {
                var go = UnityEngine.Object.Instantiate(credits.gameObject, panel);
                go.name = "HU_StoryButton";
                var btn = go.GetComponent<Button>();
                for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--) btn.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener((UnityAction)(() => { try { MainMenu.OpenPanel(); } catch (Exception e) { Log.Err("story click", e); } }));
                foreach (var tt in go.GetComponentsInChildren<TextMeshProUGUI>(true)) tt.text = "Story";
                go.transform.SetSiblingIndex(settings.transform.GetSiblingIndex());
                Log.Msg($"story button cloned from {Path(credits.transform)} -> {Path(go.transform)}");
            }
            // column geometry
            var bankRt = bank.GetComponent<RectTransform>();
            bankRt.anchorMin = new Vector2(0, 1); bankRt.anchorMax = new Vector2(0, 1); bankRt.pivot = new Vector2(0, 1);
            bankRt.anchoredPosition = new Vector2(Left, -352f); bankRt.sizeDelta = new Vector2(ColW, 0f);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(0, 1); prt.pivot = new Vector2(0, 1);
            prt.anchoredPosition = Vector2.zero; prt.sizeDelta = new Vector2(ColW, 6 * RowH + 5 * Gap);
            var vlg = panel.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = Gap; vlg.childAlignment = TextAnchor.UpperLeft;
                vlg.childControlWidth = true; vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
                vlg.padding = new RectOffset();
            }
            else Log.Warn("button panel has no VerticalLayoutGroup");

            int styled = 0;
            for (int i = 0; i < panel.childCount; i++)
            {
                var b = panel.GetChild(i).GetComponent<Button>();
                if (b == null || !b.gameObject.activeSelf) continue;
                StyleButton(b, b.name == "Continue" ? info?.Hint : null);
                styled++;
            }
            Log.Msg($"main menu buttons styled: {styled}");

            // 4. socials muted, screens restyled
            var socials = home.Find("Socials");
            if (socials != null) foreach (var im in socials.GetComponentsInChildren<Image>(true)) if (im.name == "Image") im.color = UiTheme.Muted; // icon only; the button's own transparent Image stays clear
            SubScreens.StyleAll(root);

            ColourGrade();
            RedShiftMagenta();
            StyleLobby(home, root);
            Log.Msg($"quit button: {DescribeClick(buttons.FirstOrDefault(b => b.name == "Quit" && b.transform.parent.name == "Panel"))}");
            return true;
        }

        internal static void StyleButton(Button b, string hint)
        {
            var go = b.gameObject;
            var rt = go.GetComponent<RectTransform>();
            b.transition = Selectable.Transition.None;
            var shine = go.transform.Find("Shine");
            if (shine != null)
            {
                // Native resume events still fade Shine after our restyle hides it before Awake.
                var fader = shine.GetComponent<Il2CppScheduleOne.UI.CanvasGroupFader>();
                if (fader != null && fader._canvasGroup == null) fader._canvasGroup = shine.GetComponent<CanvasGroup>();
                if (fader != null && fader._canvasGroup == null) throw new InvalidOperationException("Styled button fader has no required CanvasGroup: " + go.name);
                shine.gameObject.SetActive(false);
            }
            var self = go.GetComponent<Image>(); if (self != null) self.color = new Color(1, 1, 1, 0); // stays a raycast target
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.minHeight = RowH; le.preferredHeight = RowH; le.preferredWidth = ColW; le.flexibleWidth = 0;

            var bg = UiTheme.Img(go.transform, "HU_Hover", UiTheme.Red.A(0), 0, 0, 0, 0, UiTheme.GradientLeftToRight());
            UiTheme.Stretch(bg.rectTransform); bg.transform.SetAsFirstSibling();
            var bar = UiTheme.Img(go.transform, "HU_Bar", UiTheme.Edge, 0, 0, 4f, 0);
            bar.rectTransform.anchorMin = new Vector2(0, 0); bar.rectTransform.anchorMax = new Vector2(0, 1); bar.rectTransform.pivot = new Vector2(0, 0.5f);
            bar.rectTransform.anchoredPosition = Vector2.zero; bar.rectTransform.sizeDelta = new Vector2(4f, 0f);

            var label = go.transform.Find("ButtonText")?.GetComponent<TMP_Text>();
            if (label != null)
            {
                UiTheme.Style(label, UiTheme.Role.Button, 38f);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.margin = new Vector4(26f, 0f, 0f, 0f);
                label.enableWordWrapping = false;
                label.raycastTarget = false;
            }
            var parts = new List<(Graphic, Color, Color, Color)>
            {
                (bg, UiTheme.Red.A(0f), UiTheme.Red.A(0.30f), UiTheme.Red.A(0.55f)),
                (bar, UiTheme.Edge, UiTheme.Red, UiTheme.Red2),
            };
            if (label != null) parts.Add((label, UiTheme.Muted, UiTheme.Paper, UiTheme.Paper));
            UiTheme.AddHover(go, parts.ToArray());

            if (!string.IsNullOrEmpty(hint) && label != null)
            {
                label.ForceMeshUpdate();
                float x = 26f + label.preferredWidth + 18f;
                var h = UiTheme.Txt(go.transform, "HU_Hint", hint, UiTheme.Role.Caption, 17f, x, 0, 300f, RowH, TextAlignmentOptions.MidlineLeft);
                h.color = UiTheme.Amber; h.characterSpacing = 2f; h.fontStyle = FontStyles.Bold;
                Log.Msg($"continue hint '{hint}' at x={x:0}");
            }
        }

        /// <summary>Darker, colder scene: dim ambient, cool the white lights ~25%, turn magenta lights blood red. Active lights only.</summary>
        private static void ColourGrade()
        {
            try
            {
                RenderSettings.ambientIntensity *= 0.75f;
                var cold = new Color(0.62f, 0.72f, 1f, 1f);
                int cooled = 0, reddened = 0;
                foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
                {
                    var c = l.color;
                    if (c.r > 0.6f && c.r > c.g * 1.3f && c.b > c.g * 0.9f) { l.color = new Color(0.9f, 0.1f, 0.07f, 1f); reddened++; } // magenta / pink / salmon -> blood red
                    else { l.color = Color.Lerp(c, cold, 0.3f); l.intensity *= 0.72f; cooled++; }
                }
                Log.Msg($"colour grade: ambientIntensity={RenderSettings.ambientIntensity:0.00}, {cooled} lights cooled, {reddened} turned red");
            }
            catch (Exception e) { Log.Err("ColourGrade", e); }
        }

        private static string DescribeClick(Button b)
        {
            if (b == null) return "(none)";
            var parts = new List<string>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                parts.Add($"{b.onClick.GetPersistentTarget(i)?.GetIl2CppType().Name}.{b.onClick.GetPersistentMethodName(i)}");
            return parts.Count == 0 ? "no persistent listeners" : string.Join(", ", parts);
        }

        /// <summary>The RV interior glow is a material, not a light: find strongly magenta/pink colours or emissions and shift them to deep red (instanced materials only).</summary>
        private static void RedShiftMagenta()
        {
            try
            {
                int changed = 0;
                foreach (var rend in UnityEngine.Object.FindObjectsOfType<Renderer>())
                {
                    if(rend.gameObject.scene.name!="Menu") continue; // persistent S1API presentation caches belong to gameplay
                    foreach (var sm in rend.sharedMaterials)
                    {
                        if (sm == null) continue;
                        foreach (var prop in new[] { "_EmissionColor", "_EmissiveColor", "_Color", "_BaseColor" })
                        {
                            if (!LabArt.IsColorProperty(sm, prop)) continue;
                            var c = sm.GetColor(prop); float mx = Mathf.Max(c.r, c.g, c.b);
                            if (mx > 0.4f && c.b > c.g * 1.1f && c.r > c.g * 1.1f) Log.Msg($"magenta-ish? {Path(rend.transform)} mat={sm.name} {prop}={c} shader={sm.shader?.name}");
                        }
                    }
                    Material[] mats;
                    try { mats = rend.materials; } catch { continue; }
                    bool touched = false;
                    foreach (var m in mats)
                    {
                        if (m == null) continue;
                        foreach (var prop in new[] { "_EmissionColor", "_Color", "_BaseColor", "_TintColor" })
                        {
                            if (!LabArt.IsColorProperty(m, prop)) continue;
                            var c = m.GetColor(prop);
                            float mx = Mathf.Max(c.r, c.g, c.b);
                            if (mx < 0.05f) continue;
                            // magenta / pink: red and blue clearly above green
                            if (c.r > c.g * 1.5f && c.b > c.g * 1.4f && c.r > 0.35f * mx && c.b > 0.35f * mx)
                            {
                                var nc = new Color(0.70f * mx, 0.09f * mx, 0.07f * mx, c.a);
                                m.SetColor(prop, nc);
                                Log.Msg($"red-shift {ReasonPath(rend.transform)} mat={m.name} {prop} {c} -> {nc}");
                                touched = true; changed++;
                            }
                        }
                    }
                    if (touched) rend.materials = mats;
                }
                Log.Msg($"red-shift: {changed} magenta material colours changed");
            }
            catch (Exception e) { Log.Err("RedShiftMagenta", e); }
        }
        private static string ReasonPath(Transform t) => Path(t);

        /// <summary>Lobby widgets: thin edge, no grey fill, muted title.</summary>
        private static void StyleLobby(Transform home, Transform root)
        {
            try
            {
                var lobby = root.Find("LobbyInterface");
                if (lobby == null) return;
                foreach (var f in lobby.GetComponentsInChildren<Image>(true))
                {
                    if (f.name == "Frame") f.color = UiTheme.Edge;
                    else if (f.name == "Frame (1)") f.color = UiTheme.Edge.A(1f);
                    else if (f.name == "Icon") f.color = UiTheme.Muted;
                }
                var title = lobby.Find("Container/Title")?.GetComponent<TMP_Text>();
                if (title != null) UiTheme.Style(title, UiTheme.Role.Caption, 20f);
                Log.Msg("lobby restyled");
            }
            catch (Exception e) { Log.Err("StyleLobby", e); }
        }

        internal static string Path(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
