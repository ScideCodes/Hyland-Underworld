using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.PlayerScripts;

namespace HylandUnderworld
{
    /// <summary>First-person item choreography. Inventory removal and effects still use the game's Consume routine.</summary>
    internal static class DrugConsume
    {
        private static Product_Equippable _equipped;
        private static GameObject _root, _pill, _cups, _bottle, _liquid, _joint;
        private static Material[] _jointClean, _jointStained;
        private static GameObject _pipe; private static readonly List<GameObject> _bits = new List<GameObject>(); private static Vector3 _bowl;
        private static LineRenderer _stream;
        private static Vector3 _bottleMouth, _liquidFullScale;
        private static float _cupHeight, _cupWidth;
        private static float _started;
        private static string _drug;
        private static bool _committing;
        internal static bool CaptureNext;
        private static bool _capture;
        private static int _captures, _sequence;
        private static readonly List<(Renderer renderer, bool enabled)> Hidden = new List<(Renderer, bool)>();
        private static readonly List<Material> Materials = new List<Material>();
        internal static bool Custom(Product_Equippable eq) => DrugFx.DrugOf(eq?.itemInstance?.ID) is "molly" or "xanax" or "oxy" or "blotter" or "lean";
        // PCP: our dip-the-joint prelude, then the game's own joint-smoking animation plays as usual.
        // Pipe drugs: load the pipe our own way (crack rock, tar blob, DMT crystals), then the game's pipe animation smokes it.
        private static bool Prelude(Product_Equippable eq) => DrugFx.DrugOf(eq?.itemInstance?.ID) is "pcp" or "crack" or "tar" or "dmt";

        internal static bool SuppressStock(ProductConsumeAnimation animation)
        {
            var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<PlayerInventory>.Instance;
            var eq = inv?.Equippable?.TryCast<Product_Equippable>();
            return Custom(eq) && eq.consumeAnimation == animation;
        }

        // False suppresses the stock animation until our sequence reaches the mouth.
        internal static bool Begin(Product_Equippable eq)
        {
            if (!(Custom(eq) || Prelude(eq)) || _committing) return true;
            var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<PlayerInventory>.Instance;
            if (inv?.Equippable != eq) return true; // not our local viewmodel (e.g. a remote player): let the game consume natively
            if (_equipped != null || eq.itemInstance == null || eq.itemInstance.Quantity < 1) return false;
            try
            {
                _equipped = eq; _drug = DrugFx.DrugOf(eq.itemInstance.ID);
                _capture = CaptureNext; CaptureNext = false; _captures = 0; _sequence++;
                var camera = Camera.main;
                if (camera == null) throw new InvalidOperationException("No player camera");
                _root = new GameObject("HU_Consume_" + _drug);
                _root.transform.SetParent(camera.transform, false);
                if (_drug == "pcp") BuildPcp();
                else if (_drug is "crack" or "tar" or "dmt") BuildPipe();
                else if (_drug != "lean")
                {
                    _pill = CopyMeshes(LabArt.Model(_drug).transform, _root.transform, "OralDose", null, true);
                    Normalize(_pill, _drug == "blotter" ? .025f : _drug == "xanax" ? .032f : .024f);
                }
                else BuildLean();
                int viewLayer = -1;
                foreach (var renderer in eq.GetComponentsInChildren<Renderer>(true))
                { if (viewLayer < 0) viewLayer = renderer.gameObject.layer; Hidden.Add((renderer, renderer.enabled)); renderer.enabled = false; }
                // first-person viewmodel layer like the held item: on the world layer other cameras (third person, mirrors) saw it
                SetLayer(_root.transform, viewLayer >= 0 ? viewLayer : eq.gameObject.layer);
                eq.consumingInProgress = true;
                _started = Time.time;
                Log.Msg($"DrugConsume: {_drug} custom sequence started; quantity={eq.itemInstance.Quantity}");
                Tick();
            }
            catch (Exception e) { Log.Err("DrugConsume.Begin", e); Cancel(); }
            return false;
        }

