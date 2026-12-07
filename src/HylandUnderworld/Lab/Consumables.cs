using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Product.Packaging;
using Il2CppScheduleOne.UI.Input;
using S1API.Items;
using S1API.Lifecycle;
using S1API.Shops;
using UnityEngine;
using GameEquippable = Il2CppScheduleOne.Equipping.Equippable;
using GameItemInstance = Il2CppScheduleOne.ItemFramework.ItemInstance;
using GameStorableDef = Il2CppScheduleOne.ItemFramework.StorableItemDefinition;

namespace HylandUnderworld
{
    /// <summary>
    /// Seven recovery/neutralizer consumables sold in stock shops (Gas-Mart West/Central, Oscar's Store for Narcan)
    /// and by plugs. Drinks use the stock Equippable_Cuke flow; non-drinks (gum, narcan, snack) use a matching
    /// first-person chew/spray/eat sequence with game input prompts and stock inventory decrement.
    /// </summary>
    internal static class Consumables
    {
        internal sealed class ItemSpec
        {
            public string Id, Name, Desc, Donor, Verb;
            public float Price;
            public bool IsDrink, AlsoHardwareShop;
            public S1API.Items.Storable.StorableItemDefinition Def;
        }

        internal const string Ns = "hyland";

        internal static readonly ItemSpec[] All =
        {
            new ItemSpec { Id="water_bottle", Name="Water Bottle", Desc="Cold spring water. Keeps Molly dehydration at bay and eases stimulant crashes.", Donor="cuke", Price=4f, IsDrink=true, Verb="Drink" },
            new ItemSpec { Id="gum", Name="Mint Gum", Desc="Strong peppermint gum. Stops Molly jaw clenching and teeth grinding for 75 seconds.", Donor="addy", Price=6f, IsDrink=false, Verb="Chew" },
            new ItemSpec { Id="coffee", Name="Black Coffee", Desc="Double-shot dark roast. Pulls you out of a Ketamine K-hole and fights Xanax drowsiness.", Donor="cuke", Price=7f, IsDrink=true, Verb="Drink" },
            new ItemSpec { Id="energy_drink", Name="Volt Energy", Desc="High-caffeine energy shot. Clears Ketamine dissociation and cuts Lean sedation.", Donor="cuke", Price=8f, IsDrink=true, Verb="Drink" },
            new ItemSpec { Id="narcan", Name="Narcan Spray", Desc="Naloxone nasal spray. Instantly reverses Oxy, Black Tar and Lean overdoses.", Donor="iodine", Price=25f, IsDrink=false, AlsoHardwareShop=true, Verb="Use Spray" },
            new ItemSpec { Id="recovery_snack", Name="Electrolyte Bar", Desc="Dense recovery bar with salts and sugar. Eases Crack and PCP come-down crashes.", Donor="donut", Price=6f, IsDrink=false, Verb="Eat" },
            new ItemSpec { Id="herbal_tea", Name="Chamomile Tea", Desc="Warm calming herbal infusion. Grounds spiraling Blotter and DMT trips.", Donor="cuke", Price=9f, IsDrink=true, Verb="Drink" },
        };

        private static bool _preDone, _worldDone;
        private static readonly Dictionary<string, ItemSpec> ByFullId = new Dictionary<string, ItemSpec>();
        private static GameObject _holder;

        // Non-drink consume sequence state
        private static GameEquippable _activeEq, _lastEquipped;
        private static string _activeId, _lastEquippedId;
        private static (GameItemInstance inst, int beforeQty, float checkAt)? _drinkQtyCheck;
        private static GameObject _seqRoot, _seqProp, _seqSub;
        private static float _seqStarted;
        private static readonly List<(Renderer r, bool en)> HiddenRenderers = new List<(Renderer, bool)>();
        private static readonly List<Material> TempMats = new List<Material>();
        private static InputPromptsData _promptData;

        internal static void Init()
        {
            GameLifecycle.OnPreLoad += () => { try { PreLoad(); } catch (Exception e) { Log.Err("Consumables.PreLoad", e); } };
            GameLifecycle.OnLoadComplete += () => { try { LoadComplete(); } catch (Exception e) { Log.Err("Consumables.LoadComplete", e); } };
        }

