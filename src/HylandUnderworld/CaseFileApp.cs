using System;
using System.Linq;
using Il2CppTMPro;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>S1API phone app: the live case file (same layout as the main menu CASE FILE panel).</summary>
    public class CaseFileApp : PhoneApp
    {
        internal static CaseFileApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private TMP_Text _tag, _chap, _handler, _rat, _event, _obj, _cf, _stampT;
        private Image[] _segs;
        private RectTransform _fill, _stamp;
        private Image[] _stampEdges;

        protected override string AppName => "HU_CaseFile";
        protected override string AppTitle => "Case File";
        protected override string IconLabel => "Case File";
        protected override string IconFileName => "casefile.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        /// <summary>Red square, white folder glyph.</summary>
        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var red = UiTheme.Red; var white = new Color(0.93f, 0.91f, 0.86f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float body = Gfx.Cov(Gfx.BoxDist(px, py, 56, 72, 200, 172));
                    float tab = Gfx.Cov(Gfx.BoxDist(px, py, 56, 168, 120, 192));
                    float line = body * Gfx.Cov(Gfx.BoxDist(px, py, 76, 112, 180, 118));
                    var c = Color.Lerp(red, white, Mathf.Max(body, tab));
                    c = Color.Lerp(c, red, line);
                    t.SetPixel(x, y, c);
                }
            return Gfx.Finish(t);
        }

        protected override void OnCreatedUI(GameObject container)
        {
            try
            {
                UiTheme.InitFonts(null);
                _root = container;
                var crt = container.GetComponent<RectTransform>();
                float W = Mathf.Max(crt.rect.width, 655f), H = Mathf.Max(crt.rect.height, 1201f);
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316");
                bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                float pad = 40f;
                UiTheme.Img(top, "Stripe", UiTheme.Red, 0, 0, W, 4f);
                _tag = UiTheme.Txt(top, "TagT", "CASE FILE", UiTheme.Role.Tag, 22f, 0, 0, 300f, 34f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 50f, 190f, 34f);
                _tag.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(_tag.rectTransform, 0, 0, 190f, 34f); _tag.alignment = TextAlignmentOptions.Midline;
                UiTheme.Txt(top, "Title", "HYLAND UNDERWORLD", UiTheme.Role.Title, 58f, pad, 100f, W - 2 * pad, 70f);
                UiTheme.Img(top, "Rule", UiTheme.Edge, pad, 180f, W - 2 * pad, 1f);

                string[] keys = { "Chapter", "Handler", "The rat", "World event" };
                float y = 206f;
                var vals = new TMP_Text[4];
                for (int i = 0; i < 4; i++)
                {
                    UiTheme.Txt(top, "K" + i, keys[i], UiTheme.Role.Caption, 20f, pad, y, 300f, 26f);
                    vals[i] = UiTheme.Txt(top, "V" + i, "", UiTheme.Role.Body, 30f, pad, y + 28f, W - 2 * pad, 40f);
                    y += 86f;
                }
                _chap = vals[0]; _handler = vals[1]; _rat = vals[2]; _event = vals[3];

                // act segments
                _segs = new Image[6];
                float sw = (W - 2 * pad - 5 * 8f) / 6f, sy = 568f;
                for (int i = 0; i < 6; i++) _segs[i] = UiTheme.Img(top, "Act" + (i + 1), UiTheme.Edge, pad + i * (sw + 8f), sy, sw, 9f);

                // objective
                var ot = UiTheme.Txt(top, "ObjTagT", "OBJECTIVE", UiTheme.Role.Tag, 18f, 0, 0, 200f, 28f, TextAlignmentOptions.Midline);
                var ob = UiTheme.Img(top, "ObjTag", UiTheme.Amber, pad, 612f, 150f, 28f);
                ot.transform.SetParent(ob.transform, false); UiTheme.TopLeft(ot.rectTransform, 0, 0, 150f, 28f); ot.alignment = TextAlignmentOptions.Midline;
                _obj = UiTheme.Txt(top, "Obj", "", UiTheme.Role.Body, 28f, pad, 650f, W - 2 * pad, 110f);
                _obj.enableWordWrapping = true;

                // meter
                UiTheme.Txt(top, "CFk", "Case file", UiTheme.Role.Caption, 20f, pad, 790f, 300f, 26f);
                _cf = UiTheme.Txt(top, "CFv", "", UiTheme.Role.Body, 30f, pad + 190f, 782f, 300f, 40f);
                float mw = W - 2 * pad, my = 840f;
                UiTheme.Img(top, "MEdge", UiTheme.Edge, pad, my, mw, 18f);
                UiTheme.Img(top, "MBg", UiTheme.Bg, pad + 1, my + 1, mw - 2, 16f);
                _fill = UiTheme.Img(top, "MFill", UiTheme.Red2, pad + 1, my + 1, 10f, 16f, UiTheme.GradientLeftToRight()).rectTransform;
                foreach (var m in new[] { 25, 50, 75 })
                {
                    UiTheme.Img(top, "Mk" + m, UiTheme.Muted, pad + mw * m / 100f, my - 6f, 1f, 30f);
                    UiTheme.Txt(top, "MkL" + m, m.ToString(), UiTheme.Role.Caption, 14f, pad + mw * m / 100f - 14f, my + 28f, 40f, 20f, TextAlignmentOptions.Top);
                }

                // stamp
                _stamp = UiTheme.NewRect("Stamp", top); UiTheme.TopLeft(_stamp, W - pad - 240f, 768f, 220f, 50f); // beside the meter: at y=118 it covered the title
                _stamp.localRotation = Quaternion.Euler(0, 0, -7f);
                var edges = new System.Collections.Generic.List<Image>();
                foreach (var (x, yy, w, h) in new[] { (0f, 0f, 220f, 3f), (0f, 47f, 220f, 3f), (0f, 0f, 3f, 50f), (217f, 0f, 3f, 50f) }) edges.Add(UiTheme.Img(_stamp, "B", UiTheme.Red, x, yy, w, h));
                _stampEdges = edges.ToArray();
                _stampT = UiTheme.Txt(_stamp, "T", "", UiTheme.Role.Title, 28f, 0, 0, 220f, 50f, TextAlignmentOptions.Midline);
                Refresh();
                Log.Msg("Case File app UI built");
            }
            catch (Exception e) { Log.Err("CaseFileApp.OnCreatedUI", e); }
        }

        internal void Refresh()
        {
            if (_root == null || !_root.activeInHierarchy) return;
            try
            {
                int act = StoryState.Act, cf = StoryState.CaseFile;
                string save = "";
                try { save = Il2CppScheduleOne.UI.PauseMenu.Instance?.CartelNameLabel?.text ?? ""; } catch { }
                _tag.text = "CASE FILE";
                _chap.text = StoryObjective.ActLine();
                _handler.text = StoryState.WorkingWithVince ? "Vince Marlow (working with him)" : StoryState.Act1Done ? "Went solo" : "Undecided";
                int mode = Act2.Mode;
                string rat = mode == 1 ? "Paid off" : mode == 2 ? "Scared" : mode == 3 ? "Fed fake info" : "Not handled yet";
                string rid = Act2.RatId;
                if (!string.IsNullOrEmpty(rid) && mode != 0) rat = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(rid.Replace('_', ' ')) + " \u00B7 " + rat;
                _rat.text = rat;
                var ev = StoryState.GetString("WE_Active");
                _event.text = string.IsNullOrEmpty(ev) ? "None" : ev == "Police crackdown" ? ev + " (more patrols today)" : ev == "Festival in town" ? ev + " (more witnesses)" : ev;
                _obj.text = StoryObjective.CurrentObjective;
                _cf.text = $"{cf} / 100";
                _fill.sizeDelta = new Vector2(Mathf.Max(2f, (655f - 80f - 2f) * Mathf.Clamp01(cf / 100f)), 16f);
                for (int i = 0; i < 6; i++) _segs[i].color = (i + 1) < act ? UiTheme.Red : (i + 1) == act ? UiTheme.Amber : UiTheme.Edge;
                bool watch = cf >= 25;
                var sc = watch ? UiTheme.Red : UiTheme.Money;
                _stampT.text = watch ? "UNDER WATCH" : "CLEAN"; _stampT.color = sc.A(0.85f);
                foreach (var e in _stampEdges) e.color = sc.A(0.85f);
            }
            catch (Exception e) { Log.Err("CaseFileApp.Refresh", e); }
        }
    }
}
