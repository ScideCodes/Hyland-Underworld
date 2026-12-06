using System;
using System.Collections.Generic;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppScheduleOne.UI;

namespace HylandUnderworld
{
    /// <summary>HUD additions: Case File widget (top right), Drug Needs widget, Blackout overlay, and hotbar/cash frame recolour.</summary>
    internal static class HudWidgets
    {
        private static GameObject _widget, _needsWidget, _blackoutGo;
        private static CanvasGroup _widgetCg, _needsCg;
        private static Image _widgetFill, _widgetEdge, _needsFill, _needsEdge;
        private static TMP_Text _val, _blackoutTxt;
        private static RectTransform _fill, _needsRt;
        private static Image _needsStripe, _blackoutImg;
        private static readonly List<(GameObject root, TMP_Text label, TMP_Text val, TMP_Text hint, RectTransform fill, Image fillImg, Image barEdge)> NeedRows = new();
        private static readonly List<DrugNeeds.HudRow> Buffer = new();
        private static float _next;
        private static bool _slotsDone, _caseDanger, _needsDanger;
        private static int _lastCf = -1;
        private const float _top = 236f; // below the stock hint box (top right, with its Enter/Dismiss prompt)
        private static string _lastNeedsKey = "";
        internal static void ResetRuntime()
        {
            foreach(var root in new[]{_widget,_needsWidget,_blackoutGo}) if(root!=null) UnityEngine.Object.Destroy(root);
            _widget=_needsWidget=_blackoutGo=null; _widgetCg=_needsCg=null; _widgetFill=_widgetEdge=_needsFill=_needsEdge=_needsStripe=_blackoutImg=null;
            _val=_blackoutTxt=null; _fill=_needsRt=null; NeedRows.Clear(); Buffer.Clear(); _next=0; _slotsDone=_caseDanger=_needsDanger=false; _lastCf=-1; _lastNeedsKey="";
        }

        internal static void Tick()
        {
            try
            {
                if (!Core.WorldLoaded) { _widget = null; _needsWidget = null; _blackoutGo = null; _widgetCg = null; _needsCg = null; NeedRows.Clear(); _slotsDone = false; _lastCf = -1; _lastNeedsKey = ""; return; }
                var hud = HUD.Instance;
                if (hud == null) return;
                if (_blackoutGo == null) BuildBlackout(hud);
                UpdateBlackout();
                UpdateLiveFade();

                float now = Time.realtimeSinceStartup;
                if (now < _next) return;
                _next = now + 0.25f;
                if (_widget == null) Build(hud);
                if (_needsWidget == null) BuildNeeds(hud);
                if (!_slotsDone) StyleSlots(hud);
                if (_widget == null) return;
                bool hudOn = ModSettings.HudWidgetsEnabled;
                bool phone = Il2CppScheduleOne.UI.Phone.Phone.Instance != null && Il2CppScheduleOne.UI.Phone.Phone.Instance.IsOpen;
                if (phone) ModSettings.PingHudActivity();
                bool paused = PauseMenu.Instance != null && PauseMenu.Instance.IsPaused;
                bool showCase = hudOn && StoryState.Act >= 1 && !phone && !paused && !HudFold.Folded; // folded: the F8 tab shows the case number instead
                if (_widget.activeSelf != showCase) _widget.SetActive(showCase);
                if (showCase)
                {
                    int cf = StoryState.CaseFile;
                    _caseDanger = cf >= 50;
                    if (_lastCf != cf) { _lastCf = cf; ModSettings.PingHudActivity(); }
                    _val.text = cf.ToString();
                    _val.color = cf >= 25 ? UiTheme.DangerText : UiTheme.Paper;
                    _fill.sizeDelta = new Vector2(Mathf.Max(2f, 216f * Mathf.Clamp01(cf / 100f)), 6f);
                }
                else _caseDanger = false;
                UpdateNeeds(hudOn, phone, paused, showCase);
                UpdateLiveFade();
            }
            catch (Exception e) { Log.Err("HudWidgets.Tick", e); }
        }

        private static void UpdateLiveFade()
        {
            var fillCol = UiTheme.HudPanel();
            var edgeCol = UiTheme.HudEdge();
            if (_widgetFill != null) _widgetFill.color = fillCol;
            if (_widgetEdge != null) _widgetEdge.color = edgeCol;
            if (_needsFill != null) _needsFill.color = fillCol;
            if (_needsEdge != null) _needsEdge.color = edgeCol;
            if (_widgetCg != null) _widgetCg.alpha = ModSettings.HudIdleAlphaMultiplier(_caseDanger);
            if (_needsCg != null) _needsCg.alpha = ModSettings.HudIdleAlphaMultiplier(_needsDanger);
            for (int i = 0; i < NeedRows.Count; i++)
                if (NeedRows[i].barEdge != null) NeedRows[i].barEdge.color = edgeCol;
        }
        internal static void LateTick()
        {
            if(!Core.WorldLoaded) return;
            var prompt=HUD.Instance?.CurfewPrompt;
            // Stock HUD.Update rewrites this colour every frame, after the one-time slot styling.
            if(prompt!=null && prompt.gameObject.activeInHierarchy && prompt.color.a>.05f) prompt.color=UiTheme.DangerText;
        }