        internal static bool IsConsumableId(string fullId) => fullId != null && ByFullId.ContainsKey(fullId);
        internal static ItemSpec SpecOf(string fullId) => fullId != null && ByFullId.TryGetValue(fullId, out var s) ? s : null;
        internal static IEnumerable<(string id, string name, string desc, float price)> List() => All.Select(x => (x.Id, x.Name, x.Desc, x.Price));

        private static Transform Holder()
        {
            if (_holder == null) { _holder = new GameObject("HU_Consumables"); _holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(_holder); }
            return _holder.transform;
        }

        private static void PreLoad()
        {
            if (_preDone) return;
            _preDone = true;
            foreach (var c in All)
            {
                try
                {
                    string donor = ItemManager.IsItemRegistered(c.Donor) ? c.Donor : "cuke";
                    var b = S1API.Items.Storable.ItemCreator.CloneFrom(donor)
                        .WithBasicInfo($"{Ns}:{c.Id}", c.Name, c.Desc, S1API.Items.ItemCategory.Consumable)
                        .WithStackLimit(10)
                        .WithPricing(c.Price, 0.5f)
                        .WithLegalStatus(LegalStatus.Legal);
                    var ic = LabArt.Icon(c.Id);
                    if (ic != null) b = b.WithIcon(ic);
                    c.Def = b.Build();
                    ByFullId[$"{Ns}:{c.Id}"] = c;
                }
                catch (Exception e) { Log.Err("Consumables.PreLoad " + c.Id, e); }
            }
            Log.Msg($"Consumables: registered {ByFullId.Count}/{All.Length} items");
        }

        private static void LoadComplete()
        {
            try
            {
                var drinkShops = ShopManager.FindShopsByItem("cuke").Select(s => s.Name).ToArray();
                if (drinkShops.Length == 0) drinkShops = ShopManager.FindShopsByItem("energydrink").Select(s => s.Name).ToArray();
                var hardwareShops = ShopManager.FindShopsByItem("acid").Select(s => s.Name).ToArray();
                foreach (var c in All)
                {
                    if (c.Def == null) continue;
                    foreach (var sName in drinkShops)
                    {
                        var sh = ShopManager.GetShopByName(sName);
                        if (sh != null && !sh.HasItem(c.Def.ID)) sh.AddItem(c.Def, c.Price);
                    }
                    if (c.AlsoHardwareShop)
                    {
                        foreach (var sName in hardwareShops)
                        {
                            var sh = ShopManager.GetShopByName(sName);
                            if (sh != null && !sh.HasItem(c.Def.ID)) sh.AddItem(c.Def, c.Price);
                        }
                    }
                    Log.Msg($"Consumables: shop {c.Def.ID} (${c.Price}) -> [{string.Join(", ", drinkShops)}{(c.AlsoHardwareShop && hardwareShops.Length > 0 ? ", " + string.Join(", ", hardwareShops) : "")}]");
                }
                Log.Msg($"Consumables: shop verify complete ({All.Length} specs)");
            }
            catch (Exception e) { Log.Err("Consumables.LoadComplete", e); }
        }

        internal static void LogShopListings()
        {
            foreach (var c in All)
            {
                var shops = ShopManager.FindShopsByItem($"{Ns}:{c.Id}").Select(s => s.Name).ToArray();
                Log.Msg($"Consumables verify: {Ns}:{c.Id} price=${c.Price} inShops=[{string.Join(", ", shops)}] ({shops.Length})");
            }
        }

