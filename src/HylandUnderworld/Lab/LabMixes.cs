using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Effects;
using Il2CppScheduleOne.Effects.MixMaps;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.UI;
using S1API.Console;
using S1API.Lifecycle;
using S1API.Products;
using UnityEngine;
using PM = Il2CppScheduleOne.Product.ProductManager;
using NativeProduct = Il2CppScheduleOne.Product.ProductDefinition;
using SProp = S1API.Properties.Property;
using SDrug = S1API.Products.DrugType;
using FxList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>;

namespace HylandUnderworld
{
    /// <summary>
    /// Mixing for the Lab drugs in the stock Mixing Station.
    /// Path: S1API ProductMixingProfile per drug kind (the S1API patch on ProductManager.FinishAndNameMix RPC creates the mix product,
    /// registers it for save/net and applies the kind presentation profile). On top of that:
    ///  - ProductManager.GetMixerMap returns a stock map for the MDMA/Heroin native types (vanilla has none, mixing would NRE);
    ///  - S1API's native-type check is satisfied for those products (context set around the FinishAndNameMix RPC logic);
    ///  - curated names (the output factory) + a few reactions scoped to Drug=MDMA/Heroin (never touches stock weed/meth/coke/shrooms);
    ///  - the stock naming screen is prefilled with the curated name and locked.
    /// Everything runs inside the game's own networked FinishAndNameMix RPC (same args on every peer), so it is deterministic in co-op.
    /// </summary>
    internal static class LabMixes
    {
        const string Ns = "hyland";
        const string P = "hyland:products/";
        const int MaxName = 18;

        // drug -> (mixer map for colour/native check, tint the 3D model by the mix colour). Tint replaces model colour, so only near-white drugs get it.
        static readonly Dictionary<string, (ProductMixingMap map, bool tint)> Profiles = new Dictionary<string, (ProductMixingMap, bool)>
        {
            ["molly"] = (ProductMixingMap.Methamphetamine, false), ["xanax"] = (ProductMixingMap.Methamphetamine, true),
            ["ketamine"] = (ProductMixingMap.Methamphetamine, true), ["blotter"] = (ProductMixingMap.Methamphetamine, false),
            ["dmt"] = (ProductMixingMap.Methamphetamine, false), ["pcp"] = (ProductMixingMap.Methamphetamine, true),
            ["tar"] = (ProductMixingMap.Cocaine, false), ["oxy"] = (ProductMixingMap.Cocaine, false),
            ["lean"] = (ProductMixingMap.Cocaine, false), ["crack"] = (ProductMixingMap.Cocaine, true),
        };

