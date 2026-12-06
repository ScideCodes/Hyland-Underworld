using System;
using System.IO;
using System.Linq;
using Il2CppTMPro;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>In-game pause menu restyle (mockup 05).</summary>
    internal static class PauseStyle
    {
        private static bool _applied;
        private static float _dumpAt = -1f;
        internal static void ResetRuntime() { _applied=false; _dumpAt=-1f; }

        /// <summary>Autotest "pause" step: open the pause menu through its API.</summary>
        internal static void DebugPause()
        {
            try
            {
                var pm = Il2CppScheduleOne.UI.PauseMenu.Instance;
                if (pm == null) { Log.Warn("pause: no PauseMenu instance"); return; }
                pm.Pause();
                _dumpAt = Time.realtimeSinceStartup + 1.5f;
                Log.Msg("pause menu opened (debug)");
            }
            catch (Exception e) { Log.Err("DebugPause", e); }
        }

        private static TMP_Text _sub, _actT, _objT, _cfV;
        private static RectTransform _fill;
        private static float _nextRefresh, _applyAt = -1f;

        private static void Apply(Il2CppScheduleOne.UI.PauseMenu pm)
        {
            var container = pm.Container;
            var menu = container?.Find("Menu");
            var bank = menu?.Find("Bank");
            var panel = bank?.Find("Panel");
            var ver = container.Find("Version")?.GetComponent<TMP_Text>();
            if (ver != null) ver.color = UiTheme.Muted;
            if (menu == null || bank == null || panel == null) { Log.Warn("pause: layout not found"); return; }
            if (menu.Find("HU_Brand") != null) return;
            UiTheme.InitFonts(null);

            var shade = container.Find("Shade")?.GetComponent<Image>(); if (shade != null) shade.color = UiTheme.Bg.A(0.55f);
            var sg = container.Find("Shade/Image")?.GetComponent<Image>(); if (sg != null) sg.color = sg.color.A(0.3f);

            var brand = UiTheme.NewRect("HU_Brand", menu); UiTheme.Stretch(brand); brand.SetAsFirstSibling();
            UiTheme.MakeVignette(brand, 0);
            var grad = UiTheme.Img(brand, "HU_Gradient", UiTheme.Bg, 0, 0, 760f, 1080f, UiTheme.GradientLeftToRight());
            var gr = grad.rectTransform; gr.anchorMin = new Vector2(0, 0); gr.anchorMax = new Vector2(0, 1); gr.pivot = new Vector2(0, 0.5f);
            gr.anchoredPosition = Vector2.zero; gr.sizeDelta = new Vector2(760f, 0f); gr.SetSiblingIndex(0);
            UiTheme.Txt(brand, "HU_Title", "PAUSED", UiTheme.Role.Title, 104f, MainMenuRedesign.Left, 70f, 800f, 120f);
            _sub = UiTheme.Txt(brand, "HU_Sub", "", UiTheme.Role.Caption, 22f, MainMenuRedesign.Left + 4f, 196f, 700f, 30f);
            UiTheme.Img(brand, "HU_Rule", UiTheme.Red, MainMenuRedesign.Left + 4f, 242f, 420f, 2f);
            foreach (var n in new[] { "Text", "Image", "Deprecated" }) { var t = bank.Find(n); if (t != null) t.gameObject.SetActive(false); }
            var cartel = menu.Find("Cartel Name"); if (cartel != null) cartel.gameObject.SetActive(false);

            var bankRt = bank.GetComponent<RectTransform>();
            bankRt.anchorMin = new Vector2(0, 1); bankRt.anchorMax = new Vector2(0, 1); bankRt.pivot = new Vector2(0, 1);
            bankRt.anchoredPosition = new Vector2(MainMenuRedesign.Left, -280f); bankRt.sizeDelta = new Vector2(MainMenuRedesign.ColW, 0f);
            var vlg = panel.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = MainMenuRedesign.Gap; vlg.childAlignment = TextAnchor.UpperLeft;
                vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
                vlg.padding = new RectOffset();
            }
            int styled = 0;
            for (int i = 0; i < panel.childCount; i++)
            {
                var b = panel.GetChild(i).GetComponent<Button>();
                if (b == null || !b.gameObject.activeSelf) continue;
                MainMenuRedesign.StyleButton(b, null); styled++;
            }
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(0, 1); prt.pivot = new Vector2(0, 1);
            prt.anchoredPosition = Vector2.zero; prt.sizeDelta = new Vector2(MainMenuRedesign.ColW, styled * (MainMenuRedesign.RowH + MainMenuRedesign.Gap));

            // OBJECTIVE panel (right)
            var op = UiTheme.MakePanel(menu, "HU_Objective", 1150f, 170f, 690f, 262f);
            var tagT = UiTheme.Txt(op, "TagText", "OBJECTIVE", UiTheme.Role.Tag, 16f, 0, 0, 200f, 28f, TextAlignmentOptions.Midline);
            float tw = Mathf.Max(48f, UiTheme.TextWidth(tagT) + 22f);
            var tagBg = UiTheme.Img(op, "Tag", UiTheme.Amber, 28f, 24f, tw, 28f);
            tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, tw, 28f);
            _actT = UiTheme.Txt(op, "Act", "", UiTheme.Role.Heading, 36f, 28f + tw + 14f, 18f, 500f, 44f, TextAlignmentOptions.MidlineLeft);
            _objT = UiTheme.Txt(op, "Obj", "", UiTheme.Role.Body, 26f, 28f, 78f, 634f, 74f);
            _objT.enableWordWrapping = true;
            UiTheme.Txt(op, "CFk", "Case file", UiTheme.Role.Caption, 18f, 28f, 170f, 300f, 26f);
            _cfV = UiTheme.Txt(op, "CFv", "", UiTheme.Role.Muted, 22f, 28f + 150f, 166f, 300f, 30f);
            UiTheme.Img(op, "MeterEdge", UiTheme.Edge, 28f, 206f, 634f, 14f);
            UiTheme.Img(op, "MeterBg", UiTheme.Bg, 29f, 207f, 632f, 12f);
            var fill = UiTheme.Img(op, "MeterFill", UiTheme.Red2, 29f, 207f, 10f, 12f, UiTheme.GradientLeftToRight());
            _fill = fill.rectTransform;
            foreach (var m in new[] { 25, 50, 75 }) UiTheme.Img(op, "Mark" + m, UiTheme.Muted, 28f + 634f * m / 100f, 202f, 1f, 22f);

            SubScreens.StyleAll(container);
            var setBtn = ModSettingsApp.MakeBtn(menu, "HU_ModSetBtn", "MOD SETTINGS", UiTheme.H("202329"), UiTheme.Red, MainMenuRedesign.Left, 280f + styled * (MainMenuRedesign.RowH + MainMenuRedesign.Gap) + 12f, MainMenuRedesign.ColW, MainMenuRedesign.RowH - 6f, () => ModSettingsOverlay.Toggle(container));
            var stxt = setBtn.GetComponentInChildren<TMP_Text>();
            if (stxt != null) { stxt.fontSize = 20f; stxt.characterSpacing = 2.5f; stxt.color = UiTheme.Paper; }
            Refresh(pm);
            _applied = true;
            Log.Msg($"pause menu restyled: {styled} buttons");
        }

        private static void Refresh(Il2CppScheduleOne.UI.PauseMenu pm)
        {
            if (_sub == null) return;
            string save = pm.CartelNameLabel != null ? pm.CartelNameLabel.text : "";
            string time = "";
            try { time = $"day {S1API.GameTime.TimeManager.ElapsedDays + 1} \u00B7 {S1API.GameTime.TimeManager.GetFormatted12HourTime()}"; } catch { }
            _sub.text = (save + (time.Length > 0 ? " \u00B7 " + time : "")).ToUpperInvariant();
            _actT.text = StoryObjective.ActLine();
            _objT.text = StoryObjective.CurrentObjective;
            int cf = StoryState.CaseFile;
            _cfV.text = $"{cf} / 100";
            _fill.sizeDelta = new Vector2(Mathf.Max(2f, 632f * Mathf.Clamp01(cf / 100f)), 12f);
        }

        internal static void Tick()
        {
            try
            {
                if (Core.WorldLoaded)
                {
                    var pm0 = Il2CppScheduleOne.UI.PauseMenu.Instance;
                    if (!_applied && pm0 != null)
                    {
                        if (_applyAt < 0) _applyAt = Time.realtimeSinceStartup + 2f;
                        else if (Time.realtimeSinceStartup >= _applyAt) { _applyAt = Time.realtimeSinceStartup + 5f; Apply(pm0); }
                    }
                    if (_applied && pm0 != null && !pm0.IsPaused) ModSettingsOverlay.Hide();
                    if (_applied && pm0 != null && pm0.IsPaused && Time.realtimeSinceStartup >= _nextRefresh) { _nextRefresh = Time.realtimeSinceStartup + 0.5f; Refresh(pm0); }
                }
                else { _applied = false; _applyAt = -1f; _sub = null; }
                if (_dumpAt >= 0 && Time.realtimeSinceStartup >= _dumpAt)
                {
                    _dumpAt = -1f;
                    var pm = Il2CppScheduleOne.UI.PauseMenu.Instance;
                    if (pm != null && File.Exists(Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "pause_dump.txt.flag")))
                    {
                        UiDump.RunSub(pm.Canvas.transform, 10, "pause_dump.txt");
                        foreach (var s in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.UI.MainMenu.SettingsScreen>())
                            UiDump.RunSub(s.transform.parent != null ? s.transform.parent : s.transform, 3, "pause_dump_settings_parent.txt");
                    }
                }
            }
            catch (Exception e) { Log.Err("PauseStyle.Tick", e); }
        }
    }
}
