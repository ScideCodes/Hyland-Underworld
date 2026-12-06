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
    /// Recolours the game's stock controls (buttons, sliders, dropdowns, toggles, tabs, inputs, scrollbars) with the HU palette.
    /// Visual only: no listeners are removed or replaced. Reusable for the pause menu / phone later.
    /// </summary>
    internal static class UiControls
    {
        private static readonly string[] PrimaryNames = { "Confirm", "Apply", "Close", "Load", "Begin", "Start" };

        private static Outline AddOutline(Graphic g, Color c)
        {
            var o = g.GetComponent<Outline>() ?? g.gameObject.AddComponent<Outline>();
            o.effectColor = c; o.effectDistance = new Vector2(1f, -1f);
            return o;
        }

        private static void Flat(Image i, Color c) { if (i == null) return; i.sprite = null; i.color = c; }

        /// <summary>Applies every control restyle under root. Returns a short summary for the log.</summary>
        internal static string StyleAll(Transform root)
        {
            int btn = 0, sl = 0, dd = 0, tg = 0, inp = 0, sb = 0, tabs = 0;
            try
            {
                foreach (var b in root.GetComponentsInChildren<Button>(true)) if (StyleButton(b)) btn++;
                foreach (var s in root.GetComponentsInChildren<Slider>(true)) { StyleSlider(s); sl++; }
                foreach (var d in root.GetComponentsInChildren<TMP_Dropdown>(true)) { StyleDropdown(d); dd++; }
                foreach (var i in root.GetComponentsInChildren<TMP_InputField>(true)) { StyleInput(i); inp++; }
                foreach (var sc in root.GetComponentsInChildren<Scrollbar>(true)) { StyleScrollbar(sc); sb++; }
                var tabToggles = new List<Toggle>();
                foreach (var t in root.GetComponentsInChildren<Toggle>(true))
                {
                    if (t.name.EndsWith("Tab")) { tabToggles.Add(t); continue; }
                    if (t.name == "Item") continue; // dropdown items handled with the dropdown
                    StyleCheckbox(t); tg++;
                }
                if (tabToggles.Count > 0) { StyleTabs(tabToggles); tabs = tabToggles.Count; }
                foreach (var im in root.GetComponentsInChildren<Image>(true))
                {
                    if (im.name == "BG Circle") im.color = UiTheme.Edge;
                    else if (im.name == "On Circle") im.color = UiTheme.Red;
                    else if (im.name.StartsWith("Selected") ) im.color = UiTheme.Red;
                }
            }
            catch (Exception e) { Log.Err("UiControls.StyleAll " + root.name, e); }
            return $"{btn} buttons, {sl} sliders, {dd} dropdowns, {tg} checkboxes, {tabs} tabs, {inp} inputs, {sb} scrollbars";
        }

        private static bool StyleButton(Button b)
        {
            if (b == null || b.name.StartsWith("Button") || (b.name.EndsWith("Button") && b.transform.parent != null && b.transform.parent.name == "Content") || b.transform.Find("HU_Bar") != null) return false; // slot/dropdown/toggle internals, main-menu column
            var go = b.gameObject;
            b.transition = Selectable.Transition.None;
            var own = go.GetComponent<Image>();
            var faceTf = go.transform.Find("Button");
            var face = faceTf != null ? faceTf.GetComponent<Image>() : own;
            if (face == null) return false;
            var shade = go.transform.Find("Shade"); if (shade != null) shade.gameObject.SetActive(false);
            if (own != null && own != face) own.color = new Color(1, 1, 1, 0);

            bool primary = PrimaryNames.Contains(b.name);
            var label = go.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name != "Success");
            var parts = new List<(Graphic, Color, Color, Color)>();
            face.sprite = null;
            if (primary)
            {
                face.color = UiTheme.Red;
                parts.Add((face, UiTheme.Red, UiTheme.Red2, UiTheme.Red2.A(0.8f)));
                if (label != null) parts.Add((label, UiTheme.Paper, UiTheme.Paper, UiTheme.Paper));
            }
            else
            {
                face.color = UiTheme.Edge;
                if (face.transform.Find("HU_Fill") == null)
                {
                    var fill = UiTheme.Img(face.transform, "HU_Fill", UiTheme.Bg, 0, 0, 0, 0);
                    UiTheme.Stretch(fill.rectTransform, 1, 1, 1, 1); fill.transform.SetAsFirstSibling();
                }
                parts.Add((face, UiTheme.Edge, UiTheme.Red, UiTheme.Red2));
                if (label != null) parts.Add((label, UiTheme.Muted, UiTheme.Paper, UiTheme.Paper));
            }
            if (label != null)
            {
                UiTheme.Style(label, UiTheme.Role.Button, 22f);
                label.characterSpacing = 3f; label.alignment = TextAlignmentOptions.Midline; label.raycastTarget = false;
                label.enableAutoSizing = true; label.fontSizeMin = 9f; label.fontSizeMax = 22f; label.enableWordWrapping = false;
                label.color = primary ? UiTheme.Paper : UiTheme.Muted;
                label.transform.SetAsLastSibling();
            }
            UiTheme.AddHover(go, parts.ToArray());
            return true;
        }

        private static void StyleSlider(Slider s)
        {
            var t = s.transform;
            Flat(t.Find("Background")?.GetComponent<Image>(), UiTheme.Edge);
            Flat(t.Find("Fill Area/Fill")?.GetComponent<Image>(), UiTheme.Red);
            var h = t.Find("Handle Slide Area/Handle")?.GetComponent<Image>();
            Flat(h, UiTheme.Paper);
            var v = t.Find("Value")?.GetComponent<TMP_Text>(); if (v != null) { v.color = UiTheme.Muted; }
        }

        private static void StyleDropdown(TMP_Dropdown d)
        {
            var img = d.GetComponent<Image>();
            if (img != null) { Flat(img, UiTheme.Panel.A(1f)); AddOutline(img, UiTheme.Edge); }
            d.transition = Selectable.Transition.None;
            foreach (var t in d.transform.GetComponentsInChildren<TMP_Text>(true)) t.color = UiTheme.Paper;
            var arrow = d.transform.Find("Arrow")?.GetComponent<Image>(); if (arrow != null) arrow.color = UiTheme.Muted;
            var tpl = d.transform.Find("Template");
            if (tpl == null) return;
            var ti = tpl.GetComponent<Image>(); if (ti != null) { Flat(ti, UiTheme.Bg); AddOutline(ti, UiTheme.Edge); }
            foreach (var im in tpl.GetComponentsInChildren<Image>(true))
            {
                if (im.name == "Viewport") im.color = UiTheme.Bg;
                else if (im.name == "Item Background") { Flat(im, UiTheme.Bg); }
                else if (im.name == "Item Checkmark") { im.color = UiTheme.Red; }
                else if (im.name == "Handle") { Flat(im, UiTheme.Muted); }
            }
            foreach (var tog in tpl.GetComponentsInChildren<Toggle>(true))
            {
                tog.transition = Selectable.Transition.ColorTint;
                var cb = tog.colors;
                cb.normalColor = Color.white; cb.highlightedColor = new Color(0.45f, 0.13f, 0.11f, 1f);
                cb.pressedColor = new Color(0.6f, 0.15f, 0.13f, 1f); cb.selectedColor = new Color(0.30f, 0.10f, 0.09f, 1f);
                cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f;
                tog.colors = cb;
            }
        }

        private static void StyleInput(TMP_InputField i)
        {
            var img = i.GetComponent<Image>();
            if (img != null) { Flat(img, UiTheme.Bg); AddOutline(img, UiTheme.Edge); }
            i.transition = Selectable.Transition.None;
            try { i.caretColor = UiTheme.Paper; } catch { }
            foreach (var t in i.GetComponentsInChildren<TMP_Text>(true))
                t.color = t.name == "Placeholder" ? UiTheme.Muted : t.name == "Instructions" ? UiTheme.Muted : UiTheme.Paper;
        }

        private static void StyleScrollbar(Scrollbar sc)
        {
            var img = sc.GetComponent<Image>(); if (img != null) { Flat(img, UiTheme.Edge.A(0.45f)); }
            var h = sc.transform.Find("Sliding Area/Handle")?.GetComponent<Image>(); Flat(h, UiTheme.Muted);
        }

        private static void StyleCheckbox(Toggle t)
        {
            var bg = t.transform.Find("Background")?.GetComponent<Image>();
            if (bg != null) { Flat(bg, UiTheme.Bg); AddOutline(bg, UiTheme.Edge); }
            var ck = t.transform.Find("Background/Checkmark")?.GetComponent<Image>() ?? t.transform.Find("Checkmark")?.GetComponent<Image>();
            if (ck != null) { Flat(ck, UiTheme.Red); UiTheme.Stretch(ck.rectTransform, 4, 4, 4, 4); }
            t.transition = Selectable.Transition.None;
        }

        /// <summary>Settings tabs: caps text, muted/paper by state, 2px red underline on the active tab (the game's own checkmark image becomes the underline).</summary>
        private static void StyleTabs(List<Toggle> tabs)
        {
            var first = tabs[0].transform.parent;
            var hlg = first.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) { hlg.spacing = 6f; hlg.childAlignment = TextAnchor.MiddleLeft; hlg.childControlWidth = true; hlg.childForceExpandWidth = true; }
            var labels = new List<(Toggle, TMP_Text)>();
            foreach (var t in tabs)
            {
                var le = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
                le.minWidth = 90f; le.preferredWidth = 100f; le.flexibleWidth = 1f;
                Flat(t.transform.Find("Background")?.GetComponent<Image>(), new Color(0, 0, 0, 0));
                var ck = t.transform.Find("Checkmark")?.GetComponent<Image>();
                if (ck != null)
                {
                    Flat(ck, UiTheme.Red);
                    var rt = ck.rectTransform;
                    rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0);
                    rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(0, 2f);
                }
                var lab = t.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (lab != null)
                {
                    UiTheme.Style(lab, UiTheme.Role.Button, 22f);
                    lab.characterSpacing = 4f; lab.alignment = TextAlignmentOptions.MidlineLeft; lab.margin = new Vector4(6, 0, 0, 0); lab.enableWordWrapping = false;
                    labels.Add((t, lab));
                }
                t.transition = Selectable.Transition.None;
            }
            Action refresh = () => { foreach (var (t, l) in labels) if (t != null && l != null) l.color = t.isOn ? UiTheme.Paper : UiTheme.Muted; };
            foreach (var (t, _) in labels) t.onValueChanged.AddListener((UnityAction<bool>)(_ => { try { refresh(); } catch { } }));
            refresh();
            // panel strip and rect: keep the tab strip inside the (enlarged) panel
            var strip = first.parent;
            var rt2 = strip.GetComponent<RectTransform>();
            if (rt2 != null && strip.name == "TabsPanel")
            {
                rt2.anchorMin = new Vector2(0f, 1f); rt2.anchorMax = new Vector2(1f, 1f); rt2.pivot = new Vector2(0.5f, 0.5f);
                rt2.anchoredPosition = new Vector2(0, -80f); rt2.sizeDelta = new Vector2(-48f, 30f);
            }
        }
    }
}
