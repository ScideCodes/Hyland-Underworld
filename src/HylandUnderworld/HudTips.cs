using System;
using System.Collections.Generic;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppScheduleOne.UI;

namespace HylandUnderworld
{
    /// <summary>Drug tips: a short card at top-center under the compass. Title = what is happening, line 2 = what to do about it.</summary>
    internal static class HudTips
    {
        internal enum Kind { Info, Warn, Danger, Good }

        private struct Tip { public string Key, Title, Fix, Icon; public Kind Kind; public float Secs; }

        private const float Y = 62f, H = 64f, MinW = 320f, MaxW = 620f;
        private static RectTransform _rt;
        private static CanvasGroup _cg;
        private static Image _fill, _edge, _stripe, _icon;
        private static TMP_Text _title, _fix;
        private static readonly Queue<Tip> Pending = new();
        private static Tip _cur;
        private static bool _has;
        private static float _shownAt, _until;

        internal static void ResetRuntime()
        {
            Pending.Clear(); _has = false; _cur = default; _shownAt = _until = 0f;
            if (_rt != null) UnityEngine.Object.Destroy(_rt.gameObject);
            _rt = null; _cg = null; _fill = _edge = _stripe = _icon = null; _title = _fix = null;
        }

        internal static void Show(string key, string title, string fix, Kind kind, string iconId = null, float secs = 0f)
        {
            var t = new Tip { Key = key, Title = title, Fix = fix, Icon = iconId, Kind = kind, Secs = secs > 0f ? secs : kind == Kind.Danger ? 7f : 5f };
            float now = Time.realtimeSinceStartup;
            if (_has && _cur.Key == key) { _cur = t; Apply(); _until = now + t.Secs; return; } // same tip: refresh
            // danger interrupts; anything else interrupts a tip that has been readable for 1.5 s
            if (!_has || kind == Kind.Danger || now - _shownAt > 1.5f) { Begin(t); return; }
            if (Pending.Count >= 3) Pending.Dequeue();
            Pending.Enqueue(t);
        }

        internal static void Tick()
        {
            try
            {
                if (!Core.WorldLoaded) { _rt = null; _has = false; Pending.Clear(); return; }
                var hud = HUD.Instance;
                if (hud == null) return;
                if (_rt == null) Build(hud);
                float now = Time.realtimeSinceStartup;
                if (!_has && Pending.Count > 0) Begin(Pending.Dequeue());
                if (_has && now >= _until)
                {
                    if (Pending.Count > 0) Begin(Pending.Dequeue());
                    else _has = false;
                }
                bool paused = PauseMenu.Instance != null && PauseMenu.Instance.IsPaused;
                bool show = _has && !paused;
                float target = show ? 1f : 0f;
                if (show && now > _until - 0.5f) target = Mathf.Clamp01((_until - now) / 0.5f); // fade out
                _cg.alpha = Mathf.MoveTowards(_cg.alpha, target, Time.unscaledDeltaTime * 6f);
                bool on = _cg.alpha > 0.01f || show;
                if (_rt.gameObject.activeSelf != on) _rt.gameObject.SetActive(on);
                if (on) { _fill.color = UiTheme.HudPanel(Mathf.Max(0.72f, ModSettings.HudOpacity)); _edge.color = UiTheme.HudEdge(); }
            }
            catch (Exception e) { Log.Err("HudTips.Tick", e); _rt = null; }
        }

        private static void Begin(Tip t)
        {
            _cur = t; _has = true;
            _shownAt = Time.realtimeSinceStartup; _until = _shownAt + t.Secs;
            Apply();
            ModSettings.PingHudActivity();
        }

