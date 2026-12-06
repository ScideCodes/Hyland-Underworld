using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.Quests;

namespace HylandUnderworld
{
    /// <summary>"Case file card" look for THIS MOD's quests on the HUD only (identified by QuestHUDUI.Quest.title == one of our act titles). Vanilla quests are never touched.</summary>
    internal static class QuestHud
    {
        private static float _next;
        private static readonly Dictionary<int, bool> Done = new Dictionary<int, bool>();
        private static readonly HashSet<int> StyledCards = new HashSet<int>(), StyledEntries = new HashSet<int>();
        private static readonly List<Transform> CardTransforms = new List<Transform>();
        private static GameObject _banner; private static CanvasGroup _bannerCg; private static float _bannerUntil;
        internal static void ResetRuntime() { if(_banner!=null) UnityEngine.Object.Destroy(_banner); _banner=null; _bannerCg=null; _bannerUntil=0; _next=0; Done.Clear(); StyledCards.Clear(); StyledEntries.Clear(); CardTransforms.Clear(); }

        private static int ActOf(string title)
        {
            if (string.IsNullOrEmpty(title)) return 0;
            for (int i = 0; i < StoryInfo.ActTitles.Length; i++) if (StoryInfo.ActTitles[i] == title) return i + 1;
            return 0;
        }

        internal static void Tick()
        {
            try
            {
                float now = Time.realtimeSinceStartup;
                if (_banner != null && _banner.activeSelf)
                {
                    float left = _bannerUntil - now;
                    if (left <= 0) _banner.SetActive(false); else _bannerCg.alpha = Mathf.Clamp01(left / 0.7f);
                }
                if (!Core.WorldLoaded) { Done.Clear(); StyledCards.Clear(); StyledEntries.Clear(); CardTransforms.Clear(); _banner = null; return; }
                float idleA = ModSettings.HudIdleAlphaMultiplier(false);
                var panelCol = UiTheme.HudPanel();
                var edgeCol = UiTheme.HudEdge();
                for (int i = CardTransforms.Count - 1; i >= 0; i--)
                {
                    var ct = CardTransforms[i];
                    if (ct == null) { CardTransforms.RemoveAt(i); continue; }
                    var cg = ct.GetComponent<CanvasGroup>(); if (cg != null) cg.alpha = idleA;
                    var bg = ct.Find("HU_Bg")?.GetComponent<Image>(); if (bg != null) bg.color = panelCol;
                    var ol = bg != null ? bg.GetComponent<Outline>() : null; if (ol != null) ol.effectColor = edgeCol;
                }
                if (now < _next) return;
                _next = now + 0.4f;
                var hud = HUD.Instance; if (hud == null) return;
                var quests = hud.canvas.transform.Find("Quests"); if (quests == null) return;
                // wider tracker column: the 300px default wrapped every objective onto two lines
                var qrt = quests.GetComponent<RectTransform>();
                if (qrt != null && qrt.sizeDelta.x < 379f) { float l = qrt.anchoredPosition.x - qrt.sizeDelta.x / 2f; qrt.sizeDelta = new Vector2(380f, qrt.sizeDelta.y); qrt.anchoredPosition = new Vector2(l + 190f, qrt.anchoredPosition.y); }
                for (int i = 0; i < quests.childCount; i++)
                {
                    var card = quests.GetChild(i);
                    var q = card.GetComponent<QuestHUDUI>(); if (q == null || q.Quest == null) continue;
                    string title = q.Quest.title ?? q.Quest.Title;
                    int act = ActOf(title); bool job = Jobs.IsJobTitle(title); if (act == 0 && !job) continue; // vanilla quest: leave alone
                    // a card from an earlier act (left open by an act jump or an old save) must not sit next to the live one
                    bool live = job || act == StoryState.Act; if (card.gameObject.activeSelf != live) card.gameObject.SetActive(live);
                    if (!live) continue;
                    if (StyledCards.Add(card.GetInstanceID())) { CardTransforms.Add(card); StyleCard(card, act); }
                    var ic = card.Find("Title/IconContainer"); if (ic != null && ic.gameObject.activeSelf) ic.gameObject.SetActive(false);
                    UpdateEntries(card);
                }
            }
            catch (Exception e) { Log.Err("QuestHud.Tick", e); }
        }

        private static void Left(Transform parent, Color c, float w)
        {
            var b = UiTheme.Img(parent, "HU_Left", c, 0, 0, w, 0);
            var rt = b.rectTransform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 0.5f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(w, 0);
        }