        /// <summary>Called from LabArt.OnWorldLoaded once models/icons exist: customize held Equippable visuals.</summary>
        internal static void OnWorldLoaded()
        {
            if (_worldDone) return;
            _worldDone = true;
            var cukeDef = Il2CppScheduleOne.Registry.GetItem("cuke")?.TryCast<GameStorableDef>();
            foreach (var c in All)
            {
                try
                {
                    var def = Il2CppScheduleOne.Registry.GetItem($"{Ns}:{c.Id}")?.TryCast<GameStorableDef>();
                    if (def == null) continue;
                    var model = LabArt.Model(c.Id);
                    if (c.IsDrink && cukeDef?.Equippable != null)
                    {
                        var eqGo = UnityEngine.Object.Instantiate(cukeDef.Equippable.gameObject, Holder(), false);
                        eqGo.name = "HU_" + c.Id + "_Equippable";
                        var ec = eqGo.GetComponent<Equippable_Cuke>();
                        if (ec != null)
                        {
                            ec.ClearDrugEffects = false; // never cancel Molly/Blotter while hydrating/calming
                            ec.BaseEnergyGain = c.Id is "coffee" or "energy_drink" ? 25f : 5f;
                            ec.MinEnergyGain = ec.BaseEnergyGain;
                            ec.HealthGain = c.Id == "water_bottle" ? 5f : 0f;
                            ec.TrashPrefab = null;
                            if (model != null) AttachVisualToEquippable(eqGo, model, c.Id == "water_bottle" || c.Id == "herbal_tea" ? 0.145f : 0.115f);
                            def.Equippable = ec;
                        }
                    }
                    else if (!c.IsDrink && model != null && def.Equippable != null)
                    {
                        var eqGo = UnityEngine.Object.Instantiate(def.Equippable.gameObject, Holder(), false);
                        eqGo.name = "HU_" + c.Id + "_Equippable";
                        AttachVisualToEquippable(eqGo, model, c.Id == "gum" ? 0.065f : c.Id == "narcan" ? 0.11f : 0.085f);
                        def.Equippable = eqGo.GetComponent<GameEquippable>();
                    }
                    Log.Msg($"Consumables: configured equippable for {c.Id} (drink={c.IsDrink}, type={def.Equippable?.GetIl2CppType().Name})");
                }
                catch (Exception e) { Log.Err("Consumables.OnWorldLoaded " + c.Id, e); }
            }
        }

