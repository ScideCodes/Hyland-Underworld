using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Il2CppTMPro;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>The last played save's mod progress, read straight from the save folder (read-only).</summary>
    internal class StoryInfo
    {
        internal static readonly string[] ActTitles = { "Fresh Blood", "The Rat", "Outsiders", "Task Force", "War", "Endgame" };
        internal string SaveName; internal int Slot, Act, CaseFile, RatMode, A2Beat, A2Clues; internal bool A2Done; internal string Ending; internal bool Vince, ChosenHandler; internal string RatId;

        internal string ActTitle => Act <= 0 ? "Not started" : $"Act {Math.Min(Act, 6)} · {ActTitles[Math.Min(Act, 6) - 1]}";
        internal string Hint => Act <= 0 ? null : $"ACT {Math.Min(Act, 6)} · {ActTitles[Math.Min(Act, 6) - 1].ToUpperInvariant()}";

        internal static StoryInfo Load()
        {
            var save = Il2CppScheduleOne.Persistence.LoadManager.LastPlayedGame;
            var si = LoadFromDir(save?.SavePath);
            if (si != null) { si.SaveName = save.OrganisationName; si.Slot = save.SaveSlotNumber; }
            return si;
        }

        /// <summary>Mod state for any save folder (null when it has none).</summary>
        internal static StoryInfo LoadFromDir(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                string f = Path.Combine(path, "Modded", "Saveables", "StoryState", "HylandUnderworld_State.json");
                if (!File.Exists(f)) return null;
                using var doc = JsonDocument.Parse(File.ReadAllText(f));
                var r = doc.RootElement;
                bool Flag(string k) => r.TryGetProperty("Flags", out var fl) && fl.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
                int Int(string k) => r.TryGetProperty("Ints", out var il) && il.TryGetProperty(k, out var v) ? v.GetInt32() : 0;
                string Str(string k) => r.TryGetProperty("Strings", out var sl) && sl.TryGetProperty(k, out var v) ? v.GetString() : null;
                return new StoryInfo
                {
                    Act = r.TryGetProperty("Act", out var a) ? a.GetInt32() : 0,
                    CaseFile = r.TryGetProperty("CaseFile", out var c) ? c.GetInt32() : 0,
                    ChosenHandler = Flag("Act1Done"), Vince = Flag("WorkingWithVince"), RatMode = Int("A2_Mode"), RatId = Str("A2_Rat"), Ending = Str("Ending"), A2Beat = Int("A2_Beat"), A2Clues = Int("A2_Clues"), A2Done = Flag("A2_Done"),
                };
            }
            catch (Exception e) { Log.Err("StoryInfo.Load", e); return null; }
        }
    }

    /// <summary>Menu lifecycle (apply the redesign ~1s after the Menu scene starts, retry until ready), debug auto-open, and the CASE FILE panel.</summary>
    internal static class MainMenu
    {
        private static float _applyAt = -1f, _openAt = -1f;
        private static int _tries;
        private static GameObject _panel;
        private static string _openWhat;

        private static string UserDir => Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld");

        internal static void OnSceneInitialized(string sceneName)
        {
            if (sceneName != "Menu") return;
            _panel = null; _tries = 0;
            UiTheme.ClearFx();
            _applyAt = Time.realtimeSinceStartup + 1f;
            try
            {
                var f = Path.Combine(UserDir, "menu_open_panel.txt");
                _openWhat = File.Exists(f) ? File.ReadAllText(f).Trim().ToLowerInvariant() : null;
                if (!string.IsNullOrEmpty(_openWhat) && _openWhat != "none") _openAt = Time.realtimeSinceStartup + 4f; // 3s after the 1s apply
            }
            catch (Exception e) { Log.Err("menu_open_panel", e); }
        }

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            UiTheme.Tick(); SubScreens.Tick();
            if (_applyAt >= 0 && now >= _applyAt)
            {
                _applyAt = -1f;
                bool ok = false;
                try
                {
                    if (!_dumped && File.Exists(Path.Combine(UserDir, "menu_dump.txt.flag"))) { _dumped = true; UiDump.Run("MainMenu"); }
                    ok = MainMenuRedesign.Apply();
                    if (ok && File.Exists(Path.Combine(UserDir, "menu_dump_settings.flag")))
                    {
                        var st = UnityEngine.Object.FindObjectsOfType<Button>().FirstOrDefault(x => x.name == "Settings")?.transform.root.Find("Settings");
                        if (st != null) UiDump.RunSub(st, 16, "menu_dump_settings.txt");
                    }
                }
                catch (Exception e) { Log.Err("MainMenuRedesign.Apply", e); ok = true; }
                if (!ok && ++_tries < 10) _applyAt = now + 1f;
            }
            if (_openAt >= 0 && now >= _openAt) { _openAt = -1f; try { DebugOpen(_openWhat); } catch (Exception e) { Log.Err("DebugOpen", e); } }
            if (_panel != null && _panel.activeSelf)
            {
                try { if (Input.GetKeyDown(KeyCode.Escape)) ClosePanel(); } catch { }
            }
        }
        private static bool _dumped;

        internal static void DebugOpen(string what)
        {
            Log.Msg($"debug open '{what}'");
            if (what == "story") { OpenPanel(); return; }
            string btn = what == "continue" ? "Continue" : what == "newgame" ? "NewGame" : what == "settings" ? "Settings" : what == "credits" ? "Credits" : null;
            if (btn != null)
            {
                var b = UnityEngine.Resources.FindObjectsOfTypeAll<Button>().FirstOrDefault(x => x.gameObject.scene.IsValid() && x.name == btn && x.transform.parent?.name == "Panel");
                if (b != null) { b.onClick.Invoke(); return; }
            }
            if (what == "quit")
            {
                // Never press the real Quit button (it exits the game): open the confirm screen directly if it exists.
                var s = UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.UI.MainMenu.ConfirmExitScreen>().FirstOrDefault();
                if (s != null) { s.Open(); return; }
            }
            Log.Warn($"debug open: nothing to open for '{what}'");
        }

        // ---------------- CASE FILE panel ----------------

        internal static void OpenPanel()
        {
            // Rebuilt on every open so it always reflects the last played save.
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            _panel = null;
            BuildPanel();
            if (_panel != null) _panel.SetActive(true);
        }

        internal static void ClosePanel() { if (_panel != null) _panel.SetActive(false); }

        private static void BuildPanel()
        {
            try
            {
                UiTheme.InitFonts(null);
                var info = StoryInfo.Load();
                var root = new GameObject("HU_StoryPanel", new[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() });
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 0f;
                root.AddComponent<GraphicRaycaster>();

                var dim = UiTheme.NewRect("Dim", root.transform); UiTheme.Stretch(dim);
                var di = dim.gameObject.AddComponent<Image>(); di.color = UiTheme.Bg.A(0.82f);

                const float W = 1240f; float Hh = info != null ? 650f : 380f;
                var p = UiTheme.MakePanel(root.transform, "Panel", (1920f - W) / 2f, (1080f - Hh) / 2f, W, Hh);
                float pad = 48f;

                // header: amber tag + title
                string tag = info != null ? $"CASE FILE #{info.Slot:00}" : "CASE FILE";
                var tagText = UiTheme.Txt(p, "TagText", tag, UiTheme.Role.Tag, 22f, 0, 0, 400f, 30f, TextAlignmentOptions.Midline);
                float tagW = Mathf.Max(48f, UiTheme.TextWidth(tagText) + 20f);
                var tagBg = UiTheme.Img(p, "Tag", UiTheme.Amber, pad, 40f, tagW, 32f);
                tagBg.transform.SetAsLastSibling();
                tagText.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagText.rectTransform, 0, 0, tagW, 32f); tagText.alignment = TextAlignmentOptions.Midline;
                UiTheme.Txt(p, "Title", "Hyland Underworld", UiTheme.Role.Title, 52f, pad + tagW + 22f, 30f, 800f, 60f, TextAlignmentOptions.MidlineLeft);
                UiTheme.Img(p, "Rule", UiTheme.Edge, pad, 100f, W - 2 * pad, 1f);

                string summary;
                if (info == null)
                {
                    UiTheme.Txt(p, "Empty", "No story progress yet — start or continue a game.", UiTheme.Role.Body, 30f, pad, 220f, W - 2 * pad, 80f, TextAlignmentOptions.MidlineLeft);
                    summary = "(none)";
                }
                else
                {
                    // subject photo placeholder (right)
                    var photo = UiTheme.Img(p, "Photo", UiTheme.H("23272D"), W - pad - 170f, 124f, 170f, 210f);
                    UiTheme.Img(photo.transform, "Shade", UiTheme.H("0E0F11", 0.45f), 0, 110f, 170f, 100f);
                    UiTheme.Txt(photo.transform, "Lbl", "SUBJECT", UiTheme.Role.Caption, 16f, 10f, 180f, 150f, 22f);

                    string rat = info.RatMode == 1 ? "Paid off" : info.RatMode == 2 ? "Scared" : info.RatMode == 3 ? "Fed fake info" : "Not handled yet";
                    if (!string.IsNullOrEmpty(info.RatId))
                        rat = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(info.RatId.Replace('_', ' ')) + " · " + rat;
                    string[,] rows =
                    {
                        { "Save", info.SaveName ?? "?" },
                        { "Chapter", info.ActTitle + (string.IsNullOrEmpty(info.Ending) ? "" : " · " + info.Ending.ToUpperInvariant()) },
                        { "Handler", info.Vince ? "Vince Marlow (working with him)" : info.ChosenHandler ? "Went solo" : "Undecided" },
                        { "Rat", rat },
                    };
                    float y = 128f;
                    for (int i = 0; i < rows.GetLength(0); i++)
                    {
                        UiTheme.Txt(p, "K" + i, rows[i, 0], UiTheme.Role.Caption, 20f, pad, y + 6f, 200f, 28f);
                        UiTheme.Txt(p, "V" + i, rows[i, 1], UiTheme.Role.Body, 28f, pad + 210f, y, 700f, 40f);
                        y += 52f;
                    }

                    // act progress segments
                    float sy = 366f, gap = 8f, sw = (W - 2 * pad - 5 * gap) / 6f;
                    for (int i = 0; i < 6; i++)
                    {
                        int actNo = i + 1;
                        var c = actNo < info.Act ? UiTheme.Red : actNo == info.Act ? UiTheme.Amber : UiTheme.Edge;
                        UiTheme.Img(p, "Act" + actNo, c, pad + i * (sw + gap), sy, sw, 8f);
                        UiTheme.Txt(p, "ActL" + actNo, StoryInfo.ActTitles[i], UiTheme.Role.Caption, 15f, pad + i * (sw + gap), sy + 14f, sw, 22f);
                    }

                    // case file meter 0-100 with marks at 25/50/75
                    UiTheme.Txt(p, "CFk", "Case file", UiTheme.Role.Caption, 20f, pad, 440f, 300f, 28f);
                    UiTheme.Txt(p, "CFv", $"{info.CaseFile} / 100", UiTheme.Role.Body, 28f, pad + 210f, 434f, 300f, 40f);
                    float mw = W - 2 * pad, my = 488f;
                    UiTheme.Img(p, "MeterEdge", UiTheme.Edge, pad, my, mw, 16f);
                    UiTheme.Img(p, "MeterBg", UiTheme.Bg, pad + 1, my + 1, mw - 2, 14f);
                    UiTheme.Img(p, "MeterFill", UiTheme.Red, pad + 1, my + 1, (mw - 2) * Mathf.Clamp01(info.CaseFile / 100f), 14f, UiTheme.GradientLeftToRight()).color = UiTheme.Red2;
                    foreach (var m in new[] { 25, 50, 75 })
                    {
                        UiTheme.Img(p, "Mark" + m, UiTheme.Muted, pad + mw * m / 100f, my - 6f, 1f, 28f);
                        UiTheme.Txt(p, "MarkL" + m, m.ToString(), UiTheme.Role.Caption, 14f, pad + mw * m / 100f - 12f, my + 24f, 40f, 20f, TextAlignmentOptions.Top);
                    }

                    // stamp
                    bool watch = info.CaseFile >= 25;
                    var stamp = UiTheme.NewRect("Stamp", p); UiTheme.TopLeft(stamp, W - pad - 170f - 70f, 190f, 270f, 58f); // over the photo's middle, clear of the act bar
                    stamp.localRotation = Quaternion.Euler(0, 0, -12f);
                    var sc = watch ? UiTheme.Red : UiTheme.Money;
                    foreach (var (x, yy, w, h) in new[] { (0f, 0f, 270f, 4f), (0f, 54f, 270f, 4f), (0f, 0f, 4f, 58f), (266f, 0f, 4f, 58f) })
                        UiTheme.Img(stamp, "B", sc.A(0.85f), x, yy, w, h);
                    var st = UiTheme.Txt(stamp, "T", watch ? "UNDER WATCH" : "CLEAN", UiTheme.Role.Title, 36f, 0, 0, 270f, 58f, TextAlignmentOptions.Midline);
                    st.color = sc.A(0.85f);
                    summary = $"{info.SaveName} | {info.ActTitle} | case {info.CaseFile}/100 | vince={info.Vince} | rat={rat} | stamp={(watch ? "UNDER WATCH" : "CLEAN")}";
                }
                Log.Msg("story summary: " + summary);

                // close button (outlined)
                float bw = 200f, bh = 52f, bx = pad, by = Hh - 36f - bh;
                var cb = UiTheme.NewRect("Close", p); UiTheme.TopLeft(cb, bx, by, bw, bh);
                var ce = cb.gameObject.AddComponent<Image>(); ce.color = UiTheme.Edge;
                var cf = UiTheme.Img(cb, "Fill", UiTheme.Bg, 1, 1, bw - 2, bh - 2);
                var ct = UiTheme.Txt(cb, "Label", "Close", UiTheme.Role.Button, 28f, 0, 0, bw, bh, TextAlignmentOptions.Midline);
                var btn = cb.gameObject.AddComponent<Button>(); btn.targetGraphic = ce; btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener((UnityAction)(() => ClosePanel()));
                UiTheme.AddHover(cb.gameObject, (ce, UiTheme.Edge, UiTheme.Red, UiTheme.Red2), (ct, UiTheme.Muted, UiTheme.Paper, UiTheme.Paper));
                UiTheme.Txt(p, "EscHint", "ESC to close", UiTheme.Role.Caption, 16f, bx + bw + 20f, by + 14f, 300f, 24f);

                UnityEngine.Object.DontDestroyOnLoad(root);
                _panel = root;
                Log.Msg("story panel built");
            }
            catch (Exception e) { Log.Err("BuildPanel", e); }
        }
    }
}