        private static void StyleCard(Transform card, int act)
        {
            UiTheme.InitFonts(null);
            var shade = card.Find("Shade")?.GetComponent<Image>();
            // the game's Shade doesn't cover the whole card (bar overhung it, red edge lost), so draw our own full-card background
            if (shade != null) shade.enabled = false;
            var bg = UiTheme.NewRect("HU_Bg", card);
            bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UiTheme.Stretch(bg); bg.SetAsFirstSibling();
            var bgi = bg.gameObject.AddComponent<Image>(); bgi.color = UiTheme.HudPanel(); bgi.raycastTarget = false;
            var o = bg.gameObject.AddComponent<Outline>(); o.effectColor = UiTheme.HudEdge(); o.effectDistance = new Vector2(1f, -1f);
            if (card.GetComponent<CanvasGroup>() == null) { var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; }
            Left(bg, UiTheme.Red, 3f);
            var vlg = card.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) { vlg.padding = new RectOffset(18, 16, 12, 14); vlg.spacing = 4f; vlg.childControlHeight = true; vlg.childForceExpandHeight = false; }
            var title = card.Find("Title")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                title.margin = Vector4.zero;
                UiTheme.Style(title, UiTheme.Role.Title, 22f); title.characterSpacing = 2.5f; UiTheme.ApplyHudShadow(title);
                // caption line (layout participant) above the title: amber HU chip + act line
                var cap = UiTheme.NewRect("HU_Caption", card);
                var le = cap.gameObject.AddComponent<LayoutElement>(); le.minHeight = 16f; le.preferredHeight = 16f;
                var chip = UiTheme.NewRect("Chip", cap); chip.anchorMin = chip.anchorMax = new Vector2(0, 0.5f); chip.pivot = new Vector2(0, 0.5f);
                chip.anchoredPosition = Vector2.zero;
                var ci = chip.gameObject.AddComponent<Image>(); ci.color = UiTheme.Amber; ci.raycastTarget = false;
                var chipT = UiTheme.NewRect("T", chip); UiTheme.Stretch(chipT);
                var cht = chipT.gameObject.AddComponent<TextMeshProUGUI>();
                UiTheme.Style(cht, UiTheme.Role.Body, 10f); cht.text = act == 0 ? "SIDE JOB" : "STORY"; cht.color = UiTheme.H("111111"); cht.fontStyle = FontStyles.Bold;
                cht.characterSpacing = 1.5f; cht.alignment = TextAlignmentOptions.Center; cht.raycastTarget = false; cht.enableWordWrapping = false; cht.margin = Vector4.zero;
                float chipW = Mathf.Ceil(UiTheme.TextWidth(cht, cht.text)) + 10f; chip.sizeDelta = new Vector2(chipW, 15f);
                var capRt = UiTheme.NewRect("Cap", cap); capRt.anchorMin = Vector2.zero; capRt.anchorMax = Vector2.one; capRt.offsetMin = new Vector2(chipW + 8f, 0); capRt.offsetMax = Vector2.zero;
                var ct = capRt.gameObject.AddComponent<TextMeshProUGUI>();
                UiTheme.Style(ct, UiTheme.Role.Body, 11f); ct.color = UiTheme.Paper; ct.characterSpacing = 1.5f; ct.raycastTarget = false; ct.enableWordWrapping = false; ct.alignment = TextAlignmentOptions.MidlineLeft;
                ct.fontStyle = FontStyles.Normal; ct.enableAutoSizing = true; ct.fontSizeMax = 12f; ct.fontSizeMin = 8f; ct.overflowMode = TextOverflowModes.Ellipsis; capRt.offsetMax = new Vector2(-6f, 0); /* caption ran past the card edge */ ct.text = act == 0 ? "" : $"ACT {act}";
                UiTheme.ApplyHudShadow(ct);
                cap.SetSiblingIndex(title.transform.GetSiblingIndex());
            }
            Log.Msg($"mod quest HUD card styled: '{title?.text}' act {act}");
        }

        private static void UpdateEntries(Transform card)
        {
            var huBg = card.Find("HU_Bg")?.GetComponent<Image>();
            if (huBg != null) huBg.color = UiTheme.HudPanel();
            var huOl = huBg != null ? huBg.GetComponent<Outline>() : null;
            if (huOl != null) huOl.effectColor = UiTheme.HudEdge();
            var cg = card.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = ModSettings.HudIdleAlphaMultiplier(false);

            for (int i = 0; i < card.childCount; i++)
            {
                var e = card.GetChild(i);
                var eu = e.GetComponent<QuestEntryHUDUI>(); if (eu == null || eu.QuestEntry == null) continue;
                int id = e.GetInstanceID();
                var text = e.Find("Text")?.GetComponent<TMP_Text>();
                bool done = eu.QuestEntry.State == EQuestState.Completed;
                if (StyledEntries.Add(id))
                {
                    var box = UiTheme.NewRect("HU_Box", e);
                    var le = box.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true;
                    box.anchorMin = box.anchorMax = new Vector2(0, 1f); box.pivot = new Vector2(0, 1f); box.sizeDelta = new Vector2(10f, 10f); box.anchoredPosition = new Vector2(0f, -5f); // top-aligned so wrapped entries keep the box on line 1
                    var edge = box.gameObject.AddComponent<Image>(); edge.color = UiTheme.Paper.A(0.75f); edge.raycastTarget = false;
                    var inner = UiTheme.NewRect("In", box); UiTheme.Stretch(inner, 1, 1, 1, 1);
                    var ii = inner.gameObject.AddComponent<Image>(); ii.color = UiTheme.Bg; ii.raycastTarget = false;
                    if (text != null) { text.margin = new Vector4(18f, 0, 0, 0); UiTheme.Style(text, UiTheme.Role.Body, 15f); text.lineSpacing = -4f; text.fontStyle = FontStyles.Normal; UiTheme.ApplyHudShadow(text); }
                    Done[id] = done; // first sight: no banner
                }
                var inn = e.Find("HU_Box/In")?.GetComponent<Image>();
                if (inn != null) inn.color = done ? UiTheme.Red : UiTheme.Bg;
                if (text != null) { text.color = done ? UiTheme.Paper.A(0.72f) : UiTheme.Paper; text.fontStyle = done ? FontStyles.Strikethrough : FontStyles.Normal; SplitHint(text); }
                if (Done.TryGetValue(id, out var was) && !was && done) { ModSettings.PingHudActivity(); ShowBanner(); }
                Done[id] = done;
            }
        }

        /// <summary>"Step (hint)" wrapped mid-hint on the narrow card; show the hint as its own small muted caption line instead.
        /// Re-applied every tick because the game rewrites the entry text when it updates.</summary>
        internal static void SplitHint(TMP_Text t)
        {
            var s = t.text;
            if (string.IsNullOrEmpty(s) || s.Contains("<size") || !s.EndsWith(")")) return;
            int i = s.LastIndexOf(" (", StringComparison.Ordinal); if (i <= 0) return;
            string main = s.Substring(0, i), hint = s.Substring(i + 2, s.Length - i - 3).ToUpperInvariant();
            t.text = $"{main}\n<size=72%><color=#D2CEC4><cspace=0.08em>{hint}</cspace></color></size>";
        }

        internal static void ShowBanner()
        {
            try
            {
                var hud = HUD.Instance; if (hud == null) return;
                ModSettings.PingHudActivity();
                if (_banner == null)
                {
                    var p = UiTheme.MakePanel(hud.canvas.transform, "HU_CaseUpdated", 0f, 0f, 300f, 44f);
                    UiTheme.TopCenter(p, 94f, 300f, 44f);
                    var pEdge = p.GetComponent<Image>(); pEdge.raycastTarget = false; pEdge.color = UiTheme.HudEdge();
                    p.Find("Fill").GetComponent<Image>().color = UiTheme.HudPanel(Mathf.Min(0.90f, ModSettings.HudOpacity + 0.20f));
                    var t = UiTheme.Txt(p, "T", "CASE UPDATED", UiTheme.Role.Title, 23f, 0, 2f, 300f, 42f, TextAlignmentOptions.Midline);
                    t.characterSpacing = 6f; t.color = UiTheme.Paper; UiTheme.ApplyHudShadow(t);
                    _bannerCg = p.gameObject.AddComponent<CanvasGroup>(); _bannerCg.blocksRaycasts = false;
                    _banner = p.gameObject;
                }
                else
                {
                    _banner.GetComponent<Image>().color = UiTheme.HudEdge();
                    _banner.transform.Find("Fill").GetComponent<Image>().color = UiTheme.HudPanel(Mathf.Min(0.90f, ModSettings.HudOpacity + 0.20f));
                }
                _banner.SetActive(true); _bannerCg.alpha = 1f; _bannerUntil = Time.realtimeSinceStartup + 2f;
                Log.Msg("CASE UPDATED banner");
            }
            catch (Exception e) { Log.Err("ShowBanner", e); }
        }
    }

    /// <summary>The game rewrites the entry text on every update; split the hint in the same frame so "(0/12)" never jumps between lines.</summary>
    [HarmonyLib.HarmonyPatch(typeof(Il2CppScheduleOne.UI.QuestEntryHUDUI), nameof(Il2CppScheduleOne.UI.QuestEntryHUDUI.UpdateUI))]
    internal static class QuestEntrySplitPatch
    {
        private static void Postfix(Il2CppScheduleOne.UI.QuestEntryHUDUI __instance)
        {
            try { if (__instance?.MainLabel != null) QuestHud.SplitHint(__instance.MainLabel); } catch { }
        }
    }
}