        private static void BuildNeeds(HUD hud)
        {
            UiTheme.InitFonts(null);
            var parent = hud.canvas.transform;
            _needsRt = UiTheme.MakePanel(parent, "HU_NeedsWidget", 0f, 0f, 240f, 58f);
            UiTheme.TopRight(_needsRt, 18f, _top + 70f, 240f, 58f);
            _needsEdge = _needsRt.GetComponent<Image>(); _needsEdge.raycastTarget = false; _needsEdge.color = UiTheme.HudEdge();
            _needsFill = _needsRt.Find("Fill").GetComponent<Image>(); _needsFill.color = UiTheme.HudPanel();
            _needsStripe = _needsRt.Find("Stripe").GetComponent<Image>();
            _needsCg = _needsRt.gameObject.AddComponent<CanvasGroup>(); _needsCg.blocksRaycasts = false;
            NeedRows.Clear();
            for (int i = 0; i < 3; i++)
            {
                float ry = 8f + i * 48f;
                var rowGo = UiTheme.NewRect("Row" + i, _needsRt);
                UiTheme.TopLeft(rowGo, 0f, ry, 240f, 46f);
                var lbl = UiTheme.Txt(rowGo, "L", "", UiTheme.Role.Body, 13f, 12f, 0f, 125f, 18f);
                lbl.fontStyle = FontStyles.UpperCase; lbl.characterSpacing = 1f; lbl.color = UiTheme.Paper; UiTheme.ApplyHudShadow(lbl);
                var val = UiTheme.Txt(rowGo, "V", "", UiTheme.Role.Heading, 16f, 120f, -1f, 108f, 20f, TextAlignmentOptions.TopRight);
                UiTheme.ApplyHudShadow(val);
                var barEdge = UiTheme.Img(rowGo, "E", UiTheme.HudEdge(), 11f, 20f, 218f, 8f);
                UiTheme.Img(rowGo, "B", UiTheme.Bg.A(0.75f), 12f, 21f, 216f, 6f);
                var fillImg = UiTheme.Img(rowGo, "F", UiTheme.Amber, 12f, 21f, 2f, 6f, UiTheme.GradientLeftToRight());
                var hint = UiTheme.Txt(rowGo, "H", "", UiTheme.Role.Body, 11f, 12f, 30f, 216f, 15f, TextAlignmentOptions.TopRight);
                UiTheme.ApplyHudShadow(hint);
                NeedRows.Add((rowGo.gameObject, lbl, val, hint, fillImg.rectTransform, fillImg, barEdge));
            }
            _needsWidget = _needsRt.gameObject;
            _needsWidget.SetActive(false);
        }

        private static void UpdateNeeds(bool hudOn, bool phone, bool paused, bool caseShown)
        {
            if (_needsWidget == null) return;
            DrugNeeds.GetHudRows(Buffer);
            bool show = hudOn && Buffer.Count > 0 && !phone && !paused && !HudFold.Folded;
            if (_needsWidget.activeSelf != show) _needsWidget.SetActive(show);
            if (!show) { _needsDanger = false; return; }

            _needsDanger = DrugNeeds.Hydration <= 35f || DrugNeeds.OverdoseRisk >= 0.35f || DrugNeeds.JawTension >= 0.55f ||
                DrugNeeds.KHole >= 0.50f || DrugNeeds.BadTrip >= 0.40f || DrugNeeds.CrashSeverity >= 0.40f;
            // Wake HUD on row appearance, label changes, or crossing into danger — not on every 1% continuous tick
            string key = Buffer.Count > 0 ? $"{Buffer.Count}:{Buffer[0].Label}:danger={_needsDanger}" : "";
            if (_lastNeedsKey != key) { _lastNeedsKey = key; ModSettings.PingHudActivity(); }

            int count = Mathf.Min(3, Buffer.Count);
            float h = 12f + count * 48f;
            float y = caseShown ? _top + 70f : _top;
            UiTheme.TopRight(_needsRt, 18f, y, 240f, h);
            _needsStripe.color = _needsDanger ? UiTheme.DangerText : Buffer[0].Color;

            for (int i = 0; i < NeedRows.Count; i++)
            {
                var r = NeedRows[i];
                bool on = i < count;
                if (r.root.activeSelf != on) r.root.SetActive(on);
                if (!on) continue;
                var d = Buffer[i];
                var textCol = UiTheme.Contrast(d.Color, UiTheme.HudBg) < 4.5f ? UiTheme.DangerText : d.Color;
                r.label.text = d.Label;
                r.val.text = d.Value;
                r.val.color = textCol;
                r.fillImg.color = d.Color;
                r.fill.sizeDelta = new Vector2(Mathf.Max(2f, 216f * Mathf.Clamp01(d.Fill)), 6f);
                r.hint.text = d.Hint ?? "";
                r.hint.color = string.IsNullOrEmpty(d.Hint) ? UiTheme.Paper.A(0.8f) : textCol;
            }
        }

