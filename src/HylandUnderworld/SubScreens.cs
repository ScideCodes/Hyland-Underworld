using System;
using System.IO;
using System.Linq;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>Per-screen layout for the menu's sub-screens (Continue, New Game, Settings, Credits, dialogs), on top of UiTheme.StyleScreen + UiControls.</summary>
    internal static class SubScreens
    {
        // name -> (amber tag, new size or 0, dialog style)
        private static readonly (string name, string tag, float w, float h, bool dialog)[] Screens =
        {
            ("Continue", "SAVES", 900, 470, false),
            ("NewGameScreen", "NEW CASE", 900, 470, false),
            ("Settings", "CONFIG", 940, 580, false),
            ("Credits", "CREDITS", 520, 470, false),
            ("SetupScreen", "NEW CASE", 640, 340, false),
            ("ImportScreen", "IMPORT", 480, 340, false),
            ("ConfirmOverwriteScreen", "CONFIRM", 480, 200, true),
            ("MessagePopup", "NOTICE", 480, 230, true),
            ("ConfirmExitScreen", "CONFIRM", 480, 230, true),
            ("SettingsScreen_Ingame", "CONFIG", 940, 580, false),
        };

        internal static void StyleAll(Transform root)
        {
            foreach (var s in Screens)
            {
                var tf = root.Find(s.name);
                if (tf == null) continue;
                try
                {
                    int n = UiTheme.StyleScreen(tf);
                    var rt = tf.GetComponent<RectTransform>();
                    if (rt != null && s.w > 0) rt.sizeDelta = new Vector2(s.w, s.h);
                    AddDim(tf); Track(tf);
                    AddTag(tf, s.tag, s.dialog);
                    if (s.name == "Continue" || s.name == "NewGameScreen") StyleSlots(tf);
                    string controls = UiControls.StyleAll(tf);
                    if (s.name.StartsWith("Settings")) SettingsLayout(tf);
                    if (s.name == "Credits") CreditsFix(tf);
                    Log.Msg($"screen {s.name}: {n} texts/panels, {controls}");
                }
                catch (Exception e) { Log.Err("SubScreens " + s.name, e); }
            }
            // lobby widgets (Leave button etc.)
            var lobby = root.Find("LobbyInterface");
            if (lobby != null) Log.Msg("lobby controls: " + UiControls.StyleAll(lobby));
        }

        /// <summary>Settings: dark inner areas, content stretched to the panel (24px padding), tabs a little below the title.</summary>
        private static void SettingsLayout(Transform screen)
        {
            var content = screen.Find("Content");
            if (content == null) return;
            UiTheme.Stretch(content.GetComponent<RectTransform>(), 24, 104, 24, 24);
            var dark = UiTheme.H("121316");
            foreach (var im in content.GetComponentsInChildren<Image>(true))
            {
                string n = im.name;
                if (n == "Viewport" || n == "Scroll View" || n.EndsWith("Panel") || n == "Vertical Layout") { im.sprite = null; im.color = dark; }
            }
            var ci = content.GetComponent<Image>(); if (ci != null) { ci.sprite = null; ci.color = dark; }
        }

        /// <summary>Credits: name/link buttons are plain amber text (no box), original green accent -> amber, content moved below the header.</summary>
        private static void CreditsFix(Transform screen)
        {
            var content = screen.Find("Content");
            if (content == null) return;
            var crt = content.GetComponent<RectTransform>(); UiTheme.Stretch(crt, 0, 18, 0, 0);
            foreach (var b in content.GetComponentsInChildren<Button>(true))
            {
                b.transition = Selectable.Transition.None;
                var img = b.GetComponent<Image>(); if (img != null) { img.sprite = null; img.color = new Color(1, 1, 1, 0); }
                var lab = b.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (lab != null) { lab.color = UiTheme.Amber; UiTheme.AddHover(b.gameObject, (lab, UiTheme.Amber, UiTheme.Paper, UiTheme.Paper)); }
            }
            foreach (var t in content.GetComponentsInChildren<TMP_Text>(true))
                if (t.text != null && t.text.Contains("#5CCF4A")) t.text = t.text.Replace("#5CCF4A", "#E8B923");
            // in-screen dim does not show for Credits: add a root-level one that follows the screen's visibility
            var root = screen.parent;
            if (root != null && root.Find("HU_CreditsDim") == null)
            {
                var d = UiTheme.Img(root, "HU_CreditsDim", UiTheme.Bg.A(0f), 0, 0, 0, 0);
                UiTheme.Stretch(d.rectTransform); d.raycastTarget = false;
                d.transform.SetSiblingIndex(screen.GetSiblingIndex());
                _creditsDim = d; _creditsCg = screen.GetComponent<CanvasGroup>(); _creditsTf = screen;
            }
        }

        private static Image _creditsDim; private static CanvasGroup _creditsCg; private static Transform _creditsTf;
        // 150ms fade + 8px slide up when a styled screen becomes active (game-owned CanvasGroup, e.g. Credits: slide only).
        private sealed class Anim { public RectTransform Rt; public CanvasGroup Cg; public bool OwnCg, WasActive; public float T0 = -1f; public Vector2 Base; }
        private static readonly System.Collections.Generic.List<Anim> Anims = new System.Collections.Generic.List<Anim>();

        private static void Track(Transform tf)
        {
            var rt = tf.GetComponent<RectTransform>(); if (rt == null || Anims.Exists(a => a.Rt == rt)) return;
            var cg = tf.GetComponent<CanvasGroup>();
            Anims.Add(new Anim { Rt = rt, Cg = cg == null ? tf.gameObject.AddComponent<CanvasGroup>() : null, OwnCg = cg == null });
        }

        private static void TickAnims()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = Anims.Count - 1; i >= 0; i--)
            {
                var a = Anims[i];
                if (a.Rt == null) { Anims.RemoveAt(i); continue; }
                bool act = a.Rt.gameObject.activeInHierarchy;
                if (act && !a.WasActive) { a.T0 = now; a.Base = a.Rt.anchoredPosition; }
                a.WasActive = act;
                if (a.T0 < 0f) continue;
                float k = Mathf.Clamp01((now - a.T0) / 0.15f), e = 1f - (1f - k) * (1f - k);
                a.Rt.anchoredPosition = a.Base + new Vector2(0f, -8f * (1f - e));
                if (a.OwnCg && a.Cg != null) a.Cg.alpha = e;
                if (k >= 1f) a.T0 = -1f;
            }
        }

        internal static void Tick()
        {
            try { TickAnims(); } catch (Exception ex) { Log.Err("SubScreens.TickAnims", ex); }
            if (_creditsDim == null || _creditsTf == null) return;
            float a = _creditsTf.gameObject.activeInHierarchy && _creditsCg != null ? _creditsCg.alpha : 0f;
            _creditsDim.color = UiTheme.Bg.A(0.8f * a);
        }

        private static void AddDim(Transform screen)
        {
            if (screen.Find("HU_Dim") != null) return;
            var d = UiTheme.Img(screen, "HU_Dim", UiTheme.Bg.A(0.80f), 0, 0, 0, 0);
            UiTheme.Stretch(d.rectTransform, -3000, -3000, -3000, -3000);
            d.raycastTarget = true;
            d.transform.SetAsFirstSibling();
        }

        /// <summary>Amber evidence tag at the title's left; the title becomes left-aligned Impact caps beside it (centred below the tag in dialogs).</summary>
        private static void AddTag(Transform screen, string tag, bool dialog)
        {
            if (screen.Find("HU_Tag") != null) return;
            var title = screen.Find("Title")?.GetComponent<TMP_Text>();
            var t = UiTheme.Txt(screen, "HU_TagText", tag, UiTheme.Role.Tag, 16f, 0, 0, 200f, 28f, TextAlignmentOptions.Midline);
            float w = Mathf.Max(48f, UiTheme.TextWidth(t) + 22f);
            var bg = UiTheme.Img(screen, "HU_Tag", UiTheme.Amber, 24f, dialog ? 14f : 17f, w, 28f);
            t.transform.SetParent(bg.transform, false);
            UiTheme.TopLeft(t.rectTransform, 0, 0, w, 28f);
            t.alignment = TextAlignmentOptions.Midline;
            if (title != null)
            {
                if (dialog) { title.fontSize = 28f; title.enableWordWrapping = true; title.alignment = TextAlignmentOptions.Center; title.margin = new Vector4(20, 20, 20, 0); }
                else { title.alignment = TextAlignmentOptions.MidlineLeft; title.margin = new Vector4(24f + w + 12f, 0, 0, 0); }
            }
        }

        // ---- save rows ----
        private static void StyleSlots(Transform screen)
        {
            var container = screen.Find("Container");
            if (container == null) return;
            string saveRoot = null;
            try { var lp = Il2CppScheduleOne.Persistence.LoadManager.LastPlayedGame?.SavePath; if (!string.IsNullOrEmpty(lp)) saveRoot = Path.GetDirectoryName(lp.TrimEnd('/', '\\')); } catch { }
            int rows = 0, tags = 0;
            for (int i = 0; i < container.childCount; i++)
            {
                var slot = container.GetChild(i);
                if (!slot.name.StartsWith("Slot") || slot.Find("HU_Div") != null) continue;
                rows++;
                var img = slot.GetComponent<Image>(); if (img != null) { img.sprite = null; img.color = UiTheme.H("16181C"); }
                UiTheme.Img(slot, "HU_Div", UiTheme.Edge, 0, 0, 0, 1f).rectTransform.Let(r => { r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(0.5f, 0); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(0, 1f); });
                var hov = UiTheme.Img(slot, "HU_Hover", UiTheme.Red.A(0), 0, 0, 0, 0); UiTheme.Stretch(hov.rectTransform); hov.transform.SetSiblingIndex(0);
                var bar = UiTheme.Img(slot, "HU_Bar", UiTheme.Red.A(0), 0, 0, 3f, 0);
                bar.rectTransform.anchorMin = new Vector2(0, 0); bar.rectTransform.anchorMax = new Vector2(0, 1); bar.rectTransform.pivot = new Vector2(0, 0.5f);
                bar.rectTransform.anchoredPosition = Vector2.zero; bar.rectTransform.sizeDelta = new Vector2(3f, 0);
                bar.transform.SetSiblingIndex(1);

                var idx = slot.Find("Index")?.GetComponent<TMP_Text>();
                if (idx != null) { UiTheme.Style(idx, UiTheme.Role.Title, 56f); idx.color = UiTheme.Muted; }
                var click = slot.Find("Container/Button");
                if (click != null)
                {
                    var b = click.GetComponent<Button>(); if (b != null) b.transition = Selectable.Transition.None;
                    var ci = click.GetComponent<Image>(); if (ci != null) { ci.sprite = null; ci.color = new Color(1, 1, 1, 0); }
                    UiTheme.AddHover(click.gameObject, (hov, UiTheme.Red.A(0), UiTheme.Red.A(0.13f), UiTheme.Red.A(0.26f)), (bar, UiTheme.Red.A(0), UiTheme.Red, UiTheme.Red2));
                }
                var info = slot.Find("Container/Info");
                if (info == null) continue;
                var org = info.Find("Organisation")?.GetComponent<TMP_Text>();
                if (org != null)
                {
                    UiTheme.Style(org, UiTheme.Role.Body, 24f); org.fontStyle = FontStyles.Bold; org.alignment = TextAlignmentOptions.MidlineLeft;
                    UiTheme.TopLeft(org.rectTransform,100f,4f,250f,34f); org.margin=Vector4.zero;
                    org.enableWordWrapping=false; org.overflowMode=TextOverflowModes.Ellipsis;
                }
                foreach (var t in info.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t == org) continue;
                    t.font = UiTheme.BodyFont ?? t.font;
                    if (t.name == "Text" && t.transform.parent.name == "NetWorth") { t.color = UiTheme.Money; t.fontSize = 15f; }
                    else if (t.name == "Text") { t.color = UiTheme.Muted; t.fontSize = 14f; }
                    else if (t.name == "Version") { t.color = UiTheme.Muted.A(0.7f); t.fontSize = 13f; }
                    else if (t.transform.parent.name != "Export" && t.transform.parent.name != "Import") { t.color = UiTheme.Muted; t.fontSize = 13f; }
                }
                // act tag when that save carries Hyland Underworld progress
                if (org != null && saveRoot != null && idx != null && int.TryParse(idx.text, out var slotNo))
                {
                    var dir = Path.Combine(saveRoot, "SaveGame_" + slotNo);
                    var si = StoryInfo.LoadFromDir(dir);
                    if (si != null && si.Hint != null)
                    {
                        float x = 360f; // native save names update after styling; reserve separate columns
                        var tt = UiTheme.Txt(info, "HU_ActText", si.Hint, UiTheme.Role.Tag, 14f, 0, 0, 200f, 24f, TextAlignmentOptions.Midline);
                        float w = UiTheme.TextWidth(tt) + 18f;
                        var tb = UiTheme.Img(info, "HU_ActTag", UiTheme.Amber, x, 11f, w, 24f);
                        tt.transform.SetParent(tb.transform, false); UiTheme.TopLeft(tt.rectTransform, 0, 0, w, 24f);
                        tt.alignment = TextAlignmentOptions.Midline;
                        tags++;
                    }
                }
            }
            Log.Msg($"{screen.name}: {rows} save rows styled, {tags} act tags");
        }

        private static void Let(this RectTransform r, Action<RectTransform> a) => a(r);
    }
}