        private static void BuildLean()
        {
            Il2CppScheduleOne.MiniGames.BeerPongCup donor = null;
            foreach (var cup in Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.MiniGames.BeerPongCup>())
                if (cup.GetComponentsInChildren<MeshFilter>(true).Length > 0) { donor = cup; break; }
            if (donor == null) throw new InvalidOperationException("Game cup mesh unavailable");
            _cups = new GameObject("DoubleCup"); _cups.transform.SetParent(_root.transform, false);
            // Copy only meshes/materials, never the beer-pong behavior or colliders.
            var outer = CopyMeshes(donor.transform, _cups.transform, "OuterCup", new Color(0.94f, 0.93f, 0.89f), false, donor._liquidObject?.transform);
            var cupBounds = Normalize(outer, 0.12f);
            // Inset from the polygonal inner wall, including the wall's thickness and flat faces between rim vertices.
            _cupHeight = cupBounds.size.y * .94f; _cupWidth = cupBounds.size.x * .94f - .0065f;
            var inner = UnityEngine.Object.Instantiate(outer, _cups.transform, false);
            inner.name = "InnerCup"; inner.transform.localPosition = new Vector3(0, 0.018f, 0);
            inner.transform.localScale *= 0.94f;
            if (donor._liquidObject != null)
            {
                _liquid = CopyMeshes(donor._liquidObject.transform, _cups.transform, "PurpleDrink", new Color(0.36f, 0.06f, 0.56f));
                var liquidBounds = Normalize(_liquid, 1f);
                _liquid.transform.localScale = Vector3.Scale(_liquid.transform.localScale, new Vector3(_cupWidth / liquidBounds.size.x, .0015f / liquidBounds.size.y, (cupBounds.size.z * .94f - .0065f) / liquidBounds.size.z));
                _liquidFullScale = _liquid.transform.localScale;
                _liquid.SetActive(false);
            }
            _bottle = CopyMeshes(LabArt.Model("lean").transform, _root.transform, "LeanBottle");
            Normalize(_bottle, 0.145f);
            foreach (var part in _bottle.GetComponentsInChildren<MeshRenderer>(true))
                if (part.name.StartsWith("Lid", StringComparison.OrdinalIgnoreCase) || part.name.StartsWith("Cap", StringComparison.OrdinalIgnoreCase))
                {
                    // The cap is off while pouring. Anchor the stream to the exposed neck, not a screen coordinate.
                    _bottleMouth = _bottle.transform.InverseTransformPoint(part.bounds.center - _bottle.transform.up * (part.bounds.size.y * .4f));
                    part.gameObject.SetActive(false);
                }
            var streamObject = new GameObject("PourStream"); streamObject.transform.SetParent(_root.transform, false);
            _stream = streamObject.AddComponent<LineRenderer>(); _stream.useWorldSpace = false; _stream.positionCount = 2;
            _stream.startWidth = 0.004f; _stream.endWidth = 0.003f;
            var material = new Material(_liquid.GetComponentInChildren<MeshRenderer>(true).sharedMaterial);
            Tint(material, new Color(0.40f, 0.06f, 0.62f)); Materials.Add(material);
            _stream.sharedMaterial = material; _stream.enabled = false;
            Log.Msg($"DrugConsume: Lean double cup uses game donor '{donor.name}', inner size={_cupWidth:F3}x{_cupHeight:F3}");
        }