        private static void BuildBlackout(HUD hud)
        {
            UiTheme.InitFonts(null);
            var rt = UiTheme.NewRect("HU_BlackoutOverlay", hud.canvas.transform);
            UiTheme.Stretch(rt);
            _blackoutImg = rt.gameObject.AddComponent<Image>();
            _blackoutImg.color = new Color(0f, 0f, 0f, 0f);
            _blackoutImg.raycastTarget = false;
            _blackoutTxt = UiTheme.Txt(rt, "BlackoutTxt", "", UiTheme.Role.Heading, 32f, 0f, 0f, 900f, 60f, TextAlignmentOptions.Center);
            UiTheme.ApplyHudShadow(_blackoutTxt);
            _blackoutTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _blackoutTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _blackoutTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _blackoutTxt.rectTransform.anchoredPosition = new Vector2(0f, -95f);
            _blackoutGo = rt.gameObject;
            _blackoutGo.SetActive(false);
        }

        private static void UpdateBlackout()
        {
            if (_blackoutGo == null) return;
            float a = DrugNeeds.BlackoutAlpha;
            bool show = a > 0.01f;
            if (_blackoutGo.activeSelf != show) _blackoutGo.SetActive(show);
            if (!show) return;
            _blackoutImg.color = new Color(0.02f, 0.01f, 0.02f, Mathf.Clamp01(a));
            _blackoutTxt.text = DrugNeeds.BlackoutText ?? "";
            _blackoutTxt.color = UiTheme.DangerText.A(Mathf.Clamp01(a * 1.8f));
        }

        private static void Build(HUD hud)
        {
            UiTheme.InitFonts(null);
            var parent = hud.canvas.transform;
            var p = UiTheme.MakePanel(parent, "HU_CaseFileWidget", 0f, 0f, 240f, 60f);
            UiTheme.TopRight(p, 18f, _top, 240f, 60f);
            var cap = UiTheme.Txt(p, "Cap", "CASE FILE", UiTheme.Role.Body, 14f, 12f, 7f, 145f, 20f);
            cap.characterSpacing = 1.5f; cap.color = UiTheme.Paper; UiTheme.ApplyHudShadow(cap);
            _val = UiTheme.Txt(p, "Val", "0", UiTheme.Role.Heading, 23f, 0, 3f, 228f, 28f, TextAlignmentOptions.TopRight);
            UiTheme.ApplyHudShadow(_val);
            UiTheme.Img(p, "MEdge", UiTheme.HudEdge(), 11f, 40f, 218f, 8f);
            UiTheme.Img(p, "MBg", UiTheme.Bg.A(0.75f), 12f, 41f, 216f, 6f);
            _fill = UiTheme.Img(p, "MFill", UiTheme.Red2, 12f, 41f, 10f, 6f, UiTheme.GradientLeftToRight()).rectTransform;
            foreach (var m in new[] { 25, 50, 75 }) UiTheme.Img(p, "Mk" + m, UiTheme.Paper.A(0.55f), 12f + 216f * m / 100f, 38f, 1f, 12f);
            _widgetEdge = p.GetComponent<Image>(); _widgetEdge.raycastTarget = false; _widgetEdge.color = UiTheme.HudEdge();
            _widgetFill = p.Find("Fill").GetComponent<Image>(); _widgetFill.color = UiTheme.HudPanel();
            _widgetCg = p.gameObject.AddComponent<CanvasGroup>(); _widgetCg.blocksRaycasts = false;
            _widget = p.gameObject; _widget.SetActive(false);
            Log.Msg("HUD Case File widget built");
        }

        private static void StyleSlots(HUD hud)
        {
            try
            {
                var slots = hud.HotbarContainer?.Find("Slots");
                if (slots == null) return;
                int n = 0;
                for (int i = 0; i < slots.childCount; i++)
                {
                    var s = slots.GetChild(i);
                    var bg = s.Find("Background")?.GetComponent<Image>();
                    if (bg != null && s.name.StartsWith("HotbarSlotUI")) { bg.color = UiTheme.Panel.A(0.8f); n++; }
                }
                var cash = slots.Find("CashSlotContainer/CashSlot/Background")?.GetComponent<Image>();
                if (cash != null) cash.color = UiTheme.H("2f4a28", 0.6f);
                foreach (var t in slots.GetComponentsInChildren<TMP_Text>(true))
                    if (t.name == "Balance") t.color = UiTheme.Money;
                if (hud.CurfewPrompt != null)
                {
                    UiTheme.ApplyHudShadow(hud.CurfewPrompt);
                    var cc = hud.CurfewPrompt.color;
                    if (cc.r > 0.3f && cc.a > 0.05f) hud.CurfewPrompt.color = UiTheme.DangerText;
                }
                if (_slotsDone) return;
                _slotsDone = true;
            }
            catch { _slotsDone = true; }
        }
    }
}
