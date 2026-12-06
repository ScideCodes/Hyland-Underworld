using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Items;
using S1API.Lifecycle;
using S1API.Products;
using S1API.Properties;
using S1API.Properties.Tokens;
using S1API.Shops;
using S1API.Stations;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Lab content: 3 drugs, ingredients, recipes, machines. Registered via GameLifecycle (see Init).</summary>
    internal static class LabContent
    {
        // false = everything available from the start. true = drugs wait for Unlock(id).
        internal const bool Gated = true; // drugs unlock in play: chemist job, one per act (PlugNpcs), Sable sells formulas
        const string Ns = "hyland";

        sealed class Drug
        {
            public string Id, Name, Desc; public DrugType Compat; public float Price, Addict; public S1API.Properties.Interfaces.PropertyBase[] Props;
            public (string item, int qty)[] Inputs; public int Yield; public Color Liquid; public int CookMin;
            public CustomProductDefinition Def; public ChemistryStationRecipe Recipe;
        }
        sealed class Ingr { public string Id, Name, Desc; public float Price; public string Drug; }
        sealed class Machine { public string Id, Name, Desc, Donor; public float Price; public Color Tint; }

        static readonly Drug[] Drugs =
        {
            new Drug { Id="molly", Name="Molly", Desc="Pressed party pills stamped with a little crown. Everybody in the room loves everybody, for about six hours.",
                Compat=DrugType.MDMA, Price=95f, Addict=0.25f, Props=new[]{Property.Euphoric, Property.Energizing},
                Inputs=new[]{("hyland:safrole_oil",1),("hyland:pill_binder",1)}, Yield=4, Liquid=new Color(0.95f,0.45f,0.8f,1f), CookMin=8 },
            new Drug { Id="tar", Name="Black Tar", Desc="Sticky, bitter and brown-black. The kind of calm that costs more than it says on the label.",
                Compat=DrugType.Heroin, Price=190f, Addict=0.75f, Props=new[]{Property.Sedating, Property.Calming},
                Inputs=new[]{("hyland:morphine_base",1),("hyland:acetic_anhydride",1)}, Yield=3, Liquid=new Color(0.12f,0.08f,0.05f,1f), CookMin=12 },
            new Drug { Id="blotter", Name="Blotter", Desc="Perforated paper tabs with a tiny print on each. The room starts to breathe around hour one.",
                Compat=DrugType.MDMA, Price=120f, Addict=0.1f, Props=new[]{Property.Disorienting, Property.Euphoric},
                Inputs=new[]{("hyland:ergot_extract",1),("hyland:blotter_paper",1)}, Yield=6, Liquid=new Color(0.45f,0.3f,0.9f,1f), CookMin=10 },
            new Drug { Id="ketamine", Name="Ket", Desc="Horse tranquilizer in a baggie. You'll swear the floor is a long way down.",
                Compat=DrugType.MDMA, Price=110f, Addict=0.3f, Props=new[]{Property.Sedating, Property.Disorienting, Property.Foggy},
                Inputs=new[]{("hyland:ketamine_powder",1),("hyland:saline_solution",1)}, Yield=4, Liquid=new Color(0.85f,0.85f,0.75f,1f), CookMin=9 },
            new Drug { Id="xanax", Name="Xanax", Desc="White bars scored in four. Pharmacy-grade calm, no pharmacy.",
                Compat=DrugType.MDMA, Price=70f, Addict=0.55f, Props=new[]{Property.Calming, Property.Sedating},
                Inputs=new[]{("hyland:alprazolam_powder",1),("hyland:pill_binder",1)}, Yield=5, Liquid=new Color(0.9f,0.9f,0.9f,1f), CookMin=8 },
            new Drug { Id="oxy", Name="Oxy", Desc="Little blue thirties, pressed in a garage. Painkiller is the polite word.",
                Compat=DrugType.Heroin, Price=140f, Addict=0.65f, Props=new[]{Property.Sedating, Property.Euphoric, Property.Calming},
                Inputs=new[]{("hyland:oxycodone_base",1),("hyland:acetic_anhydride",1)}, Yield=4, Liquid=new Color(0.3f,0.5f,0.9f,1f), CookMin=10 },
            new Drug { Id="lean", Name="Lean", Desc="Purple syrup in a styrofoam cup. Slow, sweet and thick as a bad alibi.",
                Compat=DrugType.Heroin, Price=90f, Addict=0.5f, Props=new[]{Property.Sedating, Property.Calming, Property.Foggy},
                Inputs=new[]{("hyland:codeine_syrup",1),("hyland:promethazine",1)}, Yield=4, Liquid=new Color(0.5f,0.1f,0.6f,1f), CookMin=7 },
            new Drug { Id="crack", Name="Crack", Desc="Off-white rocks that crackle in the pipe. Ten minutes of glory, then you want more.",
                Compat=DrugType.Cocaine, Price=130f, Addict=0.85f, Props=new[]{Property.Energizing, Property.Euphoric, Property.Paranoia},
                Inputs=new[]{("cocainebase",1),("hyland:baking_soda",1)}, Yield=4, Liquid=new Color(0.95f,0.93f,0.8f,1f), CookMin=6 },
            new Drug { Id="dmt", Name="DMT", Desc="Yellow crystals from root bark. Fifteen minutes that feel like a lifetime in someone else's house.",
                Compat=DrugType.MDMA, Price=160f, Addict=0.1f, Props=new[]{Property.Disorienting, Property.Schizophrenic, Property.BrightEyed},
                Inputs=new[]{("hyland:mimosa_root_bark",1),("hyland:solvent_naphtha",1)}, Yield=3, Liquid=new Color(0.9f,0.7f,0.2f,1f), CookMin=12 },
            new Drug { Id="pcp", Name="PCP", Desc="Wet, chemical-smelling powder. Nobody who takes it remembers the evening the same way.",
                Compat=DrugType.MDMA, Price=100f, Addict=0.4f, Props=new[]{Property.Schizophrenic, Property.Paranoia, Property.Athletic},
                Inputs=new[]{("hyland:piperidine",1),("hyland:cyclohexanone",1)}, Yield=4, Liquid=new Color(0.7f,0.8f,0.95f,1f), CookMin=10 },
        };

        static readonly Ingr[] Ingrs =
        {
            new Ingr { Id="safrole_oil", Name="Safrole Oil", Desc="Pale oil that smells of root beer and bad decisions.", Price=45f, Drug="molly" },
            new Ingr { Id="pill_binder", Name="Pill Binder", Desc="Chalky binder that holds a pill together.", Price=20f, Drug="molly,xanax" },
            new Ingr { Id="morphine_base", Name="Morphine Base", Desc="Gummy tan base, stolen from someone's pharmacy.", Price=70f, Drug="tar" },
            new Ingr { Id="acetic_anhydride", Name="Acetic Anhydride", Desc="Vinegar fumes that sting your eyes from across the room.", Price=40f, Drug="tar,oxy" },
            new Ingr { Id="ergot_extract", Name="Ergot Extract", Desc="Dark extract from rye mold. Handle with care.", Price=60f, Drug="blotter" },
            new Ingr { Id="blotter_paper", Name="Blotter Paper", Desc="Sheets of perforated, absorbent paper.", Price=15f, Drug="blotter" },
            new Ingr { Id="ketamine_powder", Name="Ketamine Powder", Desc="Fine white powder from a vet supplier.", Price=55f, Drug="ketamine" },
            new Ingr { Id="saline_solution", Name="Saline Solution", Desc="Sterile saline, bulk bag.", Price=10f, Drug="ketamine" },
            new Ingr { Id="alprazolam_powder", Name="Alprazolam Powder", Desc="Bulk benzo powder, no label.", Price=30f, Drug="xanax" },
            new Ingr { Id="oxycodone_base", Name="Oxycodone Base", Desc="Crushed and extracted opioid base.", Price=85f, Drug="oxy" },
            new Ingr { Id="codeine_syrup", Name="Codeine Syrup", Desc="Cough syrup by the gallon.", Price=35f, Drug="lean" },
            new Ingr { Id="promethazine", Name="Promethazine", Desc="The syrup's partner in crime.", Price=30f, Drug="lean" },
            new Ingr { Id="baking_soda", Name="Baking Soda", Desc="Plain kitchen soda.", Price=5f, Drug="crack" },
            new Ingr { Id="mimosa_root_bark", Name="Mimosa Root Bark", Desc="Shredded purple-red bark.", Price=50f, Drug="dmt" },
            new Ingr { Id="solvent_naphtha", Name="Solvent Naphtha", Desc="Flammable and reeking.", Price=20f, Drug="dmt" },
            new Ingr { Id="piperidine", Name="Piperidine", Desc="Fishy, sharp amine.", Price=45f, Drug="pcp" },
            new Ingr { Id="cyclohexanone", Name="Cyclohexanone", Desc="Industrial solvent, minty reek.", Price=25f, Drug="pcp" },
        };

        static readonly Machine[] Machines =
        {
            new Machine { Id="pill_press", Name="Pill Press", Desc="Heavy cast-iron press that stamps out party pills. Runs the chemistry recipes (molly).", Donor="chemistrystation", Price=1800f, Tint=new Color(1f,0.6f,0.85f,1f) },
            new Machine { Id="tar_still", Name="Tar Still", Desc="A copper still for cooking opiates down to tar. Runs the chemistry recipes (tar).", Donor="chemistrystation", Price=1500f, Tint=new Color(0.45f,0.3f,0.2f,1f) },
            new Machine { Id="blotter_dryer", Name="Blotter Dryer", Desc="Racks and warm air for freshly dipped blotter sheets. Runs the chemistry recipes (blotter).", Donor="chemistrystation", Price=900f, Tint=new Color(0.6f,0.5f,1f,1f) },
            new Machine { Id="ket_evaporator", Name="Ket Evaporator", Desc="Evaporates ketamine solution down to crystals. Runs the chemistry recipes (ketamine).", Donor="chemistrystation", Price=1700f, Tint=new Color(0.85f,0.95f,0.9f,1f) },
            new Machine { Id="bar_press", Name="Bar Press", Desc="Scores and stamps bars. Runs the chemistry recipes (xanax).", Donor="chemistrystation", Price=1400f, Tint=new Color(0.95f,0.95f,0.95f,1f) },
            new Machine { Id="oxy_tablet_press", Name="Oxy Tablet Press", Desc="A precision press for thirty-milligram tablets. Runs the chemistry recipes (oxy).", Donor="chemistrystation", Price=2200f, Tint=new Color(0.4f,0.6f,1f,1f) },
            new Machine { Id="syrup_mixer", Name="Syrup Mixer", Desc="A big steel mixer for cutting and sweetening syrups. Runs the chemistry recipes (lean).", Donor="chemistrystation", Price=1200f, Tint=new Color(0.7f,0.3f,0.8f,1f) },
            new Machine { Id="crack_cooker", Name="Crack Cooker", Desc="A double boiler that cooks base into rocks. Runs the chemistry recipes (crack).", Donor="chemistrystation", Price=1600f, Tint=new Color(1f,0.85f,0.4f,1f) },
            new Machine { Id="dmt_extractor", Name="DMT Extractor", Desc="Solvent rig for pulling DMT out of root bark. Runs the chemistry recipes (dmt).", Donor="chemistrystation", Price=2000f, Tint=new Color(1f,0.75f,0.25f,1f) },
            new Machine { Id="pcp_reactor", Name="PCP Reactor", Desc="A sealed reactor. Do not stand next to it. Runs the chemistry recipes (pcp).", Donor="chemistrystation", Price=2500f, Tint=new Color(0.5f,0.75f,1f,1f) },
        };

        static readonly Dictionary<string, ProductKind> Kinds = new Dictionary<string, ProductKind>();
        static readonly List<string> Failed = new List<string>();
        static bool _preDone;
        static readonly List<ChemistryStationRecipe> RecipeObjs = new List<ChemistryStationRecipe>();
        static readonly List<S1API.Items.Buildable.BuildableItemDefinition> MachineDefs = new List<S1API.Items.Buildable.BuildableItemDefinition>();
        static readonly List<S1API.Items.Storable.StorableItemDefinition> IngrDefs = new List<S1API.Items.Storable.StorableItemDefinition>();

        static string Pid(string id) => $"{Ns}:products/{id}";
        internal static bool IsDrug(string id) => Drugs.Any(d => d.Id == id);
        internal static string FullId(string id) => IsDrug(id) ? Pid(id) : $"{Ns}:{id}";

        /// <summary>Machine item id -> (drug it cooks, tint) for StationRules (drug parsed from the '(drug).' end of the description).</summary>
        internal static IEnumerable<(string id, string drug, Color tint)> MachineList() => Machines.Select(m => ($"{Ns}:{m.Id}", System.Text.RegularExpressions.Regex.Match(m.Desc, @"\((\w+)\)\.?$").Groups[1].Value, m.Tint));

        internal static bool IsUnlocked(string drugId) => !Gated || StoryState.GetFlag("LAB_" + drugId);

        /// <summary>Story hook: unlock a drug (recipe, listing, ingredient shop entries). Persists as StoryState flag LAB_&lt;id&gt;.</summary>
        internal static void Unlock(string drugId, bool unlocked = true)
        {
            var d = Drugs.FirstOrDefault(x => x.Id == drugId);
            if (d == null) { Log.Warn("Lab.Unlock: unknown drug " + drugId); return; }
            StoryState.SetFlag("LAB_" + drugId, unlocked);
            Apply(d);
            Log.Msg("Lab: " + (unlocked?"unlocked ":"locked ") + drugId);
        }

        internal static void Init()
        {
            GameLifecycle.OnPreLoad += () => { try { PreLoad(); } catch (Exception e) { Log.Err("Lab.PreLoad", e); } };
            GameLifecycle.OnLoadComplete += () => { try { LoadComplete(); } catch (Exception e) { Log.Err("Lab.LoadComplete", e); } };
        }

        static void Try(string what, Action a) { try { a(); } catch (Exception e) { Failed.Add(what); Log.Err("Lab " + what, e); } }

        static void PreLoad()
        {
            if (_preDone) return;
            _preDone = true;

            foreach (var g in Ingrs) Try("ingredient " + g.Id, () =>
            {
                var def = S1API.Items.Storable.ItemCreator.CloneFrom(LabDonors.IngredientDonor())
                    .WithBasicInfo($"{Ns}:{g.Id}", g.Name, g.Desc, ItemCategory.Ingredient)
                    .WithPricing(g.Price, 0.4f)
                    .WithLegalStatus(LegalStatus.Illegal);
                var ic = LabArt.Icon(g.Id); if (ic != null) def = def.WithIcon(ic);
                IngrDefs.Add(def.Build());
            });

            var template = ItemManager.GetDefinition("ogkush") as ProductDefinition;
            // packaging fill + use action come from the template: weed made every drug a bud you "Smoke".
            // Powders/rocks borrow cocaine (snort), crystals/pills/liquids borrow meth (crystal fill, smoke).
            var coke = ItemManager.GetDefinition("cocaine") as ProductDefinition ?? template;
            var meth = ItemManager.GetDefinition("meth") as ProductDefinition ?? template;
            var baggie = ProductPopulator.GetPackaging("baggie");
            foreach (var d in Drugs) Try("drug " + d.Id, () =>
            {
                var kind = new ProductKindBuilder($"{Ns}:{d.Id}").WithCompatibilityDrugType(d.Compat).Build();
                Kinds[d.Id] = kind;
                // Shared native type => shared name/color (S1API rule). Vanilla Product Manager has no section for MDMA/Heroin: without our own section CreateEntry NREs on listing.
                if (d.Compat != DrugType.Cocaine) // Crack shares the vanilla cocaine section (no custom section)
                    new ProductKindMetadataBuilder(kind).WithDisplayName(d.Compat == DrugType.MDMA ? "Pills & Tabs" : "Opiates").WithColor(d.Compat == DrugType.MDMA ? new Color(0.9f,0.4f,0.8f,1f) : new Color(0.3f,0.2f,0.12f,1f))
                        .WithIcon(LabArt.Icon(d.Compat == DrugType.MDMA ? "molly" : "tar") ?? template.Icon).WithSortOrder(100 + Array.IndexOf(Drugs, d)).WithProductManagerVisibility().Build();
                var b = CustomProductItemCreator.CreateBuilder(Pid(d.Id), kind)
                    .WithName(d.Name).WithDescription(d.Desc).WithProductPrice(d.Price)
                    .WithProperties(d.Props).WithLegalStatus(LegalStatus.Illegal)
                    .WithBaseAddictiveness(d.Addict).WithRepresentationsFrom(d.Id is "ketamine" or "crack" or "tar" ? coke : meth);
                if (baggie != null) b = b.WithValidPackaging(baggie);
                d.Def = b.Build();
                // own look: embedded icon + procedural model instead of the OG Kush bud the template gave every drug
                string did = d.Id;
                var pb = new ProductPresentationProfileBuilder()
                    .WithLooseVisual(() => LabArt.Model(did)).WithStoredVisual(() => LabArt.Model(did)).WithHeldVisual(() => LabArt.Model(did), new ProductPresentationTransform(did is "lean" or "pcp" ? new Vector3(-.06f,.06f,0f) : Vector3.zero, did is "lean" or "pcp" ? new Vector3(0,0,90) : Vector3.zero, Vector3.one * (did is "lean" or "pcp" ? 0.18f : 0.55f))); // bottles came out arm-sized in hand
                pb = LabArt.Icon(did) != null ? pb.WithIcon(() => LabArt.Icon(did)) : pb.WithGeneratedIconFromLooseVisual(256);
                ProductPresentationProfileRegistry.RegisterForProduct(Ns, Pid(did), pb.Build());
            });

            foreach (var d in Drugs) Try("recipe " + d.Id, () =>
            {
                d.Recipe = ChemistryStationRecipes.CreateAndRegister(b =>
                {
                    b.WithRecipeId($"{Ns}:{d.Id}").WithTitle(d.Name).WithCookTimeMinutes(d.CookMin)
                     .WithFinalLiquidColor(d.Liquid).WithProduct(Pid(d.Id), d.Yield)
                     .WithInitialAvailability(false, false);
                    foreach (var (item, qty) in d.Inputs) b.WithIngredient(item, qty);
                });
                RecipeObjs.Add(d.Recipe);
            });

            foreach (var m in Machines) Try("machine " + m.Id, () =>
            {
                var mb = S1API.Items.Buildable.BuildableItemCreator.CloneFrom(m.Donor)
                    .WithBasicInfo($"{Ns}:{m.Id}", m.Name, m.Desc, ItemCategory.Equipment)
                    .WithPricing(m.Price, 0.5f);
                var icon = LabArt.Icon(m.Id) ?? TintedIcon(m.Donor, m.Tint);
                if (icon != null) mb = mb.WithIcon(icon);
                MachineDefs.Add(mb.Build());
            });
            Log.Msg($"Lab: registered {Drugs.Count(d => d.Def != null)} drugs, {IngrDefs.Count} ingredients, {RecipeObjs.Count} recipes, {MachineDefs.Count} machines; failures={Failed.Count}");
        }

        // Closest to a distinct look without asset bundles: tinted copy of the donor's inventory icon (built model keeps the donor look).
        static Sprite TintedIcon(string donorId, Color tint)
        {
            try
            {
                var src = ItemManager.GetDefinition(donorId)?.Icon;
                if (src == null) return null;
                var tex = src.texture;
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0);
                Graphics.Blit(tex, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                var px = copy.GetPixels();
                for (int i = 0; i < px.Length; i++) { var c = px[i]; px[i] = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a); }
                copy.SetPixels(px); copy.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                return Sprite.Create(copy, new Rect(0, 0, copy.width, copy.height), new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
            }
            catch (Exception e) { Log.Warn("Lab icon tint failed: " + e.Message); return null; }
        }

        internal static IEnumerable<(string id, string name, float price)> DrugList() => Drugs.Select(d => (d.Id, d.Name, d.Price));
        internal static string DescOf(string id) => Drugs.FirstOrDefault(d => d.Id == id)?.Desc ?? Ingrs.FirstOrDefault(g => g.Id == id)?.Desc ?? Machines.FirstOrDefault(m => m.Id == id)?.Desc ?? "";
        internal static IEnumerable<(string id, string name)> MachineNames() => Machines.Select(m => (m.Id, m.Name));
        internal static IEnumerable<(string id, string name, float price)> IngredientList() => Ingrs.Select(g => (g.Id, g.Name, g.Price));

        static void LoadComplete()
        {
            LabDonors.DumpOnce();
            foreach (var d in Drugs) Apply(d);
            foreach (var m in MachineDefs) Try("shop machine " + m.ID, () =>
            {
                var shops = ShopManager.FindShopsByItem(LabDonors.MachineShopProbe()).Select(s => s.Name).ToArray();
                ShopManager.AddToShops(m, m.BasePurchasePrice, shops);
                Log.Msg($"Lab: shop {m.ID} -> [{string.Join(", ", shops)}]");
            });
        }

        static void Apply(Drug d)
        {
            bool on = IsUnlocked(d.Id);
            Try("apply " + d.Id, () =>
            {
                if (d.Recipe != null) d.Recipe.SetAvailability(on, on);
                if (d.Def != null && on) MelonLoader.MelonCoroutines.Start(ListLater(d));
                if (!on) return;
                foreach (var g in Ingrs.Where(i => i.Drug.Split(',').Contains(d.Id)))
                {
                    var def = IngrDefs.FirstOrDefault(x => x.ID == $"{Ns}:{g.Id}");
                    if (def == null) continue;
                    var shops = ShopManager.FindShopsByItem(LabDonors.IngredientDonor()).Select(s => s.Name).ToArray();
                    foreach (var s in shops) { var sh = ShopManager.GetShopByName(s); if (sh != null && !sh.HasItem(def.ID)) sh.AddItem(def, g.Price); }
                    Log.Msg($"Lab: shop {def.ID} -> [{string.Join(", ", shops)}]");
                }
            });
        }

        // The phone's Product Manager app is not built yet right at OnLoadComplete (native NRE in CreateEntry), so discover a bit later. Listing is left to the player (Products app), like stock drugs.
        static System.Collections.IEnumerator ListLater(Drug d)
        {
            yield return new UnityEngine.WaitForSeconds(8f);
            try { d.Def.Discover(false); Log.Msg("Lab: discovered " + d.Id); }
            catch (Exception e) { Log.Err("Lab list " + d.Id, e); }
        }

        internal static void Describe()
        {
            Log.Msg($"Lab: gated={Gated} failures=[{string.Join(", ", Failed)}]");
            foreach (var d in Drugs) Log.Msg($"Lab drug {Pid(d.Id)} def={(d.Def != null)} unlocked={IsUnlocked(d.Id)} flag={StoryState.GetFlag("LAB_" + d.Id)} recipe={(d.Recipe != null ? $"disc={d.Recipe.IsDiscovered} unl={d.Recipe.IsUnlocked}" : "none")}");
            foreach (var g in Ingrs) { var id = $"{Ns}:{g.Id}"; Log.Msg($"Lab ingredient {id} registered={ItemManager.IsItemRegistered(id)} shops=[{string.Join(", ", ShopManager.FindShopsByItem(id).Select(s => s.Name))}]"); }
            foreach (var m in Machines) { var id = $"{Ns}:{m.Id}"; Log.Msg($"Lab machine {id} registered={ItemManager.IsItemRegistered(id)} shops=[{string.Join(", ", ShopManager.FindShopsByItem(id).Select(s => s.Name))}]"); }
            Log.Msg("Lab recipes registered: " + string.Join(", ", ChemistryStationRecipes.GetAll().Select(r => r.ToString()).Take(0)) + $"count={ChemistryStationRecipes.GetAll().Count()}");
        }

        internal static void Give(string id, int qty)
        {
            var def = ItemManager.GetDefinition(id) ?? ItemManager.GetDefinition($"{Ns}:{id}") ?? ItemManager.GetDefinition(Pid(id));
            if (def == null) { Log.Msg("Lab give: unknown item " + id); return; }
            S1API.Console.ConsoleHelper.AddItemToInventory(def.ID, qty);
            Log.Msg($"Lab give: {qty}x {def.ID}");
        }
    }
}