        internal static void AttachVisualToEquippable(GameObject eqGo, GameObject modelTemplate, float targetHeight)
        {
            Transform anchor = null;
            foreach (var r in eqGo.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (anchor == null) anchor = r.transform.parent != null && r.transform.parent != eqGo.transform ? r.transform.parent : r.transform;
                r.enabled = false;
            }
            anchor ??= eqGo.transform;
            var copy = UnityEngine.Object.Instantiate(modelTemplate, anchor, false);
            copy.name = "HU_Visual";
            foreach (var col in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
            copy.SetActive(true);
            float h = 0f;
            bool any = false; var b = new Bounds();
            foreach (var mf in copy.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = anchor.InverseTransformPoint(mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (any) h = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (h > 0.0001f) copy.transform.localScale *= targetHeight / h;
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
        }

        internal static void OnDrinkEffectsApplied(Equippable_Cuke ec)
        {
            // A replicated remote equippable must never change this player's needs or quantity.
            if (Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance?.Equippable != ec) return;
            var id = ec?.itemInstance?.ID;
            if (id == null || !id.StartsWith(Ns + ":")) return;
            string shortId = id.Substring(Ns.Length + 1);
            if (ec.itemInstance != null) _drinkQtyCheck = (ec.itemInstance, ec.itemInstance.Quantity, Time.time + 0.15f);
            DrugNeeds.ApplyConsumable(shortId);
        }

        // ---------------- non-drink equip / prompt / consume ----------------

        internal static void OnEquip(GameEquippable eq, GameItemInstance item)
        {
            var spec = SpecOf(item?.ID);
            if (spec == null || spec.IsDrink) return;
            EnsurePromptData();
            if (_promptData != null && InputPromptsManager.Instance != null)
            {
                if (InputPromptsManager.Instance.HasActivePrompt(_promptData.Id))
                    InputPromptsManager.Instance.UnloadModule(_promptData);
                InputPromptsManager.Instance.LoadModule(_promptData, _promptData.Position, spec.Verb);
                InputPromptsManager.Instance.UpdateDisplayTextOverride(_promptData.Id, spec.Verb);
                InputPromptsManager.Instance.RefreshInputPrompts();
            }
        }

        internal static void OnUnequip(GameEquippable eq, string prevId = null, GameEquippable nextEq = null)
        {
            if (_activeEq != null && (eq == null || _activeEq == eq)) CancelSequence();
            var spec = SpecOf(prevId ?? eq?.itemInstance?.ID);
            if (spec == null || spec.IsDrink) return;
            if (_promptData != null && InputPromptsManager.Instance != null)
            {
                var ipm = InputPromptsManager.Instance;
                ipm._promptTextOverrides?.Remove(_promptData.Id);
                {
                    ipm.ShowHideActivePrompt(_promptData.Id, false);
                    ipm.UnloadModule(_promptData.Id);
                    ipm.UnloadModule(_promptData);
                }
                ipm.RefreshInputPrompts();
            }
        }

        private static void EnsurePromptData()
        {
            if (_promptData != null) return;
            try
            {
                foreach (var p in Resources.FindObjectsOfTypeAll<Product_Equippable>())
                {
                    if (p?._consumeInputPrompt != null) { _promptData = UnityEngine.Object.Instantiate(p._consumeInputPrompt); _promptData.Id = "HU_ConsumableUse"; break; }
                }
            }
            catch { }
        }

        internal static bool TryUseEquipped(GameEquippable eq)
        {
            if (eq == null) return false;
            var ec = eq.TryCast<Equippable_Cuke>();
            if (ec != null)
            {
                if (ec.IsDrinking) return true;
                ec.Drink();
                Log.Msg($"Consumables: started stock drink for {eq.itemInstance?.ID} (qty={eq.itemInstance?.Quantity})");
                return true;
            }
            var spec = SpecOf(eq.itemInstance?.ID);
            if (spec != null && !spec.IsDrink)
            {
                BeginSequence(eq, spec.Id);
                return true;
            }
            return false;
        }

        internal static void OnEquippableUpdate(GameEquippable eq)
        {
            if (_activeEq != null || eq == null) return;
            var spec = SpecOf(eq.itemInstance?.ID);
            if (spec == null || spec.IsDrink) return;
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            if (inv?.Equippable != eq) return;
            if (GameInput.IsTyping || Il2CppScheduleOne.UI.PauseMenu.Instance?.IsPaused == true) return;
            if (Il2CppScheduleOne.UI.Phone.Phone.Instance?.IsOpen == true) return;
            if (PlayerSingleton<PlayerCamera>.Instance?.ActiveUIElementCount > 0) return;
            if (GameInput.GetButtonDown(GameInput.ButtonCode.PrimaryClick))
                BeginSequence(eq, spec.Id);
        }

        private static void BeginSequence(GameEquippable eq, string id)
        {
            if (_activeEq != null || eq.itemInstance == null || eq.itemInstance.Quantity < 1) return;
            try
            {
                var cam = Camera.main;
                if (cam == null) return;
                _activeEq = eq;
                _activeId = id;
                _seqStarted = Time.time;

                _seqRoot = new GameObject("HU_ConsumeItem_" + id);
                _seqRoot.transform.SetParent(cam.transform, false);
                var model = LabArt.Model(id);
                _seqProp = UnityEngine.Object.Instantiate(model, _seqRoot.transform, false);
                foreach (var col in _seqProp.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                _seqProp.SetActive(true);
                NormalizeProp(_seqProp, id == "gum" ? 0.055f : id == "narcan" ? 0.095f : 0.075f);

                if (id == "gum")
                {
                    _seqSub = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.DestroyImmediate(_seqSub.GetComponent<Collider>());
                    _seqSub.transform.SetParent(_seqRoot.transform, false);
                    _seqSub.transform.localScale = new Vector3(0.018f, 0.004f, 0.008f);
                    var mr = _seqSub.GetComponent<MeshRenderer>();
                    var mat = new Material(mr.sharedMaterial);
                    mat.color = new Color(0.88f, 0.98f, 0.94f, 1f);
                    TempMats.Add(mat);
                    mr.sharedMaterial = mat;
                    _seqSub.SetActive(false);
                }
                else if (id == "narcan")
                {
                    _seqSub = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    UnityEngine.Object.DestroyImmediate(_seqSub.GetComponent<Collider>());
                    _seqSub.transform.SetParent(_seqRoot.transform, false);
                    _seqSub.transform.localScale = Vector3.one * 0.012f;
                    var mr = _seqSub.GetComponent<MeshRenderer>();
                    var mat = new Material(mr.sharedMaterial);
                    mat.color = new Color(0.95f, 0.97f, 1f, 0.65f);
                    TempMats.Add(mat);
                    mr.sharedMaterial = mat;
                    _seqSub.SetActive(false);
                }

                int viewLayer = -1;
                foreach (var r in eq.GetComponentsInChildren<Renderer>(true))
                {
                    if (viewLayer < 0) viewLayer = r.gameObject.layer;
                    HiddenRenderers.Add((r, r.enabled));
                    r.enabled = false;
                }
                SetLayer(_seqRoot.transform, viewLayer >= 0 ? viewLayer : eq.gameObject.layer);
                Log.Msg($"Consumables: {id} sequence started (qty={eq.itemInstance.Quantity})");
            }
            catch (Exception e) { Log.Err("Consumables.BeginSequence", e); CancelSequence(); }
        }

        internal static void Tick()
        {
            if (_drinkQtyCheck.HasValue && Time.time >= _drinkQtyCheck.Value.checkAt)
            {
                var chk = _drinkQtyCheck.Value;
                _drinkQtyCheck = null;
                try
                {
                    if (Core.WorldLoaded && chk.inst != null && chk.inst.Quantity >= chk.beforeQty)
                    {
                        var pInv = PlayerSingleton<PlayerInventory>.Instance;
                        if (pInv != null)
                        {
                            for (int i = 0; i < pInv.hotbarSlots.Count; i++)
                            {
                                var s = pInv.hotbarSlots[i];
                                if (s?.ItemInstance == chk.inst)
                                {
                                    if (s.Quantity <= 1) s.ClearStoredInstance(false);
                                    else s.ChangeQuantity(-1, false);
                                    Log.Msg($"Consumables: drink {chk.inst.ID} qty {chk.beforeQty} -> {s.Quantity}");
                                    break;
                                }
                            }
                        }
                    }
                }
                catch (Exception e) { Log.Warn("Consumables drink qty check: " + e.Message); }
            }
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            var curEq = Core.WorldLoaded ? inv?.Equippable : null;
            string curId = curEq?.itemInstance?.ID;
            if (curEq != _lastEquipped || curId != _lastEquippedId)
            {
                // Unequip destroys the viewmodel GameObject, so Unity's `!= null` returns false even when _lastEquippedId was set.
                if (_lastEquipped != null || !string.IsNullOrEmpty(_lastEquippedId)) OnUnequip(_lastEquipped, _lastEquippedId, curEq);
                _lastEquipped = curEq;
                _lastEquippedId = curId;
                if (curEq != null) OnEquip(curEq, curEq.itemInstance);
            }
            if (_activeEq == null && curEq != null) OnEquippableUpdate(curEq);

            if (_activeEq == null) { if (_seqRoot != null) CancelSequence(); return; }
            try
            {
                if (!Core.WorldLoaded || inv?.Equippable != _activeEq || Player.Local?.Health?.IsAlive == false) { CancelSequence(); return; }
                float t = Time.time - _seqStarted;
                float Ease(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

                if (_activeId == "gum")
                {
                    float lift = Ease(t / 0.35f) * (1f - Ease((t - 1.0f) / 0.35f));
                    _seqProp.transform.localPosition = Vector3.Lerp(new Vector3(0.14f, -0.14f, 0.36f), new Vector3(0.06f, -0.09f, 0.28f), lift);
                    _seqProp.transform.localRotation = Quaternion.Euler(15f, 25f, 10f);
                    if (_seqSub != null)
                    {
                        float pop = Ease((t - 0.3f) / 0.65f);
                        _seqSub.SetActive(t >= 0.25f && t < 1.05f);
                        _seqSub.transform.localPosition = Vector3.Lerp(new Vector3(0.06f, -0.07f, 0.28f), new Vector3(0.01f, -0.04f, 0.10f), pop);
                    }
                    if (t >= 1.35f) CommitSequence();
                }
                else if (_activeId == "narcan")
                {
                    float up = Ease(t / 0.45f) * (1f - Ease((t - 0.95f) / 0.35f));
                    _seqProp.transform.localPosition = Vector3.Lerp(new Vector3(0.14f, -0.15f, 0.36f), new Vector3(0.012f, -0.055f, 0.14f), up);
                    _seqProp.transform.localRotation = Quaternion.Euler(-20f * up, 0f, 0f);
                    if (_seqSub != null)
                    {
                        bool mist = t >= 0.50f && t < 0.85f;
                        _seqSub.SetActive(mist);
                        if (mist)
                        {
                            float m = (t - 0.50f) / 0.35f;
                            _seqSub.transform.localPosition = new Vector3(0.012f, -0.02f + m * 0.035f, 0.13f - m * 0.03f);
                            _seqSub.transform.localScale = Vector3.one * Mathf.Lerp(0.012f, 0.045f, m);
                        }
                    }
                    if (t >= 1.30f) CommitSequence();
                }
                else // recovery_snack
                {
                    float lift = Ease(t / 0.55f) * (1f - Ease((t - 0.95f) / 0.35f));
                    _seqProp.transform.localPosition = Vector3.Lerp(new Vector3(0.14f, -0.14f, 0.36f), new Vector3(0.015f, -0.05f, 0.12f), lift);
                    _seqProp.transform.localRotation = Quaternion.Euler(20f * lift, 20f, 0f);
                    _seqProp.SetActive(t < 1.1f);
                    if (t >= 1.30f) CommitSequence();
                }
            }
            catch (Exception e) { Log.Err("Consumables.Tick", e); CancelSequence(); }
        }

        private static void CommitSequence()
        {
            string id = _activeId;
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            int before = _activeEq?.itemInstance?.Quantity ?? 0;
            CancelSequence();
            try
            {
                if (inv?.equippedSlot != null && inv.equippedSlot.ItemInstance != null)
                {
                    if (inv.equippedSlot.Quantity <= 1) inv.equippedSlot.ClearStoredInstance(false);
                    else inv.equippedSlot.ChangeQuantity(-1, false);
                }
                int after = inv?.equippedSlot?.ItemInstance?.Quantity ?? 0;
                Log.Msg($"Consumables: {id} consumed (before={before}, now={after})");
                DrugNeeds.ApplyConsumable(id);
            }
            catch (Exception e) { Log.Err("Consumables.CommitSequence", e); }
        }

        internal static void CancelSequence()
        {
            foreach (var (r, en) in HiddenRenderers) if (r != null) r.enabled = en;
            HiddenRenderers.Clear();
            if (_seqRoot != null) UnityEngine.Object.Destroy(_seqRoot);
            foreach (var m in TempMats) if (m != null) UnityEngine.Object.Destroy(m);
            TempMats.Clear();
            _seqRoot = null; _seqProp = null; _seqSub = null; _activeEq = null; _activeId = null;
        }

        private static void NormalizeProp(GameObject root, float size)
        {
            bool found = false; var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = root.transform.InverseTransformPoint(mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                    if (!found) { b = new Bounds(p, Vector3.zero); found = true; } else b.Encapsulate(p);
                }
            }
            if (!found) return;
            float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (max > 0.0001f) root.transform.localScale *= size / max;
        }

        private static void SetLayer(Transform root, int layer)
        { root.gameObject.layer = layer; for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i), layer); }
    }

    [HarmonyPatch(typeof(Equippable_Cuke), nameof(Equippable_Cuke.ApplyEffects))]
    internal static class ConsumableCukeApplyPatch
    {
        private static void Postfix(Equippable_Cuke __instance)
        {
            try { Consumables.OnDrinkEffectsApplied(__instance); }
            catch (Exception e) { Log.Err("ConsumableCukeApplyPatch", e); }
        }
    }
}

