using System;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppScheduleOne.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// NPC dialogue in the mod's noir look: the spoken line sits on a solid dark panel (it floated over the 3D scene
    /// on a faint shade), choice rows get the panel colour, amber key hints and a red selection frame.
    /// Applies to all NPC dialogue; only colours/fonts/sizes change, the game's behaviour is untouched.
    /// </summary>
    internal static class DialogueStyle
    {
        private static int _styled;
        private static RectTransform _shade, _edge;
        private static TMP_Text _text;
        private static readonly System.Collections.Generic.List<Image> Rows = new System.Collections.Generic.List<Image>();
        private static readonly System.Collections.Generic.List<RectTransform> RowRects = new System.Collections.Generic.List<RectTransform>();
        private static float _next;
        private const float TextW = 620f, PadX = 28f, PadY = 18f;
        internal static void ResetRuntime() { _styled=0; _shade=_edge=null; _text=null; Rows.Clear(); RowRects.Clear(); _next=0; }
        private static readonly Color RowCol = UiTheme.H("23262C", 0.95f);

        internal static void Tick()
        {
            try
            {
                if (!Core.WorldLoaded) { _styled = 0; _shade = null; return; }
                float now = Time.realtimeSinceStartup;
                if (now < _next) return;
                var dc = UnityEngine.Object.FindObjectOfType<DialogueCanvas>();
                if (dc == null) { _next = now + 1f; return; }
                if (_styled != dc.GetInstanceID()) { Style(dc); _styled = dc.GetInstanceID(); }
                _next = now + (dc.IsOpen ? 0.05f : 0.5f);
                if (dc.IsOpen) Fit();
            }
            catch (Exception e) { Log.Err("DialogueStyle.Tick", e); _next = Time.realtimeSinceStartup + 5f; }
        }

        private static void Style(DialogueCanvas dc)
        {
            UiTheme.InitFonts(null);
            var c = dc.Container; if (c == null) return;
            var shade = c.Find("Shade")?.GetComponent<Image>();
            _text = c.Find("DialogueText")?.GetComponent<TMP_Text>();
            if (shade != null)
            {
                shade.sprite = null; shade.color = UiTheme.Bg.A(0.95f); shade.raycastTarget = false;
                _shade = shade.rectTransform;
                var o = shade.gameObject.GetComponent<Outline>() ?? shade.gameObject.AddComponent<Outline>(); o.effectColor = UiTheme.Edge; o.effectDistance = new Vector2(1f, -1f);
                var top = _shade.Find("HU_Top");
                if (top == null)
                {
                    var img = UiTheme.Img(_shade, "HU_Top", UiTheme.Red, 0, 0, 0, 3f);
                    var rt = img.rectTransform; rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(0, 3f);
                    top = rt;
                }
                _edge = top.GetComponent<RectTransform>();
            }
            if (_text != null)
            {
                UiTheme.Style(_text, UiTheme.Role.Body, 19f); _text.fontStyle = FontStyles.Normal; _text.color = UiTheme.Paper;
                _text.alignment = TextAlignmentOptions.Center; _text.lineSpacing = -2f; _text.enableWordWrapping = true;
                _text.rectTransform.sizeDelta = new Vector2(TextW, _text.rectTransform.sizeDelta.y);
            }
            int rows = 0; Rows.Clear(); RowRects.Clear();
            // choice column as wide as the line panel, so the two read as one block
            var ch = c.Find("Choices")?.GetComponent<RectTransform>();
            if (ch != null)
            {
                ch.sizeDelta = new Vector2(TextW + PadX * 2f, ch.sizeDelta.y);
                for (int i = 0; i < ch.childCount; i++) { var r = ch.GetChild(i).GetComponent<RectTransform>(); if (r != null) RowRects.Add(r); }
            }
            var cont = c.Find("Continue")?.GetComponent<RectTransform>(); if (cont != null) RowRects.Add(cont);
            foreach (var name in new[] { "Choices", "Continue" })
            {
                var root = c.Find(name); if (root == null) continue;
                foreach (var bg in root.GetComponentsInChildren<Image>(true))
                {
                    if (bg.name == "Background") { bg.color = RowCol; var ol = bg.gameObject.GetComponent<Outline>() ?? bg.gameObject.AddComponent<Outline>(); ol.effectColor = UiTheme.Edge; ol.effectDistance = new Vector2(1f, -1f); Rows.Add(bg); rows++; }
                    else if (bg.name == "SelectedFrame") bg.color = UiTheme.Red;
                }
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.name == "InputLabel") { t.color = UiTheme.Amber; t.fontStyle = FontStyles.Bold; }
                    else if (t.name == "ChoiceText") { UiTheme.Style(t, UiTheme.Role.Body, 16f); t.fontStyle = FontStyles.Normal; t.color = UiTheme.Paper; }
                }
            }
            Log.Msg($"dialogue styled: shade={(shade != null)} text={(_text != null)} rows={rows}");
        }

        /// <summary>Panel hugs the spoken line (the text box is fixed size; lines vary from one to four rows).</summary>
        private static void Fit()
        {
            if (_shade == null || _text == null) return;
            var pv = _text.GetPreferredValues(_text.text, TextW, 0f);
            float w = TextW + PadX * 2f, h = Mathf.Max(28f, pv.y) + PadY * 2f;
            _text.rectTransform.sizeDelta = new Vector2(TextW, Mathf.Max(28f, pv.y) + 4f);
            _shade.sizeDelta = new Vector2(w, h);
            // sit the line panel just above the choice column (anchored at 36% height) instead of floating 70px over it
            float chTop = 1080f * 0.36f - 540f;
            var tp = new Vector2(0f, chTop + 26f + h / 2f);
            _text.rectTransform.anchoredPosition = tp;
            _shade.anchoredPosition = tp;
            // the game re-tints rows on hover/selection: keep ours (hover still shows through the red SelectedFrame)
            foreach (var b in Rows) if (b != null && b.color != RowCol) b.color = RowCol;
            foreach (var r in RowRects) if (r != null && Mathf.Abs(r.sizeDelta.x - (TextW + PadX * 2f)) > 1f) r.sizeDelta = new Vector2(TextW + PadX * 2f, r.sizeDelta.y);
        }
    }
}
