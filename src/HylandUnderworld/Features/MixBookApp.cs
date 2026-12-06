using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Product;
using Il2CppTMPro;
using S1API.Console;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 11 (QoL): Mix Recipe Book phone app listing all 73 curated LabMixes + discovered stock mixes,
    /// showing inputs, result name, effects, sell price, "???" for locked mixes, and drug-family filter buttons.
    /// </summary>
    public class MixBookApp : PhoneApp
    {
        internal static MixBookApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private TMP_Text _sum, _filterLbl;
        private Transform _content;
        private RectTransform _contentRt;
        private string _filter = "all";
        private readonly List<(string id, Button btn, Image bg)> _filterBtns = new List<(string, Button, Image)>();

        protected override string AppName => "HU_MixBook";
        protected override string AppTitle => "Mix Book";
        protected override string IconLabel => "Mix Book";
        protected override string IconFileName => "hu_mixbook.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var bg = UiTheme.H("1F242A"); var cover = UiTheme.Amber; var spine = UiTheme.Red;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float page = Gfx.Cov(Gfx.BoxDist(px, py, 64, 52, 196, 204));
                    float sp = Gfx.Cov(Gfx.BoxDist(px, py, 56, 52, 82, 204));
                    float line1 = Gfx.Cov(Gfx.BoxDist(px, py, 98, 134, 176, 150));
                    float line2 = Gfx.Cov(Gfx.BoxDist(px, py, 98, 102, 160, 114));
                    var c = Color.Lerp(bg, UiTheme.Paper, page);
                    c = Color.Lerp(c, spine, sp);
                    c = Color.Lerp(c, cover, Mathf.Max(line1, line2));
                    t.SetPixel(x, y, c);
                }
            return Gfx.Finish(t);
        }

        private static readonly string[] Filters = { "all", "found", "molly", "lean", "crack", "tar", "xanax", "oxy", "ketamine", "blotter", "dmt", "pcp", "stock" };

        protected override void OnCreatedUI(GameObject container)
        {
            try
            {
                UiTheme.InitFonts(null);
                _root = container;
                _filterBtns.Clear();
                var crt = container.GetComponent<RectTransform>();
                float W = Mathf.Max(crt.rect.width, 655f), H = Mathf.Max(crt.rect.height, 1201f), pad = 32f;
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316"); bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                UiTheme.Img(top, "Stripe", UiTheme.Red, 0, 0, W, 4f);
                var tagT = UiTheme.Txt(top, "TagT", "FORMULAS", UiTheme.Role.Tag, 18f, 0, 0, 160f, 28f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 28f, 150f, 28f);
                tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, 150f, 28f);
                UiTheme.Txt(top, "Title", "MIX RECIPE BOOK", UiTheme.Role.Title, 48f, pad, 64f, W - 2 * pad, 56f);
                _sum = UiTheme.Txt(top, "Sum", "", UiTheme.Role.Caption, 18f, pad, 124f, W - 2 * pad, 24f);

                // Filter chip row (2 compact rows of 7 buttons)
                float fx = pad, fy = 156f, bw = 80f, bh = 32f, gap = 6f;
                for (int i = 0; i < Filters.Length; i++)
                {
                    if (i == 7) { fx = pad; fy += bh + 6f; }
                    string f = Filters[i];
                    var btn = ModSettingsApp.MakeBtn(top, "F_" + f, f == "ketamine" ? "KET" : f.ToUpperInvariant(), UiTheme.H("1F2329"), UiTheme.Edge, fx, fy, bw, bh, () => { _filter = f; RebuildList(); });
                    var lbl = btn.GetComponentInChildren<TMP_Text>();
                    if (lbl != null) { lbl.fontSize = 13f; lbl.characterSpacing = 1f; }
                    _filterBtns.Add((f, btn, btn.GetComponent<Image>()));
                    fx += bw + gap;
                }
                _filterLbl = UiTheme.Txt(top, "FL", "", UiTheme.Role.Muted, 16f, pad, fy + 40f, W - 2 * pad, 22f);

                float vy = fy + 68f;
                var view = UiTheme.NewRect("HU_View", top); UiTheme.TopLeft(view, 0, vy, W, H - vy);
                var vimg = view.gameObject.AddComponent<Image>(); vimg.color = Color.white; vimg.raycastTarget = true;
                view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _contentRt = UiTheme.NewRect("Content", view);
                _contentRt.anchorMin = new Vector2(0, 1); _contentRt.anchorMax = new Vector2(0, 1); _contentRt.pivot = new Vector2(0, 1);
                _content = _contentRt;

                var sr = view.gameObject.AddComponent<ScrollRect>();
                sr.content = _contentRt; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f; sr.inertia = true;
                RebuildList();
                Log.Msg("MixBookApp UI built");
            }
            catch (Exception e) { Log.Err("MixBookApp.OnCreatedUI", e); }
        }

        internal sealed class RecipeRow
        {
            public string Parent, Mixer, Name, Effects, DrugKey;
            public float Price;
            public bool Known, Curated;
        }

        internal static List<RecipeRow> BuildCatalog()
        {
            var list = new List<RecipeRow>();
            var pm = NetworkSingleton<ProductManager>.Instance;
            var knownLookup = new Dictionary<string, ProductDefinition>(StringComparer.OrdinalIgnoreCase);
            var pmRecipes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (pm != null)
            {
                foreach (var p in pm.AllProducts)
                    if (p != null && !string.IsNullOrEmpty(p.Name)) knownLookup[p.Name] = p;
                if (pm.mixRecipes != null)
                {
                    foreach (var r in pm.mixRecipes)
                    {
                        if (r?.Product?.Item == null || r.Ingredients == null || r.Ingredients.Count < 2) continue;
                        pmRecipes.Add(r.Product.Item.Name);
                    }
                }
            }

            // 1. All 73 curated Lab mixes
            var curatedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in LabMixes.AllCuratedMixes)
            {
                curatedNames.Add(m.name);
                bool known = knownLookup.TryGetValue(m.name, out var prod) && (ProductManager.DiscoveredProducts.Contains(prod) || pmRecipes.Contains(m.name));
                string fx = prod?.Properties != null && prod.Properties.Count > 0
                    ? string.Join(", ", prod.Properties.ToArray().Select(x => x.Name))
                    : "-";
                string family = RootDrugOf(m.parent);
                list.Add(new RecipeRow
                {
                    Parent = m.parent,
                    Mixer = m.mixer,
                    Name = m.name,
                    Effects = fx,
                    Price = prod != null ? prod.Price : 0f,
                    Known = known,
                    Curated = true,
                    DrugKey = family
                });
            }

            // 2. Discovered stock recipes not already in curated list
            if (pm?.mixRecipes != null)
            {
                foreach (var r in pm.mixRecipes)
                {
                    if (r?.Product?.Item == null || curatedNames.Contains(r.Product.Item.Name)) continue;
                    var outProd = r.Product.Item.TryCast<ProductDefinition>();
                    string fx = outProd?.Properties != null && outProd.Properties.Count > 0
                        ? string.Join(", ", outProd.Properties.ToArray().Select(x => x.Name))
                        : "-";
                    string ingA = r.Ingredients?.Count > 0 ? r.Ingredients[0]?.Item?.Name ?? "?" : "?";
                    string ingB = r.Ingredients?.Count > 1 ? r.Ingredients[1]?.Item?.Name ?? "?" : "?";
                    list.Add(new RecipeRow
                    {
                        Parent = ingA,
                        Mixer = ingB,
                        Name = r.Product.Item.Name,
                        Effects = fx,
                        Price = outProd != null ? outProd.Price : 0f,
                        Known = true,
                        Curated = false,
                        DrugKey = "stock"
                    });
                }
            }
            return list;
        }

        private static string RootDrugOf(string parent)
        {
            string cur = parent;
            for (int depth = 0; depth < 4; depth++)
            {
                var found = LabMixes.AllCuratedMixes.FirstOrDefault(x => x.name.Equals(cur, StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrEmpty(found.parent)) return cur.ToLowerInvariant();
                cur = found.parent;
            }
            return cur.ToLowerInvariant();
        }

        internal void RebuildList()
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);

            foreach (var (id, _, bg) in _filterBtns)
                if (bg != null) bg.color = id == _filter ? UiTheme.Red : UiTheme.H("1F2329");

            var all = BuildCatalog();
            int knownCnt = all.Count(x => x.Known);
            var filtered = all.Where(x => _filter == "all" || (_filter == "found" && x.Known) || x.DrugKey == _filter).ToList();
            if (_sum != null) _sum.text = $"{knownCnt} OF {all.Count} DISCOVERED · SHOWING {filtered.Count}";
            if (_filterLbl != null) _filterLbl.text = $"Filter: {_filter.ToUpperInvariant()}";

            float W = 655f, pad = 32f, rw = W - 2 * pad, y = 6f;
            if (filtered.Count == 0)
            {
                UiTheme.Img(_content, "EmptyBg", UiTheme.H("16181C"), pad, y, rw, 110f);
                var et = UiTheme.Txt(_content, "Empty", _filter == "found" ? "No mixes discovered yet. Use a Mixing Station to unlock formulas." : "No formulas match this filter.", UiTheme.Role.Muted, 22f, pad + 20f, y + 26f, rw - 40f, 64f);
                et.enableWordWrapping = true;
                y += 120f;
            }
            else
            {
                foreach (var r in filtered.Take(80))
                {
                    UiTheme.Img(_content, "Bg", UiTheme.H("16181C"), pad, y, rw, 102f);
                    UiTheme.Img(_content, "Bar", r.Known ? UiTheme.Amber : UiTheme.Edge, pad, y, 4f, 102f);
                    string title = r.Known ? r.Name : "???";
                    var nt = UiTheme.Txt(_content, "N", title, UiTheme.Role.Body, 25f, pad + 16f, y + 8f, rw - 130f, 32f);
                    nt.color = r.Known ? UiTheme.Paper : UiTheme.Muted;
                    if (r.Known && r.Price > 0f)
                        UiTheme.Txt(_content, "P", $"${r.Price:F0}", UiTheme.Role.Heading, 24f, pad + rw - 115f, y + 8f, 100f, 32f, TextAlignmentOptions.TopRight).color = UiTheme.Money;
                    string recipeTxt = r.Known ? $"{r.Parent} + {r.Mixer}" : $"{(LabContent.IsUnlocked(r.DrugKey) ? r.Parent : "Locked Drug")} + {r.Mixer}";
                    var rt = UiTheme.Txt(_content, "R", recipeTxt, UiTheme.Role.Caption, 18f, pad + 16f, y + 42f, rw - 32f, 24f);
                    rt.color = UiTheme.Amber.A(r.Known ? 1f : 0.75f);
                    string subTxt = r.Known ? $"Effects: {r.Effects}" : "Mix in a Mixing Station to discover";
                    var st = UiTheme.Txt(_content, "S", subTxt, UiTheme.Role.Muted, 17f, pad + 16f, y + 68f, rw - 32f, 26f);
                    st.overflowMode = TextOverflowModes.Ellipsis;
                    y += 110f;
                }
            }
            _contentRt.sizeDelta = new Vector2(W, y + 18f);
        }

        internal static void DebugOpen(string filter = "all")
        {
            var ph = Il2CppScheduleOne.UI.Phone.Phone.Instance; if (ph == null) return;
            ph.SetIsOpen(true);
            PhoneStyle.Schedule(1.2f, () => { if (Inst == null) return; Inst._filter = filter; Inst.OpenApp(); Inst.RebuildList(); });
        }
    }

    public sealed class HuMixBookCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_mixbook";
        public override string CommandDescription => "Mix recipe book debug: hu_mixbook [list|open <filter>]";
        public override string ExampleUsage => "hu_mixbook list";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args != null && args.Count > 0 && args[0] == "open") { MixBookApp.DebugOpen(args.Count > 1 ? args[1] : "all"); return; }
                var cat = MixBookApp.BuildCatalog();
                Log.Msg($"MixBook: {cat.Count(x => x.Known)}/{cat.Count} discovered (curated={cat.Count(x => x.Curated)}, stock={cat.Count(x => !x.Curated)})");
            }
            catch (Exception e) { Log.Err("hu_mixbook", e); }
        }
    }
}
