using System;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>Full-screen noir title card for story endings: fade in, hold, fade out (8s or any key after 1.5s).</summary>
    internal static class EndingCard
    {
        private const float FadeIn = 1.2f, Hold = 8f, FadeOut = 1.2f;
        private static GameObject _root; private static CanvasGroup _cg; private static float _t0 = -1f;

        internal static bool Showing => _root != null;

        internal static void Show(string ending, string epilogue)
        {
            try
            {
                Close();
                UiTheme.InitFonts(null);
                _root = new GameObject("HU_EndingCard", new[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() });
                UnityEngine.Object.DontDestroyOnLoad(_root);
                var canvas = _root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 600;
                var sc = _root.AddComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
                sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; sc.matchWidthOrHeight = 0f;
                _cg = _root.AddComponent<CanvasGroup>(); _cg.alpha = 0f; _cg.blocksRaycasts = false;

                var bg = UiTheme.NewRect("Bg", _root.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.Bg.A(1f) /* opaque: phone + HUD bled through at 0.94 */;
                UiTheme.MakeVignette(_root.transform, 1);

                float cx = 960f;
                UiTheme.Img(_root.transform, "RuleTop", UiTheme.Red, cx - 160f, 380f, 320f, 4f);
                UiTheme.Txt(_root.transform, "Cap", "HYLAND UNDERWORLD", UiTheme.Role.Caption, 24f, 0, 330f, 1920f, 36f, TextAlignmentOptions.Midline);
                var t = UiTheme.Txt(_root.transform, "Title", "ENDING — " + ending, UiTheme.Role.Title, 96f, 0, 410f, 1920f, 130f, TextAlignmentOptions.Midline);
                t.color = UiTheme.Paper;
                UiTheme.Img(_root.transform, "RuleMid", UiTheme.Red, cx - 160f, 560f, 320f, 4f);
                var e = UiTheme.Txt(_root.transform, "Epilogue", epilogue, UiTheme.Role.Body, 32f, 360f, 600f, 1200f, 220f, TextAlignmentOptions.Top);
                e.enableWordWrapping = true; e.color = UiTheme.Paper.A(0.9f);
                UiTheme.Txt(_root.transform, "Hint", "press space to continue · the city stays open", UiTheme.Role.Caption, 20f, 0, 960f, 1920f, 30f, TextAlignmentOptions.Midline);
                _t0 = Time.realtimeSinceStartup;
                Log.Msg($"EndingCard shown: {ending}");
            }
            catch (Exception ex) { Log.Err("EndingCard.Show", ex); }
        }

        internal static void Close()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null; _cg = null; _t0 = -1f;
        }

        internal static void Tick()
        {
            if (_root == null || _cg == null) return;
            try
            {
                float t = Time.realtimeSinceStartup - _t0;
                bool key = t > 1.5f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape));
                if (key && t < FadeIn + Hold) _t0 = Time.realtimeSinceStartup - (FadeIn + Hold); // jump to fade-out
                t = Time.realtimeSinceStartup - _t0;
                if (t >= FadeIn + Hold + FadeOut) { Close(); Log.Msg("EndingCard closed"); return; }
                _cg.alpha = t < FadeIn ? t / FadeIn : t < FadeIn + Hold ? 1f : 1f - (t - FadeIn - Hold) / FadeOut;
            }
            catch (Exception ex) { Log.Err("EndingCard.Tick", ex); Close(); }
        }
    }
}
