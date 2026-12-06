using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>Loading screen (@LoadingScreen, persists from the menu into the game): dark radial look, big title, amber INTEL tip in the mod's voice, sliding red bar.</summary>
    internal static class LoadingStyle
    {
        internal static readonly string[] Tips =
        {
            "Every deal someone sees goes in your file. Past 50, they start setting up checkpoints.",
            "Vince talks big and pays late. He still knows every name in this town.",
            "There is a rat in your crew. Count who knew about the last drop.",
            "Pay a rat and they stay quiet. Scare them and they stay quiet louder.",
            "Cash is clean. Fists are loud. Lies are a gamble.",
            "Cops don't need proof. They need a pattern. Don't give them one.",
            "The Case File only goes down when you keep your head down. Boring is safe.",
            "Outsiders don't ask permission. They take corners.",
            "A task force doesn't knock. It watches until it has enough.",
            "Never sell twice in the same spot on the same night.",
            "Somebody always talks. Decide who it costs.",
            "The empire is only as loyal as its weakest phone.",
        };

        private static GameObject _hu;
        private static TMP_Text _tip;
        private static RectTransform _bar;
        private static bool _wasOpen;
        private static string _cur = "";
        private static readonly System.Random Rng = new System.Random();
        private static RectTransform _noteRt; private static Image _noteShadow, _notePaper;

        // ---- runtime sprites ----
        private static Sprite _cork;
        private static Sprite Cork()
        {
            if (_cork != null) return _cork;
            const int n = 256; var t = new Texture2D(n, n, TextureFormat.RGBA32, true); var rnd = new System.Random(3);
            var inner = UiTheme.H("3a2a1c"); var outer = UiTheme.H("1b130c");
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x / (n - 1f) - 0.5f, dy = y / (n - 1f) - 0.5f; float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 1.5f);
                var c = Color.Lerp(inner, outer, d);
                float s = ((float)rnd.NextDouble() - 0.5f) * 0.09f; // speckle
                t.SetPixel(x, y, new Color(c.r + s, c.g + s * 0.8f, c.b + s * 0.6f, 1f));
            }
            return _cork = Gfx.Finish(t);
        }

        private static Image Round(Transform parent, string name, Color c, float x, float y, float w, float h)
        {
            var i = UiTheme.Img(parent, name, c, x, y, w, h, Gfx.RoundRect()); i.type = Image.Type.Sliced; return i;
        }
        private static Image Soft(Transform parent, string name, float a, float x, float y, float w, float h)
        {
            var i = UiTheme.Img(parent, name, new Color(0, 0, 0, a), x, y, w, h, Gfx.SoftShadow()); i.type = Image.Type.Sliced; return i;
        }

        private static TMP_FontAsset _hand;
        private static TMP_FontAsset Hand()
        {
            if (_hand != null) return _hand;
            try { foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("Caveat")) return _hand = f; } catch { }
            return null;
        }

        private class CardData
        {
            public string Name, Line, Photo, Stamp; public string[] Notes; public bool Unknown, RedLine;
        }
        private static readonly RectTransform[] _holder = new RectTransform[3];

        private static RectTransform Card(Transform parent, float x, float y, float rot, int idx)
        {
            const float W = 300f, H = 372f;
            var root = UiTheme.NewRect("Card" + idx, parent);
            root.anchorMin = root.anchorMax = new Vector2(0, 1); root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(W, H); root.anchoredPosition = new Vector2(x + W / 2f, -(y + H / 2f)); root.localRotation = Quaternion.Euler(0, 0, rot);
            Soft(root, "Shadow", 0.55f, -22f, -14f, W + 44f, H + 44f);
            Round(root, "Paper", UiTheme.H("e6dfcc"), 0, 0, W, H);
            Round(root, "Frame", UiTheme.H("23262c"), 20f, 34f, 260f, 244f);
            var holder = UiTheme.NewRect("Content", root); UiTheme.Stretch(holder); _holder[idx] = holder;
            return root;
        }

        /// <summary>Pin centre in canvas px (top-left origin) for a card at (x,y) rotated by rot degrees.</summary>
        private static Vector2 PinPos(float x, float y, float rot)
        {
            float th = rot * Mathf.Deg2Rad;
            return new Vector2(x + 150f - 164f * Mathf.Sin(th), y + 186f - 164f * Mathf.Cos(th));
        }

        private static void Pin(Transform parent, Vector2 c)
        {
            UiTheme.Img(parent, "PinShadow", new Color(0, 0, 0, 0.5f), c.x - 12f, c.y - 9f, 28f, 28f, Gfx.Circle());
            UiTheme.Img(parent, "Pin", UiTheme.H("8c1a14"), c.x - 13f, c.y - 13f, 26f, 26f, Gfx.Circle());
            UiTheme.Img(parent, "PinTop", UiTheme.Red, c.x - 12f, c.y - 14f, 24f, 24f, Gfx.Circle());
            UiTheme.Img(parent, "PinHi", new Color(1, 1, 1, 0.4f), c.x - 6f, c.y - 10f, 8f, 8f, Gfx.Circle());
        }

        private static void Stamp(Transform h, string text, float x, float y, float rot)
        {
            var st = UiTheme.NewRect("Stamp", h); st.anchorMin = st.anchorMax = new Vector2(0, 1); st.pivot = new Vector2(0.5f, 0.5f);
            float w = Mathf.Max(170f, text.Length * 24f + 30f);
            st.sizeDelta = new Vector2(w, 60f); st.anchoredPosition = new Vector2(x, -y); st.localRotation = Quaternion.Euler(0, 0, rot);
            UiTheme.Img(st, "A", UiTheme.Red.A(0.85f), 0, 2f, w, 8f, Gfx.Line());
            UiTheme.Img(st, "B", UiTheme.Red.A(0.85f), 0, 50f, w, 8f, Gfx.Line());
            var tx = UiTheme.Txt(st, "T", text, UiTheme.Role.Title, 36f, 0, 6f, w, 48f, TextAlignmentOptions.Center);
            tx.color = UiTheme.Red.A(0.9f); tx.characterSpacing = 4f;
        }

        private static void Fill(int idx, CardData d)
        {
            var h = _holder[idx]; if (h == null) return;
            for (int i = h.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(h.GetChild(i).gameObject);
            Sprite photo = d.Photo != null ? BoardCache.Photo(d.Photo) : null;
            // fixed 256x240 window, same padding on every card; everything inside is clipped to it
            var win = UiTheme.NewRect("Win", h); UiTheme.TopLeft(win, 22f, 36f, 256f, 240f);
            // stencil Mask, not RectMask2D: RectMask2D clips to an axis-aligned box and leaks on rotated cards
            var mi = win.gameObject.AddComponent<Image>(); mi.color = Color.white; mi.raycastTarget = false;
            win.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            if (photo != null)
            {   // cover: scale to fill, crop the overflow, centred
                var r = photo.rect; float s = Mathf.Max(256f / r.width, 240f / r.height);
                var pi = UiTheme.NewRect("Photo", win); pi.anchorMin = pi.anchorMax = new Vector2(0.5f, 0.5f); pi.pivot = new Vector2(0.5f, 0.5f);
                pi.sizeDelta = new Vector2(r.width * s, r.height * s); pi.anchoredPosition = Vector2.zero;
                var im = pi.gameObject.AddComponent<Image>(); im.sprite = photo; im.raycastTarget = false; im.preserveAspect = false;
            }
            else
            {
                if (d.Unknown)
                {   // mugshot height-chart wall
                    for (int i = 0; i < 8; i++)
                    {
                        float yy = 14f + i * 29f;
                        UiTheme.Img(win, "L" + i, new Color(0.62f, 0.66f, 0.72f, 0.22f), 0, yy, 256f, 1f);
                        var n = UiTheme.Txt(win, "N" + i, (210 - i * 5).ToString(), UiTheme.Role.Body, 10f, 4f, yy + 2f, 40f, 14f);
                        n.color = new Color(0.62f, 0.66f, 0.72f, 0.45f);
                    }
                }
                UiTheme.Img(win, "Head", d.Unknown ? UiTheme.H("0c0d10") : UiTheme.H("3a3f48"), 32f, 0f, 192f, 240f, Gfx.Head());
                if (d.Unknown)
                {
                    var q = UiTheme.Txt(win, "Q", "?", UiTheme.Role.Title, 150f, 0, 20f, 256f, 200f, TextAlignmentOptions.Center);
                    q.color = UiTheme.H("e6dfcc").A(0.25f); q.richText = false; q.enableAutoSizing = false;
                }
            }
            if (!string.IsNullOrEmpty(d.Stamp)) Stamp(h, d.Stamp, 150f, 34f + 190f, d.Stamp == "FILE SEALED" ? -10f : 12f);
            else if (photo == null && !d.Unknown) Stamp(h, "NO PHOTO", 150f, 34f + 190f, 12f);
            var name = UiTheme.Txt(h, "Name", d.Name, UiTheme.Role.Body, d.Unknown ? 24f : 26f, 20f, 288f, 262f, 34f, TextAlignmentOptions.MidlineLeft);
            name.fontStyle = FontStyles.Bold; name.color = UiTheme.H("1b130c");
            var line = UiTheme.Txt(h, "Line", d.Line, UiTheme.Role.Caption, 13f, 20f, 326f, 262f, 26f, TextAlignmentOptions.MidlineLeft);
            line.color = d.RedLine ? UiTheme.Red : UiTheme.H("6b5a45"); line.characterSpacing = 1f;
            if (d.Notes != null)
            {
                float ny = 214f; int k = 0;
                foreach (var note in d.Notes)
                {
                    var nt = UiTheme.NewRect("Note" + k, h); nt.anchorMin = nt.anchorMax = new Vector2(0, 1); nt.pivot = new Vector2(0.5f, 0.5f);
                    nt.sizeDelta = new Vector2(150f, 40f); nt.anchoredPosition = new Vector2(k == 0 ? 200f : 96f, -(ny + k * 34f)); nt.localRotation = Quaternion.Euler(0, 0, k == 0 ? 6f : -5f);
                    Soft(nt, "S", 0.4f, -8f, -4f, 166f, 56f);
                    Round(nt, "P", UiTheme.H("f4dc6c"), 0, 0, 150f, 40f);
                    var tt = UiTheme.Txt(nt, "T", note, UiTheme.Role.Body, 24f, 6f, 0f, 138f, 40f, TextAlignmentOptions.Midline);
                    var hf = Hand(); if (hf != null) tt.font = hf; tt.color = UiTheme.H("2a2418"); tt.fontStyle = FontStyles.Normal; tt.enableWordWrapping = false;
                    k++;
                }
            }
        }

        private static void String(Transform parent, Vector2 a, Vector2 b)
        {
            const int segs = 8; const float sag = 16f;
            Vector2 P(float t) => Vector2.Lerp(a, b, t) + new Vector2(0, sag * 4f * t * (1f - t));
            for (int i = 0; i < segs; i++)
            {
                var p0 = P(i / (float)segs); var p1 = P((i + 1) / (float)segs);
                var d = p1 - p0; float len = d.magnitude + 1.5f;
                var rt = UiTheme.NewRect("String", parent);
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 0.5f);
                rt.sizeDelta = new Vector2(len, 8f); rt.anchoredPosition = new Vector2(p0.x, -p0.y);
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg);
                var im = rt.gameObject.AddComponent<Image>(); im.sprite = Gfx.Line(); im.color = UiTheme.Red.A(0.92f); im.raycastTarget = false;
            }
        }

        private static string _boardPath = "";
        private static string SavePath()
        {
            try
            {
                var inst = Il2CppScheduleOne.Persistence.LoadManager.Instance; var lm = inst?.ActiveSaveInfo ?? inst?.StoredSaveInfo ?? Il2CppScheduleOne.Persistence.LoadManager.LastPlayedGame;
                return lm?.SavePath ?? "";
            }
            catch { return ""; }
        }

        private static string Title(string s) => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase((s ?? "").Replace('_', ' '));

        private static void UpdateCards()
        {
            _boardPath = SavePath();
            var info = StoryInfo.LoadFromDir(_boardPath);
            if (info == null && Core.WorldLoaded)
                info = new StoryInfo { Act = StoryState.Act, A2Beat = Act2.Beat, RatMode = StoryState.GetInt("A2_Mode"), RatId = Act2.RatId, A2Clues = StoryState.GetInt("A2_Clues") };
            try
            {   // debug override: UserData\HylandUnderworldoard_debug.txt, e.g. "beat=1 clues=2" or "beat=3 mode=1 done=1"
                string df = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "HylandUnderworld", "board_debug.txt");
                if (info != null && System.IO.File.Exists(df))
                    foreach (var kv in System.IO.File.ReadAllText(df).Split(new[] { ' ', (char)10, (char)13 }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var p = kv.Split('='); if (p.Length != 2 || !int.TryParse(p[1], out int v)) continue;
                        if (p[0] == "beat") info.A2Beat = v; else if (p[0] == "clues") info.A2Clues = v; else if (p[0] == "mode") info.RatMode = v; else if (p[0] == "done") info.A2Done = v != 0; else if (p[0] == "act") info.Act = v;
                    }
            }
            catch { }
            int act = info?.Act ?? 0;
            Log.Msg($"loading board: save='{System.IO.Path.GetFileName(_boardPath)}' act={act} beat={info?.A2Beat} rat={info?.RatId} clues={info?.A2Clues}");
            var vince = new CardData { Name = "Vince Marlow", Line = "HANDLER \u00B7 EX-COP", Stamp = "FILE SEALED" };
            CardData c1, c2;
            string ratId = info?.RatId;
            var (nm, region) = string.IsNullOrEmpty(ratId) ? (null, null) : BoardCache.Info(ratId);
            string outcome = info == null ? null : info.RatMode == 1 ? "PAID" : info.RatMode == 2 ? "SCARED" : info.RatMode == 3 ? "FED FAKE INFO" : null;
            CardData Rat() => new CardData { Name = nm ?? Title(ratId), Line = "THE RAT", RedLine = true, Photo = "npc_" + ratId, Stamp = info.A2Done ? outcome : null };
            if (act <= 0) { c1 = Unk("SUSPECT #1 \u00B7 NO PHOTO ON FILE"); c2 = Unk("OUT-OF-TOWN CREW"); }
            else if (act == 1) { c1 = new CardData { Name = "Uncle Nelson", Line = "FAMILY \u00B7 KNOWS TOO MUCH", Photo = "nelson" }; c2 = Unk("INFORMANT? \u00B7 SUSPECT #2"); }
            else if (act == 2)
            {
                bool known = info != null && (info.A2Beat >= 3 || info.RatMode > 0 || info.A2Done) && !string.IsNullOrEmpty(ratId);
                if (known) c1 = Rat();
                else
                {
                    c1 = Unk("INFORMANT \u00B7 SUSPECT #2");
                    var notes = new List<string>();
                    if (info != null && !string.IsNullOrEmpty(ratId))
                    {
                        if (info.A2Clues >= 1 && !string.IsNullOrEmpty(region)) notes.Add(region + "?");
                        if (info.A2Clues >= 2) notes.Add($"first name {char.ToUpperInvariant((nm ?? Title(ratId))[0])}?");
                    }
                    if (notes.Count > 0) c1.Notes = notes.ToArray();
                }
                c2 = Unk("OUT-OF-TOWN CREW");
            }
            else
            {
                c1 = (info != null && info.A2Done && !string.IsNullOrEmpty(ratId)) ? Rat() : Unk("OUTSIDERS \u00B7 SUSPECT #3");
                c2 = Unk("TASK FORCE \u00B7 NO PHOTO ON FILE");
            }
            Log.Msg($"loading board cards: [{vince.Name}/{vince.Stamp}] [{c1.Name}/{c1.Line}/stamp={c1.Stamp}/notes={(c1.Notes == null ? "-" : string.Join("|", c1.Notes))}] [{c2.Name}/{c2.Line}]");
            Fill(0, vince); Fill(1, c1); Fill(2, c2);
        }
        private static CardData Unk(string line) => new CardData { Name = "UNIDENTIFIED", Line = line, Unknown = true };

        internal static void Apply()
        {
            try
            {
                var ls = Il2CppScheduleOne.UI.LoadingScreen.Instance;
                if (ls == null) return;
                UiTheme.InitFonts(null);
                var root = ls.transform;
                if (root.Find("HU_Loading") != null) return;
                var hu = UiTheme.NewRect("HU_Loading", root); UiTheme.Stretch(hu); _hu = hu.gameObject;
                hu.SetSiblingIndex(Math.Min(2, root.childCount - 1)); // above Background/Container (city art), below Dock
                var cork = UiTheme.NewRect("Cork", hu); UiTheme.Stretch(cork);
                var ci = cork.gameObject.AddComponent<Image>(); ci.sprite = Cork(); ci.color = Color.white; ci.raycastTarget = true;
                UiTheme.MakeVignette(hu, 1);

                // strings first (behind cards), then cards
                var pinA = new Vector2(330f + 150f, 330f + 20f); var pinB = new Vector2(720f + 150f, 392f + 20f); var pinC = new Vector2(1110f + 150f, 338f + 20f);
                Card(hu, 330f, 330f, -5f, 0); Card(hu, 720f, 392f, 3f, 1); Card(hu, 1110f, 338f, -3f, 2);
                pinA = PinPos(330f, 330f, -5f); pinB = PinPos(720f, 392f, 3f); pinC = PinPos(1110f, 338f, -3f);
                String(hu, pinA, pinB); String(hu, pinB, pinC);
                Pin(hu, pinA); Pin(hu, pinB); Pin(hu, pinC);
                UpdateCards();

                // title with drop shadow
                var sh = UiTheme.Txt(hu, "TitleShadow", "HYLAND UNDERWORLD", UiTheme.Role.Title, 104f, 100f + 5f, 64f + 6f, 1500f, 130f);
                sh.color = new Color(0, 0, 0, 0.6f); sh.characterSpacing = 10f;
                var t = UiTheme.Txt(hu, "Title", "HYLAND <color=#B3261E>UNDERWORLD</color>", UiTheme.Role.Title, 104f, 100f, 64f, 1500f, 130f);
                t.characterSpacing = 10f; t.richText = true;

                // sticky note with the tip (game's own label reparented into it)
                var note = UiTheme.NewRect("Sticky", hu);
                note.anchorMin = note.anchorMax = new Vector2(0, 1); note.pivot = new Vector2(0.5f, 0.5f);
                _noteRt = note; note.sizeDelta = new Vector2(400f, 220f); note.anchoredPosition = new Vector2(1440f + 200f, -(660f + 110f)); note.localRotation = Quaternion.Euler(0, 0, 3f);
                _noteShadow = Soft(note, "Shadow", 0.5f, -18f, -10f, 436f, 256f);
                _notePaper = Round(note, "Paper", UiTheme.H("f4dc6c"), 0, 0, 400f, 220f);
                var intel = UiTheme.Txt(note, "Intel", "INTEL", UiTheme.Role.Caption, 16f, 26f, 22f, 300f, 24f);
                intel.color = UiTheme.H("6b4f10"); intel.characterSpacing = 6f;
                var label = ls.LoadingMessageLabel;
                if (label != null)
                {
                    label.transform.SetParent(note, false);
                    UiTheme.TopLeft(label.rectTransform, 25f, 52f, 350f, 150f);
                    UiTheme.Style(label, UiTheme.Role.Body, 26f);
                    label.color = UiTheme.H("2a2418"); label.alignment = TextAlignmentOptions.TopLeft; label.enableWordWrapping = true; label.margin = Vector4.zero;
                    label.fontStyle = FontStyles.Italic;
                    _tip = label;
                }

                var dock = root.Find("Dock");
                if (dock != null)
                {
                    var di = dock.GetComponent<Image>(); if (di != null) di.color = new Color(0, 0, 0, 0);
                    var bg = dock.Find("Background")?.GetComponent<Image>(); if (bg != null) bg.color = bg.color.A(0f);
                }
                var status = ls.LoadStatusLabel;
                if (status != null)
                {
                    UiTheme.Style(status, UiTheme.Role.Caption, 22f);
                    status.alignment = TextAlignmentOptions.BottomRight; status.margin = new Vector4(0, 0, 115f, 40f); status.characterSpacing = 3f;
                    status.color = UiTheme.H("b8a98f");
                }
                UiTheme.Img(hu, "Track", UiTheme.H("2a1c10"), 115f, 1010f, 1690f, 3f);
                _bar = UiTheme.Img(hu, "Bar", UiTheme.Red, 115f, 1010f, 260f, 3f).rectTransform;
                var pro = root.Find("PrologueContainer");
                if (pro != null) foreach (var tt in pro.GetComponentsInChildren<TMP_Text>(true)) UiTheme.Style(tt, UiTheme.Role.Body, tt.fontSize);
                Log.Msg("loading screen restyled (evidence board)");
            }
            catch (Exception e) { Log.Err("LoadingStyle.Apply", e); }
        }

        private static void ResizeNote()
        {
            if (_noteRt == null || _tip == null) return;
            float th = Mathf.Max(30f, _tip.GetPreferredValues(_cur, 350f, 0f).y);
            float h = 52f + th + 26f;
            _noteRt.sizeDelta = new Vector2(400f, h); _noteRt.anchoredPosition = new Vector2(1440f + 200f, -(660f + h / 2f));
            _notePaper.rectTransform.sizeDelta = new Vector2(400f, h); _noteShadow.rectTransform.sizeDelta = new Vector2(436f, h + 36f);
            _tip.rectTransform.sizeDelta = new Vector2(350f, th + 4f);
        }

        internal static void Tick()
        {
            try
            {
                if (_tip == null) { if (Time.frameCount % 120 == 0) Apply(); return; }
                var ls = Il2CppScheduleOne.UI.LoadingScreen.Instance;
                if (ls == null) return;
                bool open = ls.IsOpen;
                if (open && !_wasOpen) { _cur = Tips[Rng.Next(Tips.Length)]; Log.Msg("loading tip: " + _cur); UpdateCards(); UiTheme.InitFonts(null); }
                _wasOpen = open;
                // The game hides child parts, not the root our overlay hangs on, so follow IsOpen ourselves.
                if (_hu != null && _hu.activeSelf != open) _hu.SetActive(open);
                if (!open) return;
                if (_tip.text != _cur) { _tip.text = _cur; ResizeNote(); }
                if (Time.frameCount % 30 == 0 && SavePath() != _boardPath) UpdateCards();
                if (_bar != null) _bar.anchoredPosition = new Vector2(115f + Mathf.PingPong(Time.unscaledTime * 520f, 1430f), _bar.anchoredPosition.y);
            }
            catch (Exception e) { Log.Err("LoadingStyle.Tick", e); }
        }
    }
}