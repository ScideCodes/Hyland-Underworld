using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Quests;
using NativeProducts = Il2CppSystem.Collections.Generic.List<Il2CppSystem.Tuple<Il2CppScheduleOne.Product.ProductDefinition, int>>;
using NativeEntry = Il2CppSystem.Tuple<Il2CppScheduleOne.Product.ProductDefinition, int>;

namespace HylandUnderworld
{
    /// <summary>
    /// Native demand bridge for Lab product kinds. Call Init once and OnWorldLoaded per save load.
    /// Researched against the installed game's Cpp2IL/ISIL and the installed S1API fork:
    /// - GetOrderableProductsWithQuantities returns ListedProducts (unlimited quantity) for direct
    ///   orders, or Dealer.GetOrderableProducts with the customer's quality tolerance for dealers.
    /// - GetWeightedRandomProduct scores enjoyment + price appeal and picks among four candidates.
    ///   This build discards its OrderByDescending(...).ToList() result, using the input's first four.
    /// - TryGenerateContract keeps order days, relationship/addiction budget, price, quantity,
    ///   standard quality, location and timing; EvaluateCounteroffer uses enjoyment/value/budget.
    /// - Both GetProductEnjoyment overloads sum GetAffinity over ProductDefinition.DrugTypes and
    ///   preferred properties; the quality overload also compares quality with customer standards.
    /// - S1API registers custom definitions, native compatibility types, prices and properties;
    ///   NPCCustomer/CustomerDataBuilder use native type affinities, not custom-kind affinities.
    ///   CustomerStandard is just the native standards enum. None supplies per-kind demand.
    ///
    /// No permanent affinity edits: an enjoyment call supplies a scoped affinity to GetAffinity.
    /// This also supports mixes registered with the same ProductKind, regardless of mixer-map type.
    /// Native contracts, counteroffer calculations, quality and payment paths remain in control.
    /// </summary>
    internal static class LabDemand
    {
        const string PatchId = "HylandUnderworld.LabDemand";
        static readonly string[] Drugs = { "molly", "xanax", "oxy", "blotter", "lean", "ketamine", "crack", "tar", "dmt", "pcp" };
        static readonly Dictionary<string, string> ProductDrugs = new(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Taste> Tastes = new(StringComparer.Ordinal);
        static readonly Dictionary<string, string> CandidateLogs = new(StringComparer.Ordinal);
        static readonly HashSet<string> EnjoymentLogs = new(StringComparer.Ordinal);
        static readonly HashSet<string> Errors = new(StringComparer.Ordinal);
        static bool _installed;

        sealed class Taste
        {
            internal readonly Dictionary<string, float> Affinities = new(StringComparer.Ordinal);
            internal readonly HashSet<string> Wanted = new(StringComparer.Ordinal);
        }

        // Native calls are synchronous. A thread-local frame plus Harmony finalizers handles
        // nested evaluations and exceptions without writing customer data or shared product assets.
        sealed class Evaluation
        {
            internal IntPtr Data;
            internal float Affinity;
        }
        [ThreadStatic] static Evaluation _evaluation;

        internal static void Init()
        {
            if (_installed) return;
            var harmony = new HarmonyLib.Harmony(PatchId);
            try
            {
                Patch(harmony, typeof(Customer), "GetOrderableProductsWithQuantities", new[] { typeof(Dealer) }, postfix: nameof(OrderablePostfix));
                Patch(harmony, typeof(Customer), nameof(Customer.GetProductEnjoyment), new[] { typeof(ProductDefinition) }, nameof(EnjoymentPrefix), nameof(EnjoymentPostfix), nameof(EnjoymentFinalizer));
                Patch(harmony, typeof(Customer), nameof(Customer.GetProductEnjoyment), new[] { typeof(ProductDefinition), typeof(EQuality) }, nameof(EnjoymentPrefix), nameof(QualityEnjoymentPostfix), nameof(EnjoymentFinalizer));
                Patch(harmony, typeof(CustomerAffinityData), nameof(CustomerAffinityData.GetAffinity), new[] { typeof(EDrugType) }, nameof(AffinityPrefix));
                Patch(harmony, typeof(Customer), nameof(Customer.EvaluateCounteroffer), new[] { typeof(ProductDefinition), typeof(int), typeof(float) }, nameof(CounterPrefix), nameof(CounterPostfix));
                Patch(harmony, typeof(Customer), "TryGenerateContract", new[] { typeof(Dealer) }, postfix: nameof(ContractPostfix));
                PatchOptionalPrefix(harmony, typeof(Customer), "AdjustAffinity", nameof(AdjustAffinityPrefix));
                PatchOptionalPrefix(harmony, typeof(Customer), "RpcLogic___AdjustAffinity", nameof(AdjustAffinityPrefix));
                PatchOptionalPrefix(harmony, typeof(Customer), "RpcReader___Server_AdjustAffinity", nameof(AdjustAffinityPrefix));
                _installed = true;
                Log.Msg("LabDemand: installed host & guest order, affinity, counteroffer and contract hooks");
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Report("Init (hooks removed)", e);
            }
        }

        static void Patch(HarmonyLib.Harmony harmony, Type type, string name, Type[] args, string prefix = null, string postfix = null, string finalizer = null)
        {
            var target = AccessTools.DeclaredMethod(type, name, args) ?? throw new MissingMethodException(type.FullName, name);
            HarmonyMethod Hook(string method) => method == null ? null : new HarmonyMethod(typeof(LabDemand), method);
            harmony.Patch(target, Hook(prefix), Hook(postfix), finalizer: Hook(finalizer));
        }

        static void PatchOptionalPrefix(HarmonyLib.Harmony harmony, Type type, string prefixName, string hookMethod)
        {
            var hook = new HarmonyMethod(typeof(LabDemand), hookMethod);
            foreach (var m in AccessTools.GetDeclaredMethods(type))
                if (m.Name == prefixName || m.Name.StartsWith(prefixName + "_", StringComparison.Ordinal))
                    harmony.Patch(m, prefix: hook);
        }

        static void AdjustAffinityPrefix(Customer __instance) => EnsureAffinitySlots(__instance);

        static void EnsureAffinitySlots(Customer customer)
        {
            var list = customer?.currentAffinityData?.ProductAffinities;
            if (list == null) return;
            foreach (var dt in new[] { EDrugType.MDMA, EDrugType.Heroin })
            {
                bool found = false;
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null && list[i].DrugType == dt) { found = true; break; }
                if (!found) list.Add(new ProductTypeAffinity { DrugType = dt, Affinity = 0f });
            }
        }

        internal static void OnWorldLoaded()
        {
            ProductDrugs.Clear(); Tastes.Clear(); CandidateLogs.Clear(); EnjoymentLogs.Clear(); Errors.Clear();
            _evaluation = null;
            try
            {
                var all = UnityEngine.Object.FindObjectsOfType<Customer>();
                if (all != null) for (int i = 0; i < all.Length; i++) EnsureAffinitySlots(all[i]);
            }
            catch (Exception e) { Report("affinity preload", e); }
            Log.Msg($"LabDemand: world loaded host={Net.IsHost} installed={_installed}; preferences computed lazily from customer defaults");
        }

        internal static string[] TopWantedDrugs(Customer customer)
        {
            var t = GetTaste(customer);
            if (t == null) return Array.Empty<string>();
            return Drugs.Where(d => t.Wanted.Contains(d)).OrderByDescending(d => t.Affinities[d]).ToArray();
        }

        internal static float AffinityFor(Customer customer, string drug)
        {
            var t = GetTaste(customer);
            return t != null && t.Affinities.TryGetValue(drug, out var a) ? a : 0f;
        }

        internal static string CustomerKey(Customer c) => CustomerId(c);

        static void Report(string where, Exception e)
        {
            if (Errors.Add(where)) Log.Msg($"LabDemand: {where} failed: {e.GetType().Name}: {e.Message}");
        }

        static string CustomerId(Customer customer)
        {
            var npc = customer?.NPC;
            if (npc == null) return null;
            // ID is persistent for stock and S1API NPCs; never seed with GetHashCode/instance IDs.
            return !string.IsNullOrEmpty(npc.ID) ? npc.ID : !string.IsNullOrEmpty(npc.BakedGUID) ? npc.BakedGUID : null;
        }

        internal static string DrugOf(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return null;
            if (ProductDrugs.TryGetValue(productId, out var cached)) return cached;
            foreach (var drug in Drugs)
                if (string.Equals(productId, LabContent.FullId(drug), StringComparison.OrdinalIgnoreCase))
                    return ProductDrugs[productId] = drug;

            // Custom mix IDs need not contain the base drug's ID. Use S1API's kind metadata.
            var definition = S1API.Items.ItemManager.GetDefinition(productId) as S1API.Products.CustomProductDefinition;
            if (definition != null)
                foreach (var drug in Drugs)
                    if (string.Equals(definition.ProductKind.Id, "hyland:" + drug, StringComparison.OrdinalIgnoreCase))
                        return ProductDrugs[productId] = drug;
            // Don't cache misses: registrations/manifests can finish after the world load hook.
            return null;
        }

        static float UnitHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char ch in value) { hash ^= ch; hash *= 16777619; }
                return (hash & 0xFFFFFF) / 16777216f;
            }
        }

        static float Existing(CustomerAffinityData data, EDrugType type)
        {
            // Missing MDMA/Heroin entries normally log a native warning. Read only known entries.
            var entries = data?.ProductAffinities;
            if (entries != null)
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i] != null && entries[i].DrugType == type)
                        return UnityEngine.Mathf.Clamp(entries[i].Affinity, -1f, 1f);
            return 0f;
        }

        static Taste GetTaste(Customer customer)
        {
            string id = CustomerId(customer);
            if (id == null || customer.CustomerData == null || customer.currentAffinityData == null) return null;
            if (Tastes.TryGetValue(id, out var found)) return found;
            var data = customer.CustomerData.DefaultAffinityData ?? customer.currentAffinityData;
            float weed = Existing(data, EDrugType.Marijuana), meth = Existing(data, EDrugType.Methamphetamine);
            float coke = Existing(data, EDrugType.Cocaine), shrooms = Existing(data, EDrugType.Shrooms);
            var basis = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["molly"] = .65f * meth + .35f * shrooms,
                ["xanax"] = .55f * weed + .45f * coke,
                ["oxy"] = .85f * coke + .15f * weed,
                ["blotter"] = .8f * shrooms + .2f * weed,
                ["lean"] = .7f * coke + .3f * weed,
                ["ketamine"] = .6f * shrooms + .4f * weed,
                ["crack"] = .85f * coke + .15f * meth,
                ["tar"] = .9f * coke + .1f * weed,
                ["dmt"] = .9f * shrooms + .1f * meth,
                ["pcp"] = .55f * meth + .45f * shrooms
            };
            // Rank all ten, independent of listing/unlocks: unlocking a drug cannot change tastes.
            // Four preferences prevent the shared MDMA/Heroin compatibility buckets from making
            // every pill/opiate equally desirable. Small stable variation separates similar NPCs.
            var scores = Drugs.ToDictionary(d => d, d => basis[d] + .6f * (UnitHash(id + ":" + d) - .5f));
            var taste = new Taste();
            foreach (var d in Drugs.OrderByDescending(d => scores[d]).ThenBy(d => d, StringComparer.Ordinal).Take(4))
                taste.Wanted.Add(d);
            foreach (var d in Drugs)
                taste.Affinities[d] = taste.Wanted.Contains(d)
                    ? UnityEngine.Mathf.Clamp(.45f + .5f * scores[d], .1f, .95f)
                    : UnityEngine.Mathf.Clamp(scores[d] - .65f, -.95f, -.1f);
            Tastes[id] = taste;
            Log.Msg($"LabDemand: customer={id} affinities=[{string.Join(", ", Drugs.Select(d => $"{d}:{taste.Affinities[d]:F2}{(taste.Wanted.Contains(d) ? "*" : "")}"))}] (*=wanted; four per customer)");
            return taste;
        }

        static bool Listed(string id)
        {
            var listed = ProductManager.ListedProducts;
            if (listed != null)
                for (int i = 0; i < listed.Count; i++)
                    if (listed[i] != null && string.Equals(listed[i].ID, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string BlockReason(Customer customer, string productId, string drug)
        {
            if (!LabContent.IsUnlocked(drug)) return "locked";
            if (!Listed(productId)) return "unlisted";
            var taste = GetTaste(customer);
            return taste == null ? "customer not ready" : taste.Wanted.Contains(drug) ? null : "taste";
        }

        static float Appeal(Customer customer, ProductDefinition product)
        {
            // Exact installed GetWeightedRandomProduct score (ISIL, constants verified in the PE).
            // Price is the player's listed price; MarketValue already includes product properties.
            return customer.GetProductEnjoyment(product) + 1f
                - 2f * UnityEngine.Mathf.Clamp01(.5f * product.Price / product.MarketValue);
        }

        static NativeProducts PlaceLabCandidates(Customer customer, NativeProducts source)
        {
            var stock = new List<(NativeEntry entry, float appeal)>();
            var lab = new List<(NativeEntry entry, float appeal)>();
            bool hasLab = false;
            for (int i = 0; i < source.Count; i++)
                if (source[i]?.Item1 != null && DrugOf(source[i].Item1.ID) != null) { hasLab = true; break; }
            if (!hasLab) return source; // Stock-only demand is exactly the original native path.
            for (int i = 0; i < source.Count; i++)
            {
                var entry = source[i];
                if (entry?.Item1 == null) { stock.Add((entry, float.NegativeInfinity)); continue; }
                var scored = (entry, Appeal(customer, entry.Item1));
                if (DrugOf(entry.Item1.ID) == null) stock.Add(scored); else lab.Add(scored);
            }
            // Only insert Lab candidates. Do not repair/reorder the stock entries as a side effect
            // of the game's discarded sort. Retain the native quantities for dealer inventory.
            foreach (var candidate in lab.OrderByDescending(c => c.appeal).ThenBy(c => c.entry.Item1.ID, StringComparer.Ordinal))
            {
                int index = stock.FindIndex(c => candidate.appeal > c.appeal);
                stock.Insert(index < 0 ? stock.Count : index, candidate);
            }
            var result = new NativeProducts();
            foreach (var candidate in stock) result.Add(candidate.entry);
            return result;
        }

        static void OrderablePostfix(Customer __instance, Dealer __0, ref NativeProducts __result)
        {
            if (!_installed || __result == null) return;
            try
            {
                var decisions = new List<string>();
                // Native returns a fresh list; remove only our products, retaining dealer quantities
                // and quality filtering. Never add stock or touch the global ListedProducts list.
                for (int i = __result.Count - 1; i >= 0; i--)
                {
                    var entry = __result[i];
                    if (entry?.Item1 == null) continue;
                    string id = entry.Item1.ID, drug = DrugOf(id);
                    if (drug == null) continue;
                    string reason = BlockReason(__instance, id, drug);
                    decisions.Add(id + "=" + (reason ?? "eligible") + " qty=" + entry.Item2);
                    if (reason != null) __result.RemoveAt(i);
                }
                if (decisions.Count == 0) return;
                __result = PlaceLabCandidates(__instance, __result);
                decisions.Sort(StringComparer.Ordinal);
                string role = Net.IsHost ? "host" : "guest";
                string key = CustomerId(__instance) + "/" + (__0 == null ? "direct" : "dealer:" + __0.ID);
                string decision = string.Join(", ", decisions);
                if (!CandidateLogs.TryGetValue(role + ":" + key, out var previous) || previous != decision)
                {
                    CandidateLogs[role + ":" + key] = decision;
                    var first = new List<string>();
                    for (int i = 0; i < Math.Min(4, __result.Count); i++) first.Add(__result[i]?.Item1?.ID ?? "null");
                    Log.Msg($"Coop: LabDemand({role}) candidates customer={key} [{decision}] nativeFirstFour=[{string.Join(", ", first)}]");
                }
            }
            catch (Exception e) { Report("order candidates", e); }
        }

        static void EnjoymentPrefix(Customer __instance, ProductDefinition __0, out Evaluation __state)
        {
            __state = _evaluation;
            _evaluation = null; // A nested stock evaluation must not inherit the Lab frame.
            if (!_installed || __0 == null) return;
            try
            {
                string drug = DrugOf(__0.ID);
                if (drug == null) return;
                var taste = GetTaste(__instance);
                if (taste == null) return;
                _evaluation = new Evaluation { Data = __instance.currentAffinityData.Pointer, Affinity = taste.Affinities[drug] };
            }
            catch (Exception e) { Report("enjoyment scope", e); }
        }

        static bool AffinityPrefix(CustomerAffinityData __instance, ref float __result)
        {
            var frame = _evaluation;
            if (frame == null || frame.Data != __instance.Pointer) return true;
            __result = frame.Affinity;
            return false;
        }

        static void EnjoymentPostfix(Customer __instance, ProductDefinition __0, float __result)
            => LogEnjoyment(__instance, __0, "unspecified", __result);

        static void QualityEnjoymentPostfix(Customer __instance, ProductDefinition __0, EQuality __1, float __result)
            => LogEnjoyment(__instance, __0, __1.ToString(), __result);

        static void LogEnjoyment(Customer customer, ProductDefinition product, string quality, float enjoyment)
        {
            if (_evaluation == null || product == null) return;
            try
            {
                string key = CustomerId(customer) + "/" + product.ID + "/" + quality + "/" + enjoyment.ToString("F3");
                if (EnjoymentLogs.Add(key))
                    Log.Msg($"LabDemand: enjoyment customer={CustomerId(customer)} product={product.ID} quality={quality} affinity={_evaluation.Affinity:F2} nativeEnjoyment={enjoyment:F3} (native properties/quality)");
            }
            catch (Exception e) { Report("enjoyment log", e); }
        }

        static Exception EnjoymentFinalizer(Exception __exception, Evaluation __state)
        {
            _evaluation = __state;
            return __exception; // Preserve native exceptions; always unwind the affinity context.
        }

        static bool CounterPrefix(Customer __instance, ProductDefinition __0, int __1, float __2, ref bool __result)
        {
            if (!_installed || __0 == null) return true;
            try
            {
                string drug = DrugOf(__0.ID);
                if (drug == null) return true;
                string reason = BlockReason(__instance, __0.ID, drug);
                if (__1 <= 0 || !float.IsFinite(__2) || __2 <= 0) reason = "invalid quantity/price";
                if (reason == null) return true; // Native price/budget/quantity/relationship checks.
                __result = false;
                Log.Msg($"Coop: LabDemand({(Net.IsHost ? "host" : "guest")}) counter blocked customer={CustomerId(__instance)} product={__0.ID} reason={reason}");
                return false;
            }
            catch (Exception e) { Report("counteroffer", e); return true; }
        }

        static void CounterPostfix(Customer __instance, ProductDefinition __0, int __1, float __2, bool __result)
        {
            if (!_installed || __0 == null) return;
            try
            {
                if (DrugOf(__0.ID) != null)
                    Log.Msg($"Coop: LabDemand({(Net.IsHost ? "host" : "guest")}) counter customer={CustomerId(__instance)} product={__0.ID} qty={__1} price={__2:F2} accepted={__result}");
            }
            catch (Exception e) { Report("counter log", e); }
        }

        static void ContractPostfix(Customer __instance, Dealer __0, ContractInfo __result)
        {
            if (!_installed || __result?.Products?.entries == null) return;
            try
            {
                float bonus = Net.IsHost && __0 == null ? TurfMapApp.PriceBonusFor(__instance.NPC.Region) : 0f;
                if(bonus>0f) {
                    float before=__result.Payment;
                    __result.Payment = UnityEngine.Mathf.Round(before*(1f+bonus));
                    Log.Msg($"Turf: contract price bonus customer={CustomerId(__instance)} region={__instance.NPC.Region} {before:F0}->{__result.Payment:F0} (+{bonus:P0})");
                }
                var entries = __result.Products.entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry == null || DrugOf(entry.ProductID) == null) continue;
                    Log.Msg($"Coop: LabDemand({(Net.IsHost ? "host" : "guest")}) generated customer={CustomerId(__instance)} via={(__0 == null ? "direct" : "dealer")} product={entry.ProductID} qty={entry.Quantity} quality={entry.Quality} payment={__result.Payment:F2}");
                }
            }
            catch (Exception e) { Report("contract log", e); }
        }

        /// <summary>Solo verification: verify deterministic taste & counteroffer hooks on a listed Lab product (unlocked vs locked).</summary>
        internal static void DebugVerifyGuestDemand()
        {
            try
            {
                var pm = Il2CppScheduleOne.DevUtilities.NetworkSingleton<Il2CppScheduleOne.Product.ProductManager>.Instance;
                var cust = Customer.UnlockedCustomers?.ToArray()?.FirstOrDefault(c => c != null && c.NPC != null)
                           ?? UnityEngine.Object.FindObjectOfType<Customer>();
                var prod = pm?.AllProducts?.ToArray()?.FirstOrDefault(p => p != null && DrugOf(p.ID) != null);
                if (cust == null || prod == null) { Log.Warn("Coop: LabDemand verify skipped (no customer or Lab product loaded)"); return; }
                var taste = GetTaste(cust);
                string drug = DrugOf(prod.ID);
                float aff = taste != null && taste.Affinities.TryGetValue(drug, out var a) ? a : 0f;
                float enj = cust.GetProductEnjoyment(prod);
                bool listed = Listed(prod.ID);
                string reason = BlockReason(cust, prod.ID, drug) ?? "eligible";
                var previousOffer=cust.OfferedContractInfo;
                bool counterOk;
                try {
                    if(previousOffer==null) {
                        var products=new Il2CppScheduleOne.Product.ProductList();
                        products.entries.Add(new Il2CppScheduleOne.Product.ProductList.Entry { ProductID=prod.ID, Quantity=2, Quality=Il2CppScheduleOne.ItemFramework.EQuality.Standard });
                        cust.OfferedContractInfo=new Il2CppScheduleOne.Quests.ContractInfo { Payment=prod.MarketValue*2, Products=products };
                    }
                    counterOk=cust.EvaluateCounteroffer(prod,2,prod.MarketValue);
                } finally { cust.OfferedContractInfo=previousOffer; }
                Log.Msg($"Coop: LabDemand parity verify cust={CustomerId(cust)} prod={prod.ID} unlocked={LabContent.IsUnlocked(drug)} listed={listed} aff={aff:F2} enj={enj:F3} block={reason} counter={counterOk}");
            }
            catch (Exception e) { Log.Err("LabDemand.DebugVerifyGuestDemand", e); }
        }
    }
}