        private static void BuildPcp()
        {
            // The joint is the one the game's weed smoking animation holds; the bottle is our PCP model.
            ProductConsumeAnimation weed = null;
            foreach (var a in Resources.FindObjectsOfTypeAll<ProductConsumeAnimation>())
                if (a.gameObject.name.StartsWith("WeedConsumeAnimation") && a.GetComponentsInChildren<MeshFilter>(true).Length > 0) { weed = a; break; }
            if (weed == null) throw new InvalidOperationException("Game joint mesh unavailable");
            Transform jointSrc = null;
            foreach (var f in weed.GetComponentsInChildren<MeshFilter>(true))
                if (f.name.IndexOf("joint", StringComparison.OrdinalIgnoreCase) >= 0 || f.sharedMesh?.name.IndexOf("joint", StringComparison.OrdinalIgnoreCase) >= 0) { jointSrc = f.transform; break; }
            if (jointSrc == null)
            {
                Log.Msg("DrugConsume: pcp joint donor meshes: " + string.Join(", ", System.Linq.Enumerable.Select(weed.GetComponentsInChildren<MeshFilter>(true), f => f.name + "/" + f.sharedMesh?.name)));
                jointSrc = weed.GetComponentsInChildren<MeshFilter>(true)[0].transform;
            }
            _joint = CopyMeshes(jointSrc, _root.transform, "Joint", null, true);
            Normalize(_joint, 0.09f);
            var r = _joint.GetComponentInChildren<MeshRenderer>(true);
            _jointClean = r.sharedMaterials; _jointStained = new Material[_jointClean.Length];
            for (int i = 0; i < _jointClean.Length; i++)
            {
                // soaked in PCP: a wet, yellow-brown stain
                var m = new Material(_jointClean[i]); Tint(m, new Color(0.33f, 0.22f, 0.09f)); Materials.Add(m); _jointStained[i] = m;
            }
            _bottle = CopyMeshes(LabArt.Model("pcp").transform, _root.transform, "PcpBottle");
            Normalize(_bottle, 0.12f);
            foreach (var part in _bottle.GetComponentsInChildren<MeshRenderer>(true))
                if (part.name.StartsWith("Lid", StringComparison.OrdinalIgnoreCase) || part.name.StartsWith("Cap", StringComparison.OrdinalIgnoreCase)) part.gameObject.SetActive(false); // open bottle
            Log.Msg($"DrugConsume: pcp joint from '{weed.name}/{jointSrc.name}'");
        }

        private static void BuildPipe()
        {
            ProductConsumeAnimation meth = null;
            foreach (var a in Resources.FindObjectsOfTypeAll<ProductConsumeAnimation>())
                if (a.gameObject.name.StartsWith("MethConsumeAnimation") && a.GetComponentsInChildren<MeshFilter>(true).Length > 0) { meth = a; break; }
            if (meth == null) throw new InvalidOperationException("Game pipe mesh unavailable");
            Transform pipeSrc = null;
            foreach (var f in meth.GetComponentsInChildren<MeshFilter>(true))
                if (f.name.IndexOf("pipe", StringComparison.OrdinalIgnoreCase) >= 0) { pipeSrc = f.transform; break; }
            Log.Msg("DrugConsume: pipe donor meshes: " + string.Join(", ", System.Linq.Enumerable.Select(meth.GetComponentsInChildren<MeshFilter>(true), f => f.name)));
            _pipe = CopyMeshes(pipeSrc ?? meth.transform, _root.transform, "Pipe", null, pipeSrc != null);
            var b = Normalize(_pipe, 0.13f);
            _bowl = new Vector3(b.extents.x - b.extents.y, b.extents.y * 1.25f, 0); // top of the bulb at the +x end of the stem (pipe space)
            _bowl /= Mathf.Max(0.0001f, _pipe.transform.localScale.x); // Normalize returns scaled bounds; TransformPoint scales again
            int n = _drug == "dmt" ? 6 : 1;
            for (int i = 0; i < n; i++)
            {
                var bit = CopyMeshes(LabArt.Model(_drug).transform, _root.transform, "Dose" + i, null, true);
                Normalize(bit, _drug == "dmt" ? 0.011f : _drug == "tar" ? 0.026f : 0.022f);
                _bits.Add(bit);
            }
        }

        // Flatten the donor renderer hierarchy while preserving each mesh's transform relative to its source.
        private static GameObject CopyMeshes(Transform source, Transform parent, string name, Color? color = null, bool single = false, Transform exclude = null)
        {
            var root = new GameObject(name); root.transform.SetParent(parent, false);
            var space = new GameObject("Meshes").transform; space.SetParent(root.transform, false);
            space.localScale = source.localScale;
            foreach (var mesh in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if (name == "OuterCup" && (mesh.name.IndexOf("Collider", StringComparison.OrdinalIgnoreCase) >= 0 || (mesh.name.Contains("LOD") && !mesh.name.Contains("LOD0")))) continue;
                if (exclude != null && (mesh.transform == exclude || mesh.transform.IsChildOf(exclude))) continue;
                var renderer = mesh.GetComponent<MeshRenderer>();
                if (renderer == null || mesh.sharedMesh == null) continue;
                var part = new GameObject(mesh.name); part.transform.SetParent(space, false);
                part.transform.localPosition = source.InverseTransformPoint(mesh.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * mesh.transform.rotation;
                var s = source.lossyScale; var m = mesh.transform.lossyScale;
                part.transform.localScale = new Vector3(m.x / s.x, m.y / s.y, m.z / s.z);
                part.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var copy = part.AddComponent<MeshRenderer>();
                var mats = renderer.sharedMaterials;
                if (color.HasValue)
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        var material = new Material(mats[i]); Tint(material, color.Value); Materials.Add(material); mats[i] = material;
                    }
                copy.sharedMaterials = mats;
                copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; copy.receiveShadows = false;
                if (single) break;
            }
            if (space.childCount == 0)
                Log.Msg($"DrugConsume: {name} copied nothing from {source.name}: " + string.Join(", ", System.Linq.Enumerable.Select(source.GetComponentsInChildren<MeshFilter>(true), f => $"{f.name}(mesh={(f.sharedMesh != null)} r={(f.GetComponent<MeshRenderer>() != null)})")));
            return root;
        }