        // (parent, mixer, name). parent = drug id, or the name of another curated mix (two-step chain). Names: letters and spaces only (naming screen validation), <= 18 chars.
        static readonly (string parent, string mixer, string name)[] Mixes =
        {
            ("molly","energydrink","Rave Fuel"), ("molly","addy","Club Epiphany"), ("molly","viagor","Backseat Romance"),
            ("molly","chili","Hot Crown"), ("molly","paracetamol","Back Alley Waltz"), ("molly","donut","Glazed Crown"),
            ("tar","gasoline","Tailpipe Black"), ("tar","motoroil","Crankcase Lullaby"), ("tar","megabean","Harbor Fog"),
            ("tar","cuke","Dead Heat"), ("tar","horsesemen","Long Goodnight"), ("tar","paracetamol","Ghost Ledger"),
            ("blotter","addy","Midnight Professor"), ("blotter","cuke","Wide Awake Dream"), ("blotter","banana","Monkey Mind"),
            ("blotter","chili","Ember Print"), ("blotter","megabean","Slow Fog Print"), ("blotter","donut","Glazed Spiral"),
            ("ketamine","energydrink","Hole Runner"), ("ketamine","addy","Cold Spoon Genius"), ("ketamine","mouthwash","Minty Void"),
            ("ketamine","gasoline","Hazmat Dream"), ("ketamine","iodine","Medicine Cabinet"), ("ketamine","paracetamol","Silent Hole"),
            ("xanax","banana","Monkey Bars"), ("xanax","addy","Finals Week"), ("xanax","donut","Sleepy Glaze"),
            ("xanax","paracetamol","Pharmacy Ghost"), ("xanax","cuke","Lazy Wire"), ("xanax","mouthwash","Mint Condition"),
            ("oxy","energydrink","Blue Thunder"), ("oxy","gasoline","Garage Blue"), ("oxy","chili","Blue Flame"),
            ("oxy","paracetamol","Counterfeit Thirty"), ("oxy","megabean","Cobalt Fog"), ("oxy","motoroil","Slick Thirty"),
            ("lean","banana","Purple Smoothie"), ("lean","donut","Syrup Sundae"), ("lean","energydrink","Grape Rocket"),
            ("lean","chili","Red Hot Purple"), ("lean","gasoline","Gas Station Purple"), ("lean","addy","Overthinker Cup"),
            ("crack","gasoline","Back Alley Inferno"), ("crack","flumedicine","Soft Landing"), ("crack","paracetamol","Ghost Rock"),
            ("crack","megabean","Smoke Screen"), ("crack","motoroil","Slick Rock"), ("crack","mouthwash","Clean Pipe"),
            ("dmt","addy","Elf Seminar"), ("dmt","energydrink","Hyperspace Express"), ("dmt","banana","Jungle Telegram"),
            ("dmt","megabean","Cloud Temple"), ("dmt","chili","Burning Bush"), ("dmt","viagor","Fever Dream"),
            ("pcp","gasoline","Embalmers Special"), ("pcp","flumedicine","Slow Rage"), ("pcp","mouthwash","Clean Break"),
            ("pcp","paracetamol","Sleepwalker"), ("pcp","chili","Fire Angel"), ("pcp","cuke","Wired Angel"),
            // two-step chains (parent is a curated mix name)
            ("Rave Fuel","viagor","Afterparty Fever"), ("Rave Fuel","addy","Strobe Prophet"),
            ("Purple Smoothie","donut","Sundae Smoothie"), ("Purple Smoothie","chili","Hot Plum Wine"),
            ("Back Alley Inferno","megabean","Black Smoke Parade"), ("Back Alley Inferno","paracetamol","Arson Report"),
            ("Embalmers Special","megabean","Morgue Fog"), ("Tailpipe Black","addy","Autopsy Poetry"),
            ("Cold Spoon Genius","gasoline","Mad Scientist"), ("Midnight Professor","energydrink","Deans List"),
            ("Monkey Bars","donut","Zoo Keeper"), ("Blue Thunder","viagor","Counterfeit Storm"), ("Elf Seminar","banana","Elf Field Trip"),
        };

        static readonly string[] StockMixers = { "addy", "banana", "chili", "cuke", "donut", "energydrink", "flumedicine", "gasoline", "horsesemen", "iodine", "megabean", "motoroil", "mouthwash", "paracetamol", "viagor" };

        static Dictionary<(string, string), string> _table;
        static bool _inited, _profilesDone, _rulesDone;

        // context for the FinishAndNameMix RPC currently executing (single-threaded, set/cleared by the patch below)
        internal static string CtxSource, CtxIngredient;
        internal static SDrug? CtxNative;

        static Dictionary<(string, string), string> Table =>
            _table ??= Mixes.ToDictionary(m => (m.parent.ToLowerInvariant(), m.mixer), m => m.name);

        internal static IReadOnlyList<(string parent, string mixer, string name)> AllCuratedMixes => Mixes;

        // ---------------- registration ----------------

        /// <summary>Call once at mod init, right after LabContent.Init() (it subscribes to GameLifecycle.OnPreLoad after LabContent's handler).</summary>
        internal static void Init()
        {
            if (_inited) return; _inited = true;
            try
            {
                Validate();
                PatchNativeType();
                LabMixRestore.Init();
                GameLifecycle.OnPreLoad += () => { try { PreLoad(); } catch (Exception e) { Log.Err("LabMixes.PreLoad", e); } };
                Log.Msg($"LabMixes: Init ({Mixes.Length} curated mixes, {Mixes.Count(m => Profiles.ContainsKey(m.parent))} single-step, {Mixes.Count(m => !Profiles.ContainsKey(m.parent))} chains)");
            }
            catch (Exception e) { Log.Err("LabMixes.Init", e); }
        }

