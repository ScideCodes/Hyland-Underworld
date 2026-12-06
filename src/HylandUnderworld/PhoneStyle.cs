using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.Messages;

namespace HylandUnderworld
{
    /// <summary>Dark phone theme, message bubbles, response buttons and notification toasts. Phone UI is built lazily by the game, so new objects are picked up by periodic scans.</summary>
    internal static class PhoneStyle
    {
        private static readonly HashSet<int> Seen = new HashSet<int>();
        private static readonly HashSet<int> BarDone = new HashSet<int>();
        private static float _next;
        private static bool _themed, _prefabDone;
        private static readonly List<(float at, Action act)> Scheduled = new List<(float, Action)>();

        internal static void Schedule(float delay, Action a) => Scheduled.Add((Time.realtimeSinceStartup + delay, a));

        internal static void ResetRuntime()
        {
            Scheduled.Clear(); Seen.Clear(); BarDone.Clear(); CounterDone.Clear(); _vinceEntry = null;
            _themed = _prefabDone = false; _next = _nextSearch = 0f;
        }

        private static float Lum(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        internal static void LateTick()
        {
            if(!Core.WorldLoaded) return;
            var map=Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance;
            if(Phone.Instance?.IsOpen==true && map!=null && map.gameObject.activeInHierarchy && map.LabelGroup!=null)
                map.LabelGroup.alpha=Mathf.Max(.85f,map.LabelGroup.alpha);
        }

        internal static void Tick()
        {
            try
            {
                float now = Time.realtimeSinceStartup;
                for (int i = Scheduled.Count - 1; i >= 0; i--)
                    if (now >= Scheduled[i].at) { var a = Scheduled[i].act; Scheduled.RemoveAt(i); try { a(); } catch (Exception e) { Log.Err("scheduled", e); } }
                if (!Core.WorldLoaded) { _vinceEntry = null; _themed = false; _prefabDone = false; Seen.Clear(); BarDone.Clear(); return; }
                // every frame while open: a new customer text re-sorts the list and Vince must not drop off the top even briefly
                if (Phone.Instance != null && Phone.Instance.IsOpen) PinVince();
                Notifications();
                if (now < _next) return;
                var phone = Phone.Instance;
                if (phone == null) return;
                bool open = phone.IsOpen;
                _next = now + (open ? 0.6f : 2.5f);
                if (!_themed || open)
                {
                    var n = 0;
                    if (HomeScreen.Instance != null) n += ThemeTree(HomeScreen.Instance.transform);
                    if (AppsCanvas.Instance != null) n += ThemeTree(AppsCanvas.Instance.transform);
                    if (!_themed) Log.Msg($"phone themed: {n} elements");
                    _themed = true;
                }
                if (open) { Bubbles(); StyleCounteroffers(); CaseFileApp.Inst?.Refresh(); PinVince(); }
            }
            catch (Exception e) { Log.Err("PhoneStyle.Tick", e); }
        }

        private static Transform _vinceEntry;
        private static float _nextSearch;

        /// <summary>Story contact: pinned to the top of Messages, no customer "C" tag, no delete (X) so the story thread can't be hidden.</summary>
        private static void PinVince()
        {
            if (_vinceEntry == null)
            {
                if (AppsCanvas.Instance == null || Time.realtimeSinceStartup < _nextSearch) return;
                _nextSearch = Time.realtimeSinceStartup + 1f; // full-tree search is costly; not every frame
                foreach (var t in AppsCanvas.Instance.GetComponentsInChildren<Transform>(true))
                    if (t.name == "ConversationEntry_Vince Marlow") { _vinceEntry = t; break; }
                if (_vinceEntry == null) return;
            }
            foreach (var n in new[] { "Category", "Hide" }) { var c = _vinceEntry.Find(n); if (c != null && c.gameObject.activeSelf) c.gameObject.SetActive(false); }
            if (_vinceEntry.GetSiblingIndex() != 0) _vinceEntry.SetAsFirstSibling();
        }

        private static bool OwnUi(Transform t) { for (; t != null; t = t.parent) if (t.name.StartsWith("HU_")) return true; return false; }

        private static readonly HashSet<int> CounterDone = new HashSet<int>();

        private static (bool found, Color col, float lum) EffectiveBg(Transform leaf, Transform stop)
        {
            for (var p = leaf.parent; p != null; p = p.parent)
            {
                var im = p.GetComponent<Image>();
                var mk = p.GetComponent<Mask>();
                if (im != null && im.enabled && im.gameObject.activeInHierarchy && im.color.a > 0.35f && (mk == null || (mk.showMaskGraphic && im.name != "Mask")))
                    return (true, im.color, Lum(im.color));
                if (p == stop) break;
            }
            return (false, UiTheme.Bg, Lum(UiTheme.Bg));
        }

        private static int ThemeTree(Transform root)
        {
            int n = 0;
            foreach (var im in root.GetComponentsInChildren<Image>(true))
            {
                if (im == null || !Seen.Add(im.GetInstanceID())) continue;
                var mk = im.GetComponent<Mask>();
                if (mk != null && (!mk.showMaskGraphic || im.name == "Mask")) continue;
                if (OwnUi(im.transform)) continue; // our own apps are styled already; blank icon slots would get painted panel-dark
                // Map tiles are artwork, not neutral panels. Tinting them destroys the road/building contrast.
                if (Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance != null && im.transform.IsChildOf(Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance.transform)) continue;
                var spr = im.sprite != null ? im.sprite.name : "";
                var c = im.color; var rt = im.rectTransform;
                if (im.name == "Notifications" && im.transform.parent.name.StartsWith("AppIcon")) { im.color = UiTheme.Red; n++; continue; }
                if (spr == "Guilloche") { im.color = UiTheme.H("1b1d21"); n++; continue; }
                string nm = im.name;
                string pnm = im.transform.parent != null ? im.transform.parent.name : "";
                bool isIcon = nm == "Icon" || nm == "Avatar" || nm == "Picture" || nm == "Image" || nm == "Checkmark" || nm == "Star" || nm == "Online" ||
                              pnm == "Mask" || pnm == "AppIcon" || pnm == "IconContainer" || nm == "Gradient";
                if (isIcon) continue;
                float sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                bool neutralLight = Lum(c) > 0.70f && sat < 0.14f && c.a > 0.45f;
                bool flat = spr == "" || spr == "Rectangle_RoundedEdges" || spr == "Rectangle_RoundedEdges_Top" || spr == "Background" || spr == "Rectangle" || spr == "Rectangle_RoundedEdges_Bottom" ||
                            spr.Contains("Rounded") || spr.Contains("Panel") || spr.Contains("Card") || spr.Contains("Square") || spr.Contains("Input");
                if (im.name == "Background" && rt.rect.width >= 380f && c.a > 0.5f) { im.color = UiTheme.Bg; n++; }
                else if ((flat || neutralLight) && c.a > 0.65f && Lum(c) > 0.50f) { im.color = UiTheme.Panel.A(c.a >= 0.9f ? 1f : c.a); n++; }
            }
            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                if (t == null) continue;
                if (Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance != null && t.transform.IsChildOf(Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance.transform)) { t.color = UiTheme.Paper; continue; }
                var (_, bgCol, bgLum) = EffectiveBg(t.transform, root);
                if (OwnUi(t.transform)) { if (bgLum >= 0.45f) t.color = UiTheme.H("111111"); continue; }
                if (bgLum >= 0.45f)
                {
                    if (Lum(t.color) > 0.45f || UiTheme.Contrast(t.color, bgCol) < 3.2f) { t.color = UiTheme.H("111111"); n++; }
                }
                else
                {
                    if (t.transform.parent != null && t.transform.parent.name == "InfoBar") t.color = UiTheme.Paper.A(0.75f);
                    else if (Lum(t.color) < 0.40f || t.name == "Label" || UiTheme.Contrast(t.color, bgCol) < 3.5f) t.color = UiTheme.Paper;
                    n++;
                }
            }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t == null) continue;
                if (Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance != null && t.transform.IsChildOf(Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance.transform)) { t.color = UiTheme.Paper; continue; }
                var (_, bgCol, bgLum) = EffectiveBg(t.transform, root);
                if (OwnUi(t.transform)) { if (bgLum >= 0.45f) t.color = UiTheme.H("111111"); continue; }
                if (bgLum >= 0.45f)
                {
                    if (Lum(t.color) > 0.45f || UiTheme.Contrast(t.color, bgCol) < 3.2f) { t.color = UiTheme.H("111111"); n++; }
                }
                else if (Lum(t.color) < 0.40f || UiTheme.Contrast(t.color, bgCol) < 3.5f)
                {
                    t.color = UiTheme.Paper; n++;
                }
            }
            return n;
        }

        private static void StyleCounteroffers()
        {
            foreach (var ci in UnityEngine.Object.FindObjectsOfType<CounterofferInterface>())
            {
                if (ci == null || !ci.gameObject.activeInHierarchy) continue;
                int id = ci.GetInstanceID();
                if (!CounterDone.Add(id)) continue;
                UiControls.StyleAll(ci.transform);
                foreach (var inp in ci.GetComponentsInChildren<InputField>(true))
                {
                    if (inp == null) continue;
                    var img = inp.GetComponent<Image>();
                    if (img != null) { img.sprite = null; img.color = UiTheme.Bg; var ol = img.GetComponent<Outline>() ?? img.gameObject.AddComponent<Outline>(); ol.effectColor = UiTheme.Edge; ol.effectDistance = new Vector2(1f, -1f); }
                    if (inp.textComponent != null) inp.textComponent.color = UiTheme.Paper;
                    if (inp.placeholder != null) inp.placeholder.color = UiTheme.Muted;
                }
                foreach (var im in ci.GetComponentsInChildren<Image>(true))
                {
                    if (im == null) continue;
                    var mk = im.GetComponent<Mask>();
                    if (mk != null && (!mk.showMaskGraphic || im.name == "Mask")) continue;
                    if (im.name == "Shade" || im.transform.parent?.name == "Mask") continue;
                    string imName = im.name ?? "", parName = im.transform.parent?.name ?? "", sprName = im.sprite != null ? (im.sprite.name ?? "") : "";
                    bool isProduct = imName.IndexOf("Product", StringComparison.OrdinalIgnoreCase) >= 0 || parName.IndexOf("Product", StringComparison.OrdinalIgnoreCase) >= 0 || imName == "Avatar" || imName == "Picture";
                    if (isProduct) continue;
                    bool isCloseGlyph = !string.IsNullOrEmpty(sprName) && (
                        (imName.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 && im.GetComponent<Button>() == null)
                        || (parName.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 && im.GetComponent<Button>() == null)
                        || sprName.IndexOf("Cross", StringComparison.OrdinalIgnoreCase) >= 0
                        || sprName.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0
                        || (imName == "Icon" && parName.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0));
                    if (isCloseGlyph)
                    {
                        im.color = UiTheme.Paper;
                        Log.Msg($"CounterofferInterface icon lightened: {parName}/{imName} spr='{sprName}'");
                        continue;
                    }
                    if (im.name == "Icon") continue;
                    if (Lum(im.color) > 0.45f && im.color.a > 0.45f) im.color = UiTheme.Panel.A(1f);
                }
                foreach (var t in ci.GetComponentsInChildren<TMP_Text>(true))
                    if (t != null && (Lum(t.color) < 0.45f || UiTheme.Contrast(t.color, UiTheme.Panel) < 3.5f)) t.color = UiTheme.Paper;
                foreach (var t in ci.GetComponentsInChildren<Text>(true))
                    if (t != null && (Lum(t.color) < 0.45f || UiTheme.Contrast(t.color, UiTheme.Panel) < 3.5f)) t.color = UiTheme.Paper;
                Log.Msg($"CounterofferInterface styled ({ci.name})");
            }
        }

        private static void Bar(Graphic g, bool left, Color c)
        {
            if (!BarDone.Add(g.GetInstanceID())) return;
            var b = UiTheme.Img(g.transform, "HU_Bar", c, 0, 0, 3f, 0);
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(left ? 0 : 1, 0); rt.anchorMax = new Vector2(left ? 0 : 1, 1); rt.pivot = new Vector2(left ? 0 : 1, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(3f, 0);
        }

        private static void Bubbles()
        {
            foreach (var mb in UnityEngine.Object.FindObjectsOfType<MessageBubble>())
            {
                if (mb == null || mb.bubble == null) continue;
                try
                {
                    MessageBubble.OtherBubbleColor = new Color32(0x1c, 0x1f, 0x24, 255);
                    MessageBubble.OtherTextColor = new Color32(0xe9, 0xe4, 0xd8, 255);
                    bool sendable = mb.Button != null && mb.Button.interactable && mb.Button.gameObject.activeInHierarchy;
                    bool incoming = mb.alignment.ToString().Contains("Left");
                    var g = mb.bubble;
                    if (sendable)
                    {
                        // reply choices must read as buttons: lighter fill + red outline on every option (they looked like plain text)
                        g.color = UiTheme.H("2a2e35");
                        var o = g.GetComponent<Outline>() ?? g.gameObject.AddComponent<Outline>();
                        o.effectColor = UiTheme.Red.A(0.85f); o.effectDistance = new Vector2(1.5f, -1.5f);
                    }
                    else
                    {
                        g.color = incoming ? UiTheme.H("1c1f24") : UiTheme.Red.A(0.33f);
                        Bar(g, incoming, incoming ? UiTheme.Red : UiTheme.Paper);
                    }
                    if (mb.content != null) mb.content.color = UiTheme.Paper;
                    if (mb.triangle_Left != null) mb.triangle_Left.enabled = false;
                    if (mb.triangle_Right != null) mb.triangle_Right.enabled = false;
                }
                catch (Exception e) { Log.Err("bubble", e); }
            }
        }

        // ---- notification toasts (the game already toasts messages; restyle its prefab + live entries) ----
        // the stock toast is 200x50 and cuts the message after a few words: make it a 380x68 card that shows two lines
        private const float ToastW = 352f, ToastH = 68f, ToastTextX = 62f;
        private static void Box(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        { rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f); rt.offsetMin = oMin; rt.offsetMax = oMax; }

        private static void StyleToast(Transform t)
        {
            var root = t.GetComponent<RectTransform>();
            // the game slides toasts to x=10 with a centre pivot: a left pivot keeps the wider card on screen
            if (root != null) { root.pivot = new Vector2(0f, 0.5f); root.sizeDelta = new Vector2(ToastW, ToastH); }
            var le = t.GetComponent<LayoutElement>();
            if (le != null) { le.minWidth = le.preferredWidth = ToastW; le.minHeight = le.preferredHeight = ToastH; }
            var bg = t.Find("Container/Background")?.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null; bg.color = UiTheme.HudPanel(Mathf.Clamp(ModSettings.HudOpacity + 0.22f, 0.48f, 0.88f));
                Box(bg.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var ol = bg.gameObject.GetComponent<Outline>() ?? bg.gameObject.AddComponent<Outline>(); ol.effectColor = UiTheme.HudEdge(); ol.effectDistance = new Vector2(1f, -1f);
                var bar = bg.transform.Find("HU_Bar")?.GetComponent<Image>() ?? UiTheme.Img(bg.transform, "HU_Bar", UiTheme.Red, 0, 0, 3f, 0);
                bar.color = UiTheme.Red;
                var rt = bar.rectTransform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 0.5f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(3f, 0);
            }
            var icon = t.Find("Container/AppIcon")?.GetComponent<RectTransform>();
            if (icon != null)
            {
                icon.anchoredPosition = new Vector2(32f, 0f); icon.sizeDelta = new Vector2(36f, 36f);
                FixToastIcon(icon);
            }
            var title = t.Find("Container/Title")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                UiTheme.Style(title, UiTheme.Role.Body, 12f); title.characterSpacing = 1.8f; title.color = UiTheme.Paper;
                title.fontStyle = FontStyles.UpperCase | FontStyles.Bold; title.alignment = TextAlignmentOptions.BottomLeft;
                title.enableWordWrapping = false; title.overflowMode = TextOverflowModes.Ellipsis;
                UiTheme.ApplyHudShadow(title);
                Box(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(ToastTextX, -30f), new Vector2(-14f, -10f));
            }
            var sub = t.Find("Container/Subtitle")?.GetComponent<TMP_Text>();
            if (sub != null)
            {
                UiTheme.Style(sub, UiTheme.Role.Body, 13f); sub.color = UiTheme.Paper.A(0.92f); sub.fontStyle = FontStyles.Normal;
                sub.alignment = TextAlignmentOptions.TopLeft; sub.lineSpacing = -8f;
                sub.enableWordWrapping = true; sub.overflowMode = TextOverflowModes.Ellipsis; sub.maxVisibleLines = 2;
                UiTheme.ApplyHudShadow(sub);
                Box(sub.rectTransform, Vector2.zero, Vector2.one, new Vector2(ToastTextX, 8f), new Vector2(-14f, -31f));
            }
        }

        private static void FixToastIcon(Transform icon)
        {
            var inner = icon.Find("Mask/Image")?.GetComponent<Image>() ?? icon.GetComponent<Image>();
            if (inner != null)
            {
                if (inner.sprite == null) inner.color = UiTheme.Red.A(0.90f);
                else inner.color = Color.white;
            }
        }

        private static void Notifications()
        {
            var nm = Il2CppScheduleOne.UI.NotificationsManager.Instance;
            if (nm == null) return;
            UiTheme.InitFonts(null);
            var ec = nm.EntryContainer?.GetComponent<RectTransform>(); if (ec != null && ec.sizeDelta.x < ToastW + 20f) ec.sizeDelta = new Vector2(ToastW + 20f, ec.sizeDelta.y);
            if (!_prefabDone && nm.NotificationPrefab != null) { StyleToast(nm.NotificationPrefab.transform); _prefabDone = true; Log.Msg("notification prefab restyled"); }
            if (nm.EntryContainer != null)
                for (int i = 0; i < nm.EntryContainer.childCount; i++)
                {
                    var c = nm.EntryContainer.GetChild(i);
                    if (!c.name.StartsWith("Notification")) continue;
                    if (c.Find("Container/Background/HU_Bar") == null) StyleToast(c);
                    else
                    {
                        var bg = c.Find("Container/Background")?.GetComponent<Image>();
                        if (bg != null) bg.color = UiTheme.HudPanel(Mathf.Clamp(ModSettings.HudOpacity + 0.22f, 0.48f, 0.88f));
                        var icon = c.Find("Container/AppIcon");
                        if (icon != null) FixToastIcon(icon);
                    }
                    // the stock stack grows upward without limit (several texts at once at night): hide toasts that leave the screen
                    var rt = c.TryCast<RectTransform>();
                    if (rt == null) continue;
                    var canvas = rt.GetComponentInParent<Canvas>();
                    var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    var corners = new Il2CppStructArray<Vector3>(4); rt.GetWorldCorners(corners);
                    float top = RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y;
                    var cg = c.GetComponent<CanvasGroup>() ?? c.gameObject.AddComponent<CanvasGroup>();
                    cg.alpha = top > Screen.height - 2f ? 0f : 1f;
                }
        }

        // ---- debug (autotest lines) ----
        internal static void Debug(string[] p)
        {
            var phone = Phone.Instance;
            switch (p[0])
            {
                case "toast":
                    Il2CppScheduleOne.UI.NotificationsManager.Instance.SendNotification("Vince Marlow", "Second scrap: the first name starts with 'B'.", null, 6f, true);
                    Log.Msg("debug toast sent"); break;
                case "phone":
                    phone.SetIsOpen(true); Log.Msg("debug phone open"); break;
                case "phone_app":
                    phone.SetIsOpen(true);
                    Schedule(1.8f, () => { CaseFileApp.Inst?.OpenApp(); var cam = Camera.main; Log.Msg($"debug case file app opened: IsOpen={phone.IsOpen} phonePos={phone.transform.position} cam={cam?.name}@{cam?.transform.position} dist={(cam != null ? Vector3.Distance(cam.transform.position, phone.transform.position) : -1f):F2} layer={LayerMask.LayerToName(phone.gameObject.layer)} camMask={(cam != null ? cam.cullingMask : 0)}"); });
                    break;
                case "phone_msgs":
                    if (CaseFileApp.Inst != null) CaseFileApp.Inst.CloseApp();
                    if (ModSettingsApp.Inst != null) ModSettingsApp.Inst.CloseApp();
                    phone.SetIsOpen(true);
                    Schedule(1.6f, () =>
                    {
                        var ma = MessagesApp.Instance;
                        if (ma != null) ma.SetOpen(true);
                    });
                    Schedule(3.0f, () =>
                    {
                        var ma = MessagesApp.Instance;
                        var convs = MessagesApp.Conversations?.ToArray();
                        var conv = convs?.FirstOrDefault(c => (c.ContactName ?? "").Contains("Vince")) ?? convs?.FirstOrDefault();
                        if (conv != null && ma != null) { conv.EnsureUIExists(); ma.SetCurrentConversation(conv); conv.SetOpen(true); Log.Msg("debug conversation open: " + conv.ContactName); }
                        else Log.Warn("no conversation found");
                    });
                    break;
                case "phone_counter":
                    if (CaseFileApp.Inst != null) CaseFileApp.Inst.CloseApp();
                    if (ModSettingsApp.Inst != null) ModSettingsApp.Inst.CloseApp();
                    phone.SetIsOpen(true);
                    Schedule(1.5f, () => { if (MessagesApp.Instance != null) MessagesApp.Instance.SetOpen(true); });
                    Schedule(2.8f, () =>
                    {
                        var ma = MessagesApp.Instance;
                        if (ma?.CounterofferInterface == null) { Log.Warn("debug counteroffer: interface null"); return; }
                        var custs = UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Economy.Customer>();
                        var convs = MessagesApp.Conversations?.ToArray();
                        var withOffer = custs?.FirstOrDefault(cu => cu?.NPC != null && cu.OfferedContractInfo != null);
                        var conv = (withOffer != null ? convs?.FirstOrDefault(c => c != null && (c.ContactName ?? "").Contains(withOffer.NPC.FirstName)) : null)
                                ?? convs?.FirstOrDefault(c => c != null && custs != null && custs.Any(cu => cu?.NPC != null && (c.ContactName ?? "").Contains(cu.NPC.FirstName)))
                                ;
                        // Early saves may have no customer text yet. Use a real unlocked customer's conversation.
                        conv ??= custs?.FirstOrDefault(cu => cu?.NPC != null && !cu.NPC.ID.StartsWith("hu_"))?.NPC?.MSGConversation;
                        if (conv == null) { Log.Warn("debug counteroffer: no customer conv"); return; }
                        conv.EnsureUIExists();
                        ma.SetCurrentConversation(conv); conv.SetOpen(true);
                        Schedule(0.3f, () =>
                        {
                            try
                            {
                                var btn = ma.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b != null && b.gameObject.activeInHierarchy &&
                                    (b.GetComponentInChildren<TMP_Text>()?.text?.IndexOf("Counter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     b.GetComponentInChildren<Text>()?.text?.IndexOf("Counter", StringComparison.OrdinalIgnoreCase) >= 0));
                                if (btn != null) { btn.onClick.Invoke(); Log.Msg($"debug counteroffer clicked button on {conv.ContactName}"); return; }
                                var prod = Il2CppScheduleOne.Product.ProductManager.DiscoveredProducts?.ToArray().FirstOrDefault()
                                        ?? UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Product.ProductDefinition>()?.FirstOrDefault();
                                ma.CounterofferInterface.gameObject.SetActive(true);
                                if (prod != null)
                                {
                                    ma.CounterofferInterface.Open(prod, 3, Mathf.RoundToInt(Mathf.Max(50f, prod.MarketValue) * 3f), conv, null);
                                    Log.Msg($"debug counteroffer opened for {conv.ContactName} x3 {prod.Name}");
                                }
                            }
                            catch (Exception ex) { Log.Warn("debug counteroffer inner: " + ex.Message); }
                        });
                    });
                    break;
            }
        }
    }
}