        private static void Tint(Material material, Color color)
        {
            // Schedule1_Lit uses _Color for a TEXTURE and _Tint for its color; URP/Lit uses _BaseColor.
            for (int i = 0; i < material.shader.GetPropertyCount(); i++)
            {
                string p = material.shader.GetPropertyName(i);
                var type = material.shader.GetPropertyType(i);
                if (type == UnityEngine.Rendering.ShaderPropertyType.Color && (p is "_BaseColor" or "_Color" or "_LiquidColor" or "_TintColor" or "_Tint" or "_MainColor")) material.SetColor(p, color);
                if (type == UnityEngine.Rendering.ShaderPropertyType.Texture && (p is "_BaseMap" or "_MainTex" or "_Color")) material.SetTexture(p, null);
            }
        }

        private static Bounds Normalize(GameObject root, float size)
        {
            // Mesh-local bounds also work for assets held under an inactive parent.
            bool found = false; var bounds = new Bounds();
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = mesh.sharedMesh.bounds;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            var p = root.transform.InverseTransformPoint(mesh.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3(x, y, z))));
                            if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; } else bounds.Encapsulate(p);
                        }
            }
            if (!found) throw new InvalidOperationException("No meshes for " + root.name);
            for (int i = 0; i < root.transform.childCount; i++) root.transform.GetChild(i).localPosition -= bounds.center;
            root.transform.localScale = Vector3.one * (size / Mathf.Max(0.001f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z))));
            return new Bounds(Vector3.zero, Vector3.Scale(bounds.size, root.transform.localScale));
        }

        private static void SetLayer(Transform root, int layer)
        { root.gameObject.layer = layer; for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i), layer); }
        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        internal static void Tick()
        {
            if (_equipped == null) { if (_root != null) Cancel(); return; }
            try
            {
                var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<PlayerInventory>.Instance;
                if (!Core.WorldLoaded || inv?.Equippable != _equipped || Player.Local?.Health?.IsAlive == false) { Cancel(); return; }
                float t = Time.time - _started;
                if (_drug is "crack" or "tar" or "dmt")
                {
                    // pipe comes up held bowl-up; the dose drops in; tar is pressed and the pipe is turned over a flame
                    var rest = new Vector3(0.05f, -0.1f, 0.33f);
                    _pipe.transform.localPosition = Vector3.Lerp(rest + Vector3.down * 0.2f, rest, Ease(t / 0.45f));
                    float heat = _drug == "tar" ? Ease((t - 1.5f) / 0.3f) * (1f - Ease((t - 2.5f) / 0.3f)) : 0f;
                    _pipe.transform.localRotation = Quaternion.Euler(-15f, 0, 25f * Mathf.Sin(t * 9f) * heat);
                    var bowl = _pipe.transform.TransformPoint(_bowl);
                    for (int i = 0; i < _bits.Count; i++)
                    {
                        float start = 0.55f + i * 0.12f, k = Ease((t - start) / 0.4f);
                        var from = bowl + _pipe.transform.up * 0.09f + _pipe.transform.right * (0.01f * (i - _bits.Count / 2f));
                        _bits[i].transform.position = Vector3.Lerp(from, bowl, k * k);
                        _bits[i].transform.localRotation = Quaternion.Euler(t * 200f * (1 - k), i * 40f, 0);
                        _bits[i].SetActive(t > start - 0.15f);
                    }
                    if (_drug == "tar" && _bits.Count > 0)
                    {
                        // pressed into the bowl: flatten once it lands
                        float press = Ease((t - 1.1f) / 0.3f);
                        var sc = _bits[0].transform.localScale; float m = Mathf.Max(sc.x, Mathf.Max(sc.y, sc.z));
                        _bits[0].transform.localScale = new Vector3(m, Mathf.Lerp(m, m * 0.35f, press), m);
                    }
                    _pipe.transform.localPosition += Vector3.down * (0.2f * Ease((t - 2.9f) / 0.3f));
                    Capture(t, 0.9f, 1, "load"); Capture(t, 1.6f, 2, "loaded"); if (_drug == "tar") Capture(t, 2.0f, 4, "heat");
                    if (t >= (_drug == "tar" ? 3.2f : 2.4f)) Commit();
                }
                else if (_drug == "pcp")
                {
                    // bottle rises left; joint comes in from the right, tips down into the bottle, soaks, comes out stained
                    var bottleRest = new Vector3(-0.045f, -0.12f, 0.36f);
                    _bottle.transform.localPosition = Vector3.Lerp(bottleRest + Vector3.down * 0.22f, bottleRest, Ease(t / 0.5f)) + Vector3.down * (0.22f * Ease((t - 2.6f) / 0.4f));
                    _bottle.transform.localRotation = Quaternion.Euler(-12f, 0, 0);
                    float over = Ease((t - 0.5f) / 0.5f), dip = Ease((t - 1.0f) / 0.35f) * (1f - Ease((t - 2.0f) / 0.35f)), away = Ease((t - 2.4f) / 0.4f);
                    var above = bottleRest + new Vector3(0, 0.085f, 0);
                    var pos = Vector3.Lerp(new Vector3(0.14f, -0.13f, 0.40f), above, over) + Vector3.down * (0.045f * dip);
                    _joint.transform.localPosition = Vector3.Lerp(pos, new Vector3(0.05f, -0.2f, 0.3f), away);
                    _joint.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(20f, 90f, over)); // long axis turns vertical over the bottle
                    var jr = _joint.GetComponentInChildren<MeshRenderer>(true);
                    if (jr != null) jr.sharedMaterials = t > 1.5f ? _jointStained : _jointClean;
                    Capture(t, 0.9f, 1, "over"); Capture(t, 1.5f, 2, "dip"); Capture(t, 2.3f, 4, "stained");
                    if (t >= 2.9f) Commit();
                }
                else if (_drug != "lean")
                {
                    _pill.transform.localPosition = Vector3.Lerp(new Vector3(0.13f, -0.13f, 0.38f), new Vector3(0.012f, -0.045f, 0.11f), Ease(t / 0.9f));
                    _pill.transform.localRotation = Quaternion.Euler(25f, 30f + 70f * Ease(t / 0.9f), 10f);
                    _pill.SetActive(t < 0.95f);
                    Capture(t, 0.5f, 1, "mouth");
                    if (t >= 1.4f) Commit();
                }
                else
                {
                    var rest = new Vector3(-0.08f, -0.14f, 0.43f);
                    var mouth = new Vector3(-0.015f, -0.075f, 0.17f);
                    float sip = Ease((t - 2.7f) / 0.8f) * (1f - Ease((t - 3.9f) / 0.7f));
                    _cups.transform.localPosition = Vector3.Lerp(rest + Vector3.down * (0.25f * (1f - Ease(t / 0.55f))), mouth, sip);
                    _cups.transform.localRotation = Quaternion.Euler(-40f * sip, 0, 0);
                    float pour = Ease((t - 0.65f) / 0.45f) * (1f - Ease((t - 2.15f) / 0.4f));
                    _bottle.transform.localPosition = Vector3.Lerp(new Vector3(0.17f, -0.13f, 0.45f), new Vector3(0.015f, 0.015f, 0.43f), pour);
                    _bottle.transform.localRotation = Quaternion.Euler(0, 0, 110f * pour);
                    _bottle.SetActive(t < 2.65f);
                    _stream.enabled = t > 1.05f && t < 2.18f;
                    if (_liquid != null)
                    {
                        float fill = Mathf.Lerp(.12f, .86f, Ease((t - 1.05f) / 1.1f)) - .38f * Ease((t - 3.2f) / .65f);
                        float taper = Mathf.Lerp(.50f, 1f, fill);
                        _liquid.transform.localScale = Vector3.Scale(_liquidFullScale, new Vector3(taper, 1, taper));
                        _liquid.transform.localPosition = new Vector3(0, .018f + _cupHeight * (fill - .5f), 0);
                        _liquid.SetActive(t > 1.08f);
                        _stream.SetPosition(1, _root.transform.InverseTransformPoint(_liquid.transform.position));
                    }
                    _stream.SetPosition(0, _root.transform.InverseTransformPoint(_bottle.transform.TransformPoint(_bottleMouth)));
                    Capture(t, 1.6f, 1, "pour"); Capture(t, 3.5f, 2, "sip");
                    Capture(t, 2.2f, 4, "filled"); Capture(t, 3.05f, 8, "sip_start");
                    if (t >= 4.7f) Commit();
                }
            }
            catch (Exception e) { Log.Err("DrugConsume.Tick", e); Cancel(); }
        }

        private static void Commit()
        {
            var eq = _equipped; var drug = _drug; var item = eq.itemInstance; int before = item.Quantity;
            Cancel();
            try
            {
                _committing = true;
                eq.Consume();
                Log.Msg($"DrugConsume: {drug} reached mouth; stock consume committed once (before={before}, now={item.Quantity})");
            }
            finally { _committing = false; }
        }

        private static void Capture(float time, float at, int bit, string phase)
        {
            if (!_capture || time < at || (_captures & bit) != 0) return;
            _captures |= bit;
            new HuShotCommand().ExecuteCommand(new List<string> { $"custom_{_drug}_{_sequence}_{phase}" });
        }

        internal static void BeforeUnequip(Product_Equippable eq)
        {
            if(eq == _equipped) { Cancel(); Log.Msg("DrugConsume: cancelled before unequip; no inventory committed"); }
        }
        internal static void Cancel()
        {
            if (_equipped != null) _equipped.consumingInProgress = false;
            foreach (var (renderer, enabled) in Hidden) if (renderer != null) renderer.enabled = enabled;
            Hidden.Clear();
            if (_root != null) UnityEngine.Object.Destroy(_root);
            foreach (var material in Materials) if (material != null) UnityEngine.Object.Destroy(material);
            Materials.Clear(); _root = null; _equipped = null; _pill = _cups = _bottle = _liquid = _joint = _pipe = null; _bits.Clear(); _jointClean = _jointStained = null; _stream = null;
        }
    }

    [HarmonyPatch(typeof(Product_Equippable), nameof(Product_Equippable.Consume))]
    internal static class DrugConsumePatch
    { private static bool Prefix(Product_Equippable __instance) => DrugConsume.Begin(__instance); }

    [HarmonyPatch(typeof(ProductConsumeAnimation), nameof(ProductConsumeAnimation.StartPrepare))]
    internal static class DrugPrepareAnimationPatch
    { private static bool Prefix(ProductConsumeAnimation __instance) => !DrugConsume.SuppressStock(__instance); }

    [HarmonyPatch(typeof(ProductConsumeAnimation), nameof(ProductConsumeAnimation.StartConsume))]
    internal static class DrugConsumeAnimationPatch
    { private static bool Prefix(ProductConsumeAnimation __instance) => !DrugConsume.SuppressStock(__instance); }

    [HarmonyPatch(typeof(Product_Equippable), nameof(Product_Equippable.EffectsApplyDelay), MethodType.Getter)]
    internal static class DrugConsumeDelayPatch
    { private static void Postfix(Product_Equippable __instance, ref float __result) { if (DrugConsume.Custom(__instance)) __result = 0f; } }
}

namespace HylandUnderworld
{
    [HarmonyPatch(typeof(Il2CppScheduleOne.Product.Product_Equippable), nameof(Il2CppScheduleOne.Product.Product_Equippable.Unequip))]
    internal static class DrugUnequipPatch
    { private static void Prefix(Il2CppScheduleOne.Product.Product_Equippable __instance) => DrugConsume.BeforeUnequip(__instance); }
}