        static void Validate()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in Mixes)
            {
                if (!names.Add(m.name)) Log.Warn("LabMixes: duplicate mix name " + m.name);
                if (m.name.Length > MaxName || m.name.Any(c => !char.IsLetter(c) && c != ' ')) Log.Warn("LabMixes: name not safe for the naming screen: " + m.name);
                if (!Profiles.ContainsKey(m.parent) && !Mixes.Any(x => x.name == m.parent)) Log.Warn("LabMixes: unknown parent " + m.parent);
                if (!StockMixers.Contains(m.mixer)) Log.Warn("LabMixes: unknown mixer " + m.mixer);
            }
        }

        static void PreLoad()
        {
            if (_profilesDone) return;
            _profilesDone = true;
            int ok = 0;
            foreach (var kv in Profiles)
            {
                try
                {
                    var kind = ProductKindRegistry.Get($"{Ns}:{kv.Key}");
                    if (kind == null) { Log.Warn("LabMixes: no product kind for " + kv.Key); continue; }
                    var b = new ProductMixingProfileBuilder(kind).WithMixerMap(kv.Value.map).WithOutputFactory(Factory).WithOutputFactoryCompatibility($"{Ns}:mixnames", 1);
                    if (kv.Value.tint) b = b.WithPropertyColorMixing();
                    b.Build();
                    RegisterKindLook(kind, kv.Key);
                    ok++;
                    Log.Msg($"LabMixes: profile {kind.Id} map={kv.Value.map} tint={kv.Value.tint}");
                }
                catch (Exception e) { Log.Err("LabMixes profile " + kv.Key, e); }
            }
            AddRules();
            Log.Msg($"LabMixes: registered {ok}/{Profiles.Count} mixing profiles");
        }

        // Mixes are new product ids, so they need a kind-level presentation (LabContent registered per product id only): same model/icon as the base drug.
        static void RegisterKindLook(ProductKind kind, string did)
        {
            var pb = new ProductPresentationProfileBuilder()
                .WithLooseVisual(() => LabArt.Model(did)).WithStoredVisual(() => LabArt.Model(did))
                .WithHeldVisual(() => LabArt.Model(did), did is "lean" or "pcp"
                    ? new ProductPresentationTransform(new Vector3(-.06f, .06f, 0f), new Vector3(0, 0, 90), Vector3.one * .18f)
                    : new ProductPresentationTransform(Vector3.zero, Vector3.zero, Vector3.one * .55f));
            pb = LabArt.Icon(did) != null ? pb.WithIcon(() => LabArt.Icon(did)) : pb.WithGeneratedIconFromLooseVisual(256);
            ProductPresentationProfileRegistry.RegisterForProductKind(Ns, kind, pb.Build());
        }

        // Hand-designed reactions. Scoped to Drug=MDMA / Heroin, which only Lab drugs use, so stock mixing is untouched.
        static void AddRules()
        {
            if (_rulesDone) return; _rulesDone = true;
            try
            {
                MixReactions.AddRule(SProp.Athletic, SProp.Euphoric, SProp.Electrifying, SDrug.MDMA);        // Rave Fuel
                MixReactions.AddRule(SProp.Athletic, SProp.Euphoric, SProp.Electrifying, SDrug.Heroin);      // Blue Thunder
                MixReactions.AddRule(SProp.ThoughtProvoking, SProp.Disorienting, SProp.Focused, SDrug.MDMA); // Midnight Professor, Cold Spoon Genius, Elf Seminar
                MixReactions.AddRule(SProp.Toxic, SProp.Paranoia, SProp.Zombifying, SDrug.MDMA);             // Embalmers Special
                MixReactions.AddRule(SProp.Spicy, SProp.Schizophrenic, SProp.Electrifying, SDrug.MDMA);      // Fire Angel, Burning Bush
                MixReactions.AddRule(SProp.Energizing, SProp.Sedating, SProp.Euphoric, SDrug.Heroin);        // Dead Heat (speedball)
                Log.Msg("LabMixes: 6 reactions registered (MDMA/Heroin only)");
            }
            catch (Exception e) { Log.Err("LabMixes.AddRules", e); }
        }

        /// <summary>S1API output factory: curated name when (source, mixer) is in the table, else the player's typed name. Price = native value of the mixed properties.</summary>
        static ProductMixingOutputDefinition Factory(ProductMixingOutput o)
        {
            string name = o.MixName;
            try
            {
                var c = Curated(o.SourceProductId, CtxIngredient);
                if (c != null) { name = c; Log.Msg($"LabMixes: curated '{c}' for {o.SourceProductId} + {CtxIngredient}"); }
            }
            catch (Exception e) { Log.Err("LabMixes.Factory", e); }
            float price = Mathf.Clamp(o.CalculateNativeValue(o.SourcePrice), 1f, 999f);
            return new ProductMixingOutputDefinition(name, o.SourceKind, price);
        }

        // ---------------- lookup ----------------

        static string KeyOf(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return null;
            if (productId.StartsWith(P, StringComparison.OrdinalIgnoreCase)) return productId.Substring(P.Length).ToLowerInvariant();
            if (!productId.StartsWith(Ns + ":", StringComparison.OrdinalIgnoreCase)) return null;
            return Registry.GetItem(productId)?.Name?.ToLowerInvariant(); // generated mix: parent chain key is its (curated) name
        }

        internal static string Curated(string productId, string ingredientId)
        {
            var k = KeyOf(productId);
            if (k == null || string.IsNullOrEmpty(ingredientId)) return null;
            return Table.TryGetValue((k, ingredientId.ToLowerInvariant()), out var n) ? n : null;
        }

        // ---------------- native-type bridge ----------------

        static void PatchNativeType()
        {
            var t = typeof(ProductMixingProfile).Assembly.GetType("S1API.Internal.Products.ProductMixingMapContract");
            var m = t == null ? null : AccessTools.Method(t, "GetNativeDrugType");
            if (m == null) { Log.Warn("LabMixes: S1API ProductMixingMapContract.GetNativeDrugType not found; MDMA/Heroin drugs cannot be mixed"); return; }
            new HarmonyLib.Harmony("hu.labmixes").Patch(m, postfix: new HarmonyMethod(typeof(NativeTypePatch), nameof(NativeTypePatch.Postfix)));
            Log.Msg("LabMixes: native-type bridge patched");
        }

        internal static class NativeTypePatch
        {
            // S1API requires product native type == the profile map's native type; our MDMA/Heroin products report their own type while the context is set.
            public static void Postfix(ref SDrug __result) { if (CtxNative.HasValue) __result = CtxNative.Value; }
        }

        // ---------------- world ----------------

        /// <summary>Call from the world-loaded hook (after LabContent/LabArt). Logs a health check.</summary>
        internal static void OnWorldLoaded()
        {
            try
            {
                var pm = NetworkSingleton<PM>.Instance;
                bool mdma = pm != null && pm.GetMixerMap(EDrugType.MDMA) != null, her = pm != null && pm.GetMixerMap(EDrugType.Heroin) != null;
                int mixers = StockMixers.Count(id => MixerProp(id) != null);
                int profiles = Profiles.Keys.Count(k => ProductKindRegistry.Get($"{Ns}:{k}") is ProductKind kd && ProductMixingProfiles.Get(kd) != null);
                Log.Msg($"LabMixes: world check mixerMap MDMA={(mdma ? "ok" : "MISSING")} Heroin={(her ? "ok" : "MISSING")} stockMixers={mixers}/{StockMixers.Length} profiles={profiles}/{Profiles.Count} curated={Mixes.Length}");
            }
            catch (Exception e) { Log.Err("LabMixes.OnWorldLoaded", e); }
        }

        // ---------------- simulation (console) ----------------

        static Effect MixerProp(string id)
        {
            var d = Registry.GetItem(id)?.TryCast<PropertyItemDefinition>();
            return d != null && d.Properties != null && d.Properties.Count > 0 ? d.Properties[0] : null;
        }

        static string Fx(FxList l) { var sb = new StringBuilder(); for (int i = 0; i < l.Count; i++) sb.Append(i > 0 ? ", " : "").Append(l[i].Name); return sb.ToString(); }
        static FxList Copy(FxList l) { var c = new FxList(); for (int i = 0; i < l.Count; i++) c.Add(l[i]); return c; }

        /// <summary>Mix props of a drug (or curated mix name) with a mixer through the game's own calculator. Returns null + error on failure.</summary>
        static FxList Eval(string parent, string mixer, out string root, out EDrugType dt, out float basePrice, out string err)
        {
            err = null; root = null; dt = EDrugType.MDMA; basePrice = 0;
            var chain = Mixes.FirstOrDefault(m => m.name.Equals(parent, StringComparison.OrdinalIgnoreCase));
            FxList cur;
            if (chain.name != null)
            {
                cur = Eval(chain.parent, chain.mixer, out root, out dt, out basePrice, out err);
                if (cur == null) return null;
            }
            else
            {
                root = parent.ToLowerInvariant();
                var def = Registry.GetItem(LabContent.IsDrug(root) ? LabContent.FullId(root) : root)?.TryCast<NativeProduct>();
                if (def == null) { err = "unknown drug " + parent; return null; }
                dt = def.DrugType; basePrice = def.BasePrice; cur = Copy(def.TryCast<PropertyItemDefinition>().Properties);
            }
            if (mixer == null) return cur;
            var mp = MixerProp(mixer);
            if (mp == null) { err = "unknown mixer " + mixer; return null; }
            try { return EffectMixCalculator.MixProperties(cur, mp, dt); }
            catch (Exception e) { err = "MixProperties failed: " + e.Message; return null; }
        }

        static string Describe(string parent, string mixer, string name)
        {
            var res = Eval(parent, mixer, out var root, out var dt, out var bp, out var err);
            if (res == null) return $"{parent} + {mixer} = {name}  [{err}]";
            var before = Eval(parent, null, out _, out _, out _, out _);
            bool same = before != null && before.Count == res.Count && Enumerable.Range(0, res.Count).All(i => before[i].ID == res[i].ID);
            float v0 = before == null ? 0 : PM.CalculateProductValue(bp, before), v1 = PM.CalculateProductValue(bp, res);
            return $"{parent} + {mixer} = {name}  [{Fx(res)}] value {v0:0}->{v1:0} native={dt}{(same ? "  NO CHANGE: game reuses the base product" : "")}";
        }

        internal static void List()
        {
            Log.Msg($"LabMixes: {Mixes.Length} curated mixes; mixers: {string.Join(", ", StockMixers.Select(m => m + "(" + (MixerProp(m)?.Name ?? "?") + ")"))}");
            foreach (var m in Mixes) { try { Log.Msg("LabMixes: " + Describe(m.parent, m.mixer, m.name)); } catch (Exception e) { Log.Msg($"LabMixes: {m.parent} + {m.mixer} = {m.name} [error {e.Message}]"); } }
        }

        internal static void Test(string drug, string mixer, string mixer2)
        {
            string name = null; string key = drug;
            if (Table.TryGetValue((drug.ToLowerInvariant(), mixer), out name)) { }
            if (mixer2 != null)
            {
                if (name == null) { Log.Msg($"LabMixes: no curated first step {drug} + {mixer}; test the chain with the curated parent name"); return; }
                key = name; mixer = mixer2; Table.TryGetValue((name.ToLowerInvariant(), mixer2), out name);
                drug = key;
            }
            Log.Msg("LabMixes: test " + Describe(drug, mixer, name ?? "(no curated name: player names it)"));
        }

        // ---------------- patches ----------------

        [HarmonyPatch(typeof(MultiTypeVisualsSetter), nameof(MultiTypeVisualsSetter.ApplyVisuals), typeof(NativeProduct))]
        internal static class DiscoveryVisualMapPatch
        {
            static bool Prefix(MultiTypeVisualsSetter __instance, NativeProduct product)
            {
                if (product == null || product.ID?.StartsWith("hyland:", StringComparison.Ordinal) != true) return true;
                string fallback = product.DrugType == EDrugType.MDMA ? "meth" : product.DrugType == EDrugType.Heroin ? "cocaine" : null;
                if (fallback == null) return true;
                var definition = Registry.GetItem(fallback)?.TryCast<NativeProduct>();
                ProductVisualsSetter target = fallback == "meth" ? __instance.MethVisuals : __instance.CocaineVisuals;
                if (definition == null || target == null) throw new InvalidOperationException("Missing discovery visual scaffold: " + fallback);
                // Native discovery dispatch has no MDMA/Heroin branch; S1API replaces this scaffold with the custom model afterward.
                foreach (var visual in new ProductVisualsSetter[] { __instance.WeedVisuals, __instance.MethVisuals, __instance.CocaineVisuals, __instance.ShroomVisuals })
                    if (visual?.VisualsContainer != null) visual.VisualsContainer.gameObject.SetActive(false);
                target.ApplyVisuals(definition);
                Log.Msg("LabMixes: discovery visual scaffold " + product.ID + " -> " + fallback);
                return false;
            }
        }

        [HarmonyPatch(typeof(PM), nameof(PM.GetMixerMap))]
        internal static class MixerMapPatch
        {
            // vanilla has maps for weed/meth/coke/shrooms only
            static bool Prefix(PM __instance, EDrugType type, ref MixerMap __result)
            {
                if (type == EDrugType.MDMA) __result = __instance.MethMixMap;
                else if (type == EDrugType.Heroin) __result = __instance.CokeMixMap;
                else return true;
                return __result == null;
            }
        }

        [HarmonyPatch(typeof(PM), nameof(PM.RpcLogic___FinishAndNameMix_4237212381))]
        internal static class FinishMixContextPatch
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix(string productID, string ingredientID)
            {
                CtxSource = productID; CtxIngredient = ingredientID; CtxNative = null;
                try
                {
                    if (productID == null || !productID.StartsWith(Ns + ":", StringComparison.OrdinalIgnoreCase)) return;
                    var d = Registry.GetItem(productID)?.TryCast<NativeProduct>();
                    if (d != null && (d.DrugType == EDrugType.MDMA || d.DrugType == EDrugType.Heroin)) CtxNative = (SDrug)(int)d.DrugType;
                }
                catch (Exception e) { Log.Err("LabMixes.Prefix", e); }
            }

            [HarmonyFinalizer]
            static void Finalizer() { CtxSource = null; CtxIngredient = null; CtxNative = null; }
        }

        // Naming screen: prefill + lock the curated name so what you see is what the product is called.
        static bool _screenLocked;

        [HarmonyPatch(typeof(NewMixScreen), nameof(NewMixScreen.Open))]
        internal static class NewMixOpenPatch
        {
            // GenerateUniqueName reads the drug type; give MDMA/Heroin a drug type the stock name libraries know
            static void Prefix(ref EDrugType drugType)
            {
                if (drugType == EDrugType.MDMA) drugType = EDrugType.Methamphetamine;
                else if (drugType == EDrugType.Heroin) drugType = EDrugType.Cocaine;
            }

            static void Postfix(NewMixScreen __instance)
            {
                try
                {
                    var op = NetworkSingleton<PM>.Instance?.CurrentMixOperation;
                    string name = op == null ? null : Curated(op.ProductID, op.IngredientID);
                    if (name == null) // the pending op is not set yet when the screen opens: use the station's running mix
                    {
                        var sop = Singleton<Il2CppScheduleOne.UI.Stations.MixingStationInterface>.Instance?.Station?.CurrentMixOperation;
                        Log.Msg($"LabMixes: naming screen open, PM op={(op == null ? "null" : op.ProductID)}, station op={(sop == null ? "null" : sop.ProductID + "+" + sop.IngredientID)}");
                        if (sop != null) name = Curated(sop.ProductID, sop.IngredientID);
                    }
                    if (__instance.nameInputField == null) return;
                    if (name == null) { _screenLocked = false; __instance.nameInputField.interactable = true; return; } // Close() may be inlined natively, so a previous curated lock can leak into a stock mix
                    __instance.nameInputField.text = name;
                    __instance.nameInputField.interactable = false;
                    _screenLocked = true;
                    Log.Msg($"LabMixes: naming screen prefilled '{name}'");
                }
                catch (Exception e) { Log.Err("LabMixes.NewMixOpen", e); }
            }
        }

        [HarmonyPatch(typeof(NewMixScreen), nameof(NewMixScreen.RandomizeButtonClicked))]
        internal static class NewMixRandomPatch { static bool Prefix() => !_screenLocked; }

        [HarmonyPatch(typeof(NewMixScreen), nameof(NewMixScreen.Close))]
        internal static class NewMixClosePatch
        {
            static void Postfix(NewMixScreen __instance)
            {
                if (!_screenLocked) return;
                _screenLocked = false;
                try { if (__instance.nameInputField != null) __instance.nameInputField.interactable = true; } catch { }
            }
        }
    }

    public sealed class HuMixCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_mix";
        public override string CommandDescription => "Lab mixes: hu_mix list | hu_mix test <drug> <mixer> [mixer2] (reports the mix result and curated name, no station needed)";
        public override string ExampleUsage => "hu_mix test molly energydrink";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count == 0 || args[0] == "list") { LabMixes.List(); return; }
                if (args[0] == "test" && args.Count >= 3) { LabMixes.Test(args[1], args[2].ToLowerInvariant(), args.Count > 3 ? args[3].ToLowerInvariant() : null); return; }
                Log.Msg("Usage: hu_mix list | hu_mix test <drug> <mixer> [mixer2]");
            }
            catch (Exception e) { Log.Err("hu_mix", e); }
        }
    }
}