        private static void Apply()
        {
            if (_rt == null) return;
            var col = _cur.Kind switch { Kind.Danger => UiTheme.DangerText, Kind.Warn => UiTheme.Amber, Kind.Good => UiTheme.Good, _ => UiTheme.Paper };
            _stripe.color = col;
            _title.text = _cur.Title ?? "";
            _title.color = UiTheme.Contrast(col, UiTheme.HudBg) < 4.5f ? UiTheme.Paper : col;
            _fix.text = _cur.Fix ?? "";
            Sprite s = null;
            if (_cur.Icon != null) try { s = LabArt.Icon(_cur.Icon); } catch { }
            _icon.sprite = s; _icon.enabled = s != null;
            float x = s != null ? 62f : 16f;
            _title.rectTransform.anchoredPosition = new Vector2(x, -9f);
            _fix.rectTransform.anchoredPosition = new Vector2(x, -35f);
            float w = Mathf.Max(UiTheme.TextWidth(_title), UiTheme.TextWidth(_fix)) * 0.8f + x + 18f;
            UiTheme.TopCenter(_rt, Y, Mathf.Clamp(w, MinW, MaxW), H);
            _stripe.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(w, MinW, MaxW), 3f);
        }

        // ---- stock game hint box (HintDisplay): debug helper to show it ----
        private static System.Type _hintType;

        private static System.Type HintType()
        {
            if (_hintType != null) return _hintType;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!a.GetName().Name.StartsWith("Assembly-CSharp")) continue;
                foreach (var t in a.GetTypes()) if (t.Name == "HintDisplay") return _hintType = t;
            }
            return null;
        }

        /// <summary>Debug: show the stock hint box. hu_hint [text]</summary>
        internal static void DebugStockHint(string text)
        {
            var ht = HintType();
            if (ht == null) { Log.Msg("hu_hint: HintDisplay type not found"); return; }
            var o = UnityEngine.Object.FindObjectOfType(Il2CppInterop.Runtime.Il2CppType.From(ht));
            if (o == null) { Log.Msg("hu_hint: no HintDisplay in scene"); return; }
            var inst = Activator.CreateInstance(ht, o.Pointer);
            foreach (var m in ht.GetMethods())
            {
                if (m.DeclaringType != ht) continue;
                Log.Msg($"hu_hint: method {m.Name}({string.Join(", ", Array.ConvertAll(m.GetParameters(), p => p.ParameterType.Name + " " + p.Name))})");
            }
            foreach (var m in ht.GetMethods())
            {
                if (m.Name != "ShowHint" && m.Name != "QueueHint") continue;
                var ps = m.GetParameters();
                if (ps.Length == 0 || ps[0].ParameterType != typeof(string)) continue;
                var args = new object[ps.Length]; args[0] = text;
                for (int i = 1; i < ps.Length; i++) args[i] = ps[i].ParameterType == typeof(float) ? 8f : ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
                m.Invoke(inst, args);
                Log.Msg($"hu_hint: called {m.Name} with {ps.Length} args");
                return;
            }
            Log.Msg("hu_hint: no ShowHint(string, ...) found");
        }

        private static void Build(HUD hud)
        {
            UiTheme.InitFonts(null);
            _rt = UiTheme.MakePanel(hud.canvas.transform, "HU_DrugTip", 0f, 0f, MinW, H);
            UiTheme.TopCenter(_rt, Y, MinW, H);
            _edge = _rt.GetComponent<Image>(); _edge.raycastTarget = false;
            _fill = _rt.Find("Fill").GetComponent<Image>();
            _stripe = _rt.Find("Stripe").GetComponent<Image>();
            _icon = UiTheme.Img(_rt, "Icon", Color.white, 12f, 10f, 44f, 44f);
            _icon.preserveAspect = true;
            _title = UiTheme.Txt(_rt, "Title", "", UiTheme.Role.Heading, 17f, 62f, 9f, MaxW - 80f, 22f);
            UiTheme.ApplyHudShadow(_title);
            _fix = UiTheme.Txt(_rt, "Fix", "", UiTheme.Role.Body, 16f, 62f, 35f, MaxW - 80f, 22f);
            _fix.color = UiTheme.Paper; UiTheme.ApplyHudShadow(_fix);
            _cg = _rt.gameObject.AddComponent<CanvasGroup>(); _cg.blocksRaycasts = false; _cg.alpha = 0f;
            _rt.gameObject.SetActive(false);
            if (_has) Apply();
        }
    }
}
