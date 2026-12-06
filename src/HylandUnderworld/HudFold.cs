using System;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppScheduleOne.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// F8 folds the HUD text (quest cards + Case File widget) away for players who don't want it over the view.
    /// A small arrow tab stays at the quest column: "◂ F8" when open, "▸ F8 · CASE n" when folded. Choice is remembered.
    /// </summary>
    internal static class HudFold
    {
        internal const KeyCode Key = KeyCode.F8;
        internal static bool Folded { get; private set; } = PlayerPrefs.GetInt("HU_HudFolded", 0) == 1;

        private static RectTransform _tab;
        private static TMP_Text _tabText;
        private static Image _tabArrowBg;
        private static Outline _tabOutline;
        private static CanvasGroup _tabCg;
        private static readonly Vector3[] Corners = new Vector3[4];
        private static Vector3 _topLeft, _topRight; private static bool _haveCorners;
        private static RectTransform _dockBg; // story card background: open-state hint lives inside it
        private static float _next; private static int _loggedFor;
        internal static void ResetRuntime() { if(_tab!=null) UnityEngine.Object.Destroy(_tab.gameObject); _tab=null; _tabText=null; _tabCg=null; _tabOutline=null; _tabArrowBg=null; _dockBg=null; _haveCorners=false; _next=0; _loggedFor=0; }

        internal static void Toggle()
        {
            Folded = !Folded;
            PlayerPrefs.SetInt("HU_HudFolded", Folded ? 1 : 0); PlayerPrefs.Save();
            _next = 0f;
            ModSettings.PingHudActivity();
            Log.Msg($"HUD fold: {(Folded ? "folded" : "open")}");
        }

        internal static void Tick()
        {
            try
            {
                if (!Core.WorldLoaded) { _tab = null; _tabCg = null; _tabOutline = null; _haveCorners = false; return; }
                if (Input.GetKeyDown(Key) && !InTextField()) Toggle();
                if (_tabCg != null) _tabCg.alpha = ModSettings.HudIdleAlphaMultiplier(false);
                if (_tabArrowBg != null) _tabArrowBg.color = UiTheme.HudPanel();
                if (_tabOutline != null) _tabOutline.effectColor = UiTheme.HudEdge();
                float now = Time.realtimeSinceStartup;
                if (now < _next) return;
                _next = now + 0.25f;
                var hud = HUD.Instance; if (hud == null) return;
                var quests = hud.canvas.transform.Find("Quests")?.GetComponent<RectTransform>(); if (quests == null) return;

                // remember where the first card sits while visible (the Quests container itself reports zero-size corners)
                if (quests.localScale.x > 0.5f)
                    for (int i = 0; i < quests.childCount; i++)
                    {
                        var c = quests.GetChild(i);
                        if (!c.gameObject.activeSelf || c.GetComponent<QuestHUDUI>() == null) continue;
                        c.GetComponent<RectTransform>().GetWorldCorners(Corners);
                        if (Corners[2].x - Corners[1].x > 10f) { _topLeft = Corners[1]; _topRight = Corners[2]; _topRight.y = Corners[1].y; _haveCorners = true; }
                        break;
                    }
                // dock: top-right corner of the mod story card (the card with our HU_Bg panel)
                _dockBg = null;
                if (quests.localScale.x > 0.5f)
                    for (int i = 0; i < quests.childCount; i++)
                    {
                        var c = quests.GetChild(i);
                        if (!c.gameObject.activeSelf) continue;
                        _dockBg = c.Find("HU_Bg")?.TryCast<RectTransform>();
                        if (_dockBg != null) break;
                    }
                if (!_haveCorners) { _topLeft = new Vector3(10f, Screen.height * (1f - 290f / 1080f), 0f); _topRight = _topLeft + new Vector3(Screen.width * 360f / 1920f, 0f, 0f); }
                bool hudOn = ModSettings.HudWidgetsEnabled;
                var want = (Folded || !hudOn) ? Vector3.zero : Vector3.one;
                if (quests.localScale != want) quests.localScale = want;

                bool anyCard = false;
                for (int i = 0; i < quests.childCount; i++) if (quests.GetChild(i).gameObject.activeSelf && quests.GetChild(i).GetComponent<QuestHUDUI>() != null) { anyCard = true; break; }
                bool phone = Il2CppScheduleOne.UI.Phone.Phone.Instance != null && Il2CppScheduleOne.UI.Phone.Phone.Instance.IsOpen;
                bool paused = PauseMenu.Instance != null && PauseMenu.Instance.IsPaused;
                bool show = hudOn && StoryState.Act >= 1 && !phone && !paused && (anyCard || Folded);

                if (_tab == null) Build(hud);
                if (_tab.gameObject.activeSelf != show) { _tab.gameObject.SetActive(show); Log.Msg($"HUD fold tab show={show} (cards={anyCard} folded={Folded} act={StoryState.Act})"); }
                if (!show) return;
                if (Folded)
                {
                    _tabText.text = $"<color=#E8B923><noparse>>></noparse></color>  F8  <color=#8C8A84>|</color>  CASE {StoryState.CaseFile}";
                    _tab.sizeDelta = new Vector2(Mathf.Ceil(_tabText.preferredWidth) + 24f, 26f);
                    if (_tab.parent != hud.canvas.transform) _tab.SetParent(hud.canvas.transform, false);
                    _tab.anchorMin = _tab.anchorMax = new Vector2(0f, 1f);
                    SetBoxed(true); _tab.pivot = new Vector2(0f, 1f);
                    _tab.position = new Vector3(_topLeft.x, _topLeft.y, _topLeft.z);
                }
                else
                {
                    // open: a quiet key hint inside the story card header (no floating box)
                    _tabText.text = "<color=#E8B923>F8</color>  <color=#8C8A84>HIDE</color>";
                    _tab.sizeDelta = new Vector2(Mathf.Ceil(_tabText.preferredWidth) + 4f, 20f);
                    SetBoxed(false);
                    if (_dockBg != null)
                    {
                        if (_tab.parent != _dockBg) _tab.SetParent(_dockBg, false);
                        _tab.anchorMin = _tab.anchorMax = new Vector2(1f, 1f); _tab.pivot = new Vector2(1f, 1f);
                        _tab.anchoredPosition = new Vector2(-12f, -10f);
                    }
                    else
                    {
                        if (_tab.parent != hud.canvas.transform) _tab.SetParent(hud.canvas.transform, false);
                        _tab.anchorMin = _tab.anchorMax = new Vector2(0f, 1f); _tab.pivot = new Vector2(0f, 1f); _tab.position = _topRight; _tab.anchoredPosition += new Vector2(4f, 0f);
                    }
                }
                if (_loggedFor != (Folded ? 1 : 2)) { _loggedFor = Folded ? 1 : 2; Log.Msg($"HUD fold tab at {_tab.anchoredPosition} size {_tab.sizeDelta} quests TL {_topLeft} canvas {hud.canvas.renderMode} active={_tab.gameObject.activeInHierarchy}"); }
            }
            catch (Exception e) { Log.Err("HudFold.Tick", e); _next = Time.realtimeSinceStartup + 5f; }
        }

        // folded: a small panel tab at the left edge; open: plain text inside the card
        private static void SetBoxed(bool boxed)
        {
            if (_tabArrowBg != null) _tabArrowBg.enabled = boxed;
            if (_tabOutline != null) _tabOutline.enabled = boxed;
            if (_tabText != null) _tabText.alignment = boxed ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineRight;
        }

        private static bool InTextField()
        {
            try { var es = UnityEngine.EventSystems.EventSystem.current; var go = es != null ? es.currentSelectedGameObject : null; return go != null && go.GetComponent<TMP_InputField>() != null; }
            catch { return false; }
        }

        private static void Build(HUD hud)
        {
            UiTheme.InitFonts(null);
            var t = UiTheme.NewRect("HU_FoldTab", hud.canvas.transform);
            t.anchorMin = t.anchorMax = new Vector2(0, 1); t.pivot = new Vector2(0, 1);
            _tabArrowBg = t.gameObject.AddComponent<Image>(); _tabArrowBg.color = UiTheme.HudPanel(); _tabArrowBg.raycastTarget = false;
            _tabOutline = t.gameObject.AddComponent<Outline>(); _tabOutline.effectColor = UiTheme.HudEdge(); _tabOutline.effectDistance = new Vector2(1f, -1f);
            _tabCg = t.gameObject.AddComponent<CanvasGroup>(); _tabCg.blocksRaycasts = false;
            var tr = UiTheme.NewRect("T", t); UiTheme.Stretch(tr);
            _tabText = tr.gameObject.AddComponent<TextMeshProUGUI>();
            UiTheme.Style(_tabText, UiTheme.Role.Body, 12f);
            _tabText.characterSpacing = 1.5f; _tabText.color = UiTheme.Paper; _tabText.alignment = TextAlignmentOptions.Center;
            _tabText.enableWordWrapping = false; _tabText.raycastTarget = false; _tabText.richText = true;
            UiTheme.ApplyHudShadow(_tabText);
            _tab = t;
            Log.Msg($"HUD fold tab built (folded={Folded})");
        }
    }
}
