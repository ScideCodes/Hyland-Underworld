using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Product;
using Il2CppTMPro;
using S1API.Console;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 12 (QoL): Price Calculator phone app.
    /// Pick product, quantity, and customer -> shows suggested market range, ingredient cost, net profit,
    /// turf bonus, and realistic customer acceptance odds (using game Customer pricing/counteroffer formulas).
    /// </summary>
    public class PriceCalcApp : PhoneApp
    {
        internal static PriceCalcApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private int _prodIdx, _custIdx = -1, _qty = 3; // _custIdx = -1 -> Walk-in / Any
        private float _askPrice;
        private TMP_Text _prodT, _custT, _qtyT, _askT, _rangeT, _profitT, _acceptT, _noteT;

        protected override string AppName => "HU_PriceCalc";
        protected override string AppTitle => "Price Calc";
        protected override string IconLabel => "Price Calc";
        protected override string IconFileName => "hu_pricecalc.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var bg = UiTheme.H("1D261F"); var fg = UiTheme.Money; var paper = UiTheme.Paper;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float body = Gfx.Cov(Gfx.BoxDist(px, py, 60, 44, 196, 212));
                    float screen = Gfx.Cov(Gfx.BoxDist(px, py, 78, 152, 178, 192));
                    float b1 = Gfx.Cov(Gfx.BoxDist(px, py, 78, 66, 120, 102));
                    float b2 = Gfx.Cov(Gfx.BoxDist(px, py, 136, 66, 178, 102));
                    float b3 = Gfx.Cov(Gfx.BoxDist(px, py, 78, 110, 120, 140));
                    float b4 = Gfx.Cov(Gfx.BoxDist(px, py, 136, 110, 178, 140));
                    var c = Color.Lerp(bg, UiTheme.H("262B32"), body);
                    c = Color.Lerp(c, fg, screen);
                    c = Color.Lerp(c, paper, Mathf.Max(Mathf.Max(b1, b2), Mathf.Max(b3, b4)));
                    t.SetPixel(x, y, c);
                }
            return Gfx.Finish(t);
        }

        private static List<ProductDefinition> AvailableProducts()
        {
            var res = new List<ProductDefinition>();
            if (ProductManager.ListedProducts != null)
                foreach (var p in ProductManager.ListedProducts) if (p != null) res.Add(p);
            if (ProductManager.DiscoveredProducts != null)
                foreach (var p in ProductManager.DiscoveredProducts) if (p != null && !res.Contains(p)) res.Add(p);
            return res;
        }

        private static List<Customer> AvailableCustomers()
        {
            var res = new List<Customer>();
            if (Customer.UnlockedCustomers != null)
                foreach (var c in Customer.UnlockedCustomers) if (c?.NPC != null) res.Add(c);
            return res.OrderBy(c => GameNpcs.FullName(c.NPC)).ToList();
        }

        internal static float IngredientCostPerUnit(ProductDefinition p)
        {
            if (p == null) return 0f;
            foreach (var d in LabContent.DrugList())
            {
                if (string.Equals(p.ID, LabContent.FullId(d.id), StringComparison.OrdinalIgnoreCase))
                    return Mathf.Round(d.price * 0.28f); // rough per-unit precursor cost
            }
            return Mathf.Round(p.MarketValue * 0.22f);
        }

        internal static (float fair, float high, float profit, string acceptLabel, float turfBonus) Evaluate(ProductDefinition prod, int qty, Customer cust, float askTotal)
        {
            if (prod == null) return (0f, 0f, 0f, "NO PRODUCT", 0f);
            float mv = Mathf.Max(5f, prod.MarketValue);
            float listed = prod.Price > 0f ? prod.Price : mv;
            float unitFair = Mathf.Round(mv * 1.15f);
            float unitHigh = Mathf.Round(mv * 1.55f);
            float turfMult = 1f;
            if (cust?.NPC != null)
            {
                turfMult = 1f + TurfMapApp.PriceBonusFor(cust.NPC.Region);
                try
                {
                    float valProp = Customer.GetValueProposition(prod, Mathf.Max(1f, askTotal / Mathf.Max(1, qty)));
                    unitFair = Mathf.Round(mv * (1.05f + 0.15f * Mathf.Clamp01(valProp)));
                    unitHigh = Mathf.Round(mv * 1.65f);
                }
                catch { }
            }
            float fairTotal = unitFair * qty * turfMult;
            float highTotal = unitHigh * qty * turfMult;
            float costTotal = IngredientCostPerUnit(prod) * qty;
            float profit = askTotal - costTotal;

            string accept = "FAIR DEAL (HIGH ACCEPT)";
            if (askTotal <= 0f) askTotal = fairTotal;
            float ratio = askTotal / Mathf.Max(1f, fairTotal);
            if (cust != null)
            {
                try
                {
                    bool sim = cust.EvaluateCounteroffer(prod, qty, askTotal);
                    accept = sim ? "LIKELY ACCEPT (GAME CHECK: YES)" : ratio <= 1.25f ? "BORDERLINE COUNTER" : "LIKELY REJECT (TOO HIGH)";
                }
                catch
                {
                    accept = ratio <= 1.05f ? "LIKELY ACCEPT" : ratio <= 1.25f ? "BORDERLINE" : "LIKELY REJECT";
                }
            }
            else
            {
                accept = ratio <= 1.05f ? "SWEET SPOT (~90%)" : ratio <= 1.28f ? "GREEDY (~55%)" : "OVERPRICED (~15%)";
            }
            return (fairTotal, highTotal, profit, accept, (turfMult - 1f) * 100f);
        }

        protected override void OnCreatedUI(GameObject container)
        {
            try
            {
                UiTheme.InitFonts(null);
                _root = container;
                var crt = container.GetComponent<RectTransform>();
                float W = Mathf.Max(crt.rect.width, 655f), pad = 36f, rw = W - 2 * pad;
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316"); bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                UiTheme.Img(top, "Stripe", UiTheme.Money, 0, 0, W, 4f);
                var tagT = UiTheme.Txt(top, "TagT", "STREET PRICING", UiTheme.Role.Tag, 18f, 0, 0, 180f, 28f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 30f, 170f, 28f);
                tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, 170f, 28f);
                UiTheme.Txt(top, "Title", "PRICE CALCULATOR", UiTheme.Role.Title, 50f, pad, 66f, rw, 58f);

                float y = 148f;
                // Selector rows: Product, Quantity, Customer, Ask Total
                void PickerRow(string cap, out TMP_Text valTxt, Action prev, Action next)
                {
                    UiTheme.Img(top, "Bg_" + cap, UiTheme.H("16181C"), pad, y, rw, 86f);
                    UiTheme.Txt(top, "Cap_" + cap, cap, UiTheme.Role.Caption, 16f, pad + 16f, y + 8f, 220f, 22f);
                    valTxt = UiTheme.Txt(top, "Val_" + cap, "-", UiTheme.Role.Body, 24f, pad + 16f, y + 34f, rw - 140f, 38f);
                    ModSettingsApp.MakeBtn(top, "P_" + cap, "<", UiTheme.H("262930"), UiTheme.Edge, pad + rw - 114f, y + 22f, 44f, 42f, prev);
                    ModSettingsApp.MakeBtn(top, "N_" + cap, ">", UiTheme.H("262930"), UiTheme.Edge, pad + rw - 62f, y + 22f, 44f, 42f, next);
                    y += 98f;
                }

                PickerRow("PRODUCT", out _prodT, () => StepProd(-1), () => StepProd(1));
                PickerRow("QUANTITY", out _qtyT, () => { _qty = Mathf.Max(1, _qty - 1); SyncDefaultAsk(); Refresh(); }, () => { _qty = Mathf.Min(25, _qty + 1); SyncDefaultAsk(); Refresh(); });
                PickerRow("CUSTOMER", out _custT, () => { var cs = AvailableCustomers(); _custIdx = _custIdx < 0 ? cs.Count - 1 : _custIdx - 1; Refresh(); }, () => { var cs = AvailableCustomers(); _custIdx = _custIdx >= cs.Count - 1 ? -1 : _custIdx + 1; Refresh(); });
                PickerRow("ASKING PRICE ($)", out _askT, () => { _askPrice = Mathf.Max(5f, _askPrice - 10f); Refresh(); }, () => { _askPrice += 10f; Refresh(); });

                y += 12f;
                UiTheme.Img(top, "ResBg", UiTheme.H("16181C"), pad, y, rw, 360f);
                UiTheme.Img(top, "ResBar", UiTheme.Money, pad, y, 4f, 360f);
                _rangeT = UiTheme.Txt(top, "Range", "", UiTheme.Role.Body, 24f, pad + 20f, y + 18f, rw - 40f, 64f); _rangeT.enableWordWrapping = true;
                _profitT = UiTheme.Txt(top, "Profit", "", UiTheme.Role.Heading, 30f, pad + 20f, y + 96f, rw - 40f, 48f);
                _acceptT = UiTheme.Txt(top, "Accept", "", UiTheme.Role.Body, 24f, pad + 20f, y + 162f, rw - 40f, 44f);
                _noteT = UiTheme.Txt(top, "Note", "", UiTheme.Role.Muted, 20f, pad + 20f, y + 220f, rw - 40f, 120f); _noteT.enableWordWrapping = true;

                SyncDefaultAsk();
                Refresh();
                Log.Msg("PriceCalcApp UI built");
            }
            catch (Exception e) { Log.Err("PriceCalcApp.OnCreatedUI", e); }
        }

        private void StepProd(int d)
        {
            var prods = AvailableProducts();
            if (prods.Count == 0) return;
            _prodIdx = ((_prodIdx + d) % prods.Count + prods.Count) % prods.Count;
            SyncDefaultAsk();
            Refresh();
        }

        private void SyncDefaultAsk()
        {
            var prods = AvailableProducts();
            if (prods.Count == 0) { _askPrice = 50f; return; }
            var p = prods[Mathf.Clamp(_prodIdx, 0, prods.Count - 1)];
            _askPrice = Mathf.Round(Mathf.Max(5f, p.MarketValue) * _qty * 1.15f);
        }

        internal void Refresh()
        {
            if (_root == null) return;
            var prods = AvailableProducts();
            var custs = AvailableCustomers();
            if (prods.Count == 0)
            {
                _prodT.text = "No discovered products yet";
                _rangeT.text = "Discover or list a product first.";
                _profitT.text = ""; _acceptT.text = ""; _noteT.text = "";
                return;
            }
            var p = prods[Mathf.Clamp(_prodIdx, 0, prods.Count - 1)];
            Customer c = _custIdx >= 0 && _custIdx < custs.Count ? custs[_custIdx] : null;
            if (_askPrice <= 0f) SyncDefaultAsk();
            var (fair, high, profit, accept, turfBonus) = Evaluate(p, _qty, c, _askPrice);

            _prodT.text = $"{p.Name} (MV ${p.MarketValue:F0})";
            _qtyT.text = $"{_qty}x";
            _custT.text = c != null ? $"{GameNpcs.FullName(c.NPC)} ({c.NPC.Region})" : "Walk-in / Any";
            _askT.text = $"${_askPrice:F0}";
            _rangeT.text = $"Suggested: ${fair:F0}  ·  High Push: ${high:F0}" + (turfBonus > 0f ? $"\nTurf Bonus: +{turfBonus:F0}%" : "");
            _profitT.text = $"Net Profit: ${(profit >= 0 ? "+" : "")}{profit:F0}";
            _profitT.color = profit >= 0 ? UiTheme.Money : UiTheme.Red2;
            _acceptT.text = accept;
            _acceptT.color = accept.Contains("REJECT") ? UiTheme.Red2 : accept.Contains("BORDERLINE") || accept.Contains("GREEDY") ? UiTheme.Amber : UiTheme.Money;
            _noteT.text = $"Unit MV: ${p.MarketValue:F0} | Est. cost/unit: ${IngredientCostPerUnit(p):F0} | Listed ask: ${p.Price:F0}/u.";
        }

        internal static void DebugOpen()
        {
            var ph = Il2CppScheduleOne.UI.Phone.Phone.Instance; if (ph == null) return;
            ph.SetIsOpen(true);
            PhoneStyle.Schedule(1.2f, () => { if (Inst == null) return; Inst.OpenApp(); Inst.SyncDefaultAsk(); Inst.Refresh(); });
        }
    }

    public sealed class HuCalcCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_calc";
        public override string CommandDescription => "Price calculator test: hu_calc [drugId qty|open]";
        public override string ExampleUsage => "hu_calc molly 3";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args != null && args.Count > 0 && args[0] == "open") { PriceCalcApp.DebugOpen(); return; }
                string id = args != null && args.Count > 0 ? args[0] : "molly";
                int qty = args != null && args.Count > 1 && int.TryParse(args[1], out var q) ? q : 3;
                var prod = Il2CppScheduleOne.Registry.GetItem("hyland:products/" + id)?.TryCast<ProductDefinition>()
                        ?? Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<ProductDefinition>()
                        ?? ProductManager.ListedProducts.ToArray().FirstOrDefault();
                var cust = Customer.UnlockedCustomers.ToArray().FirstOrDefault();
                float ask = prod != null ? Mathf.Round(prod.MarketValue * qty * 1.15f) : 100f;
                var res = PriceCalcApp.Evaluate(prod, qty, cust, ask);
                Log.Msg($"PriceCalc: prod={prod?.Name} qty={qty} cust={GameNpcs.FullName(cust?.NPC)} ask=${ask:F0} fair=${res.fair:F0} high=${res.high:F0} profit=${res.profit:F0} verdict='{res.acceptLabel}'");
            }
            catch (Exception e) { Log.Err("hu_calc", e); }
        }
    }
}
