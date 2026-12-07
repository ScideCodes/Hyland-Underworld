using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Product;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Look of the Lab content in the game's own style: every drug and ingredient is a recoloured copy of a real game
    /// mesh (cocaine rock, meth crystal, Addy pills, iodine/flu-medicine bottles, tubs, jerry can...), donor labels hidden,
    /// and every icon is rendered from that model by the game's own IconGenerator, the tool its stock icons come from.
    /// Embedded PNGs (Assets/Icons) are only a fallback until the world is loaded.
    /// </summary>
    internal static class LabArt
    {
        /// <summary>donor = game item whose stored model is copied; tint = recolour; only = renderer-name filter for what gets tinted
        /// (null = everything); keep = renderer-name filter for which parts exist at all; scale = extra scale.</summary>
        private sealed class Look
        {
            public string Donor; public string Tint; public float Strength = 0.85f;
            public string[] Only, Keep; public Vector3 Scale = Vector3.one;
            public bool ClearTex; // drop the donor texture so the tint is the whole colour (gold bar -> paper)
        }

        private static readonly string[] Liquids = { "Liquid", "Cylinder" };
        private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            // drugs
            ["molly"] = new Look { Donor = "addy", Keep = new[] { "round pill" }, Tint = "F07AC0" },
            ["oxy"] = new Look { Donor = "addy", Keep = new[] { "round pill" }, Tint = "4A78E0" },
            ["xanax"] = new Look { Donor = "addy", Keep = new[] { "round pill" }, Tint = "F2F2EC", Scale = new Vector3(2.1f, 1f, 0.85f) },
            ["crack"] = new Look { Donor = "cocaine", Tint = "E8DDBA", Strength = 0.6f },
            ["tar"] = new Look { Donor = "cocaine", Tint = "2A190E", Strength = 0.92f },
            ["ketamine"] = new Look { Donor = "meth", Tint = "F2F5F5", Strength = 0.8f },
            ["dmt"] = new Look { Donor = "meth", Tint = "F0A030", Strength = 0.85f },
            ["blotter"] = new Look { Donor = "goldbar", Tint = "8E6FE8", Strength = 1f, ClearTex = true, Scale = new Vector3(1.6f, 0.12f, 0.55f) },
            ["lean"] = new Look { Donor = "flumedicine", Only = Liquids, Tint = "7A2D9C", Strength = 1f },
            ["pcp"] = new Look { Donor = "iodine", Only = Liquids, Tint = "5AB0F0", Strength = 1f },
            // ingredients
            ["safrole_oil"] = new Look { Donor = "acid", Only = Liquids, Tint = "C8801E", Strength = 1f },
            ["pill_binder"] = new Look { Donor = "fertilizer", Tint = "EFEFE8", Strength = 0.8f },
            ["morphine_base"] = new Look { Donor = "grainbag", Only = new[] { "Bag" }, Tint = "8A5A30", Strength = 0.6f },
            ["acetic_anhydride"] = new Look { Donor = "acid", Only = Liquids, Tint = "E8E4C8", Strength = 0.7f },
            ["ergot_extract"] = new Look { Donor = "iodine", Only = Liquids, Tint = "6A2C8A", Strength = 1f },
            ["blotter_paper"] = new Look { Donor = "goldbar", Tint = "F4F2EA", Strength = 1f, ClearTex = true, Scale = new Vector3(1.7f, 0.3f, 0.7f) },
            ["ketamine_powder"] = new Look { Donor = "horsesemen", Tint = "F4F4F0", Strength = 0.6f },
            ["saline_solution"] = new Look { Donor = "mouthwash", Only = new[] { "Liquid", "StaticLiquid", "Container" }, Tint = "D8ECF5", Strength = 0.9f },
            ["alprazolam_powder"] = new Look { Donor = "pgr", Tint = "DCE6F5", Strength = 0.75f },
            ["oxycodone_base"] = new Look { Donor = "viagor" },
            ["codeine_syrup"] = new Look { Donor = "iodine", Only = Liquids, Tint = "B3201C", Strength = 1f },
            ["promethazine"] = new Look { Donor = "addy", Tint = "F08A20", Strength = 0.5f },
            ["baking_soda"] = new Look { Donor = "phosphorus", Tint = "F2A030", Strength = 0.75f },
            ["mimosa_root_bark"] = new Look { Donor = "cocaine", Tint = "6E3320", Strength = 0.95f, Scale = new Vector3(2.2f, 0.45f, 0.7f) },
            ["solvent_naphtha"] = new Look { Donor = "gasoline", Tint = "8A9096", Strength = 0.7f },
            ["piperidine"] = new Look { Donor = "acid", Only = Liquids, Tint = "7AD860", Strength = 1f },
            ["cyclohexanone"] = new Look { Donor = "motoroil", Tint = "9AA3AA", Strength = 0.6f },
            // consumables / neutralizers
            ["water_bottle"] = new Look { Donor = "iodine", Only = new[] { "Liquid", "Cylinder", "Lid", "Cap" }, Tint = "4CC9FF", Strength = 0.95f },
            ["gum"] = new Look { Donor = "goldbar", Tint = "AEEFD8", Strength = 1f, ClearTex = true, Scale = new Vector3(1.15f, 0.18f, 0.65f) },
            ["coffee"] = new Look { Donor = "cuke", Tint = "4E2E1E", Strength = 1f, ClearTex = true },
            ["energy_drink"] = new Look { Donor = "energydrink", Tint = "C8F030", Strength = 0.35f },
            ["narcan"] = new Look { Donor = "iodine", Only = new[] { "Liquid", "Cylinder", "Lid", "Cap" }, Tint = "F05A28", Strength = 0.95f, Scale = Vector3.one * 0.72f },
            ["recovery_snack"] = new Look { Donor = "goldbar", Tint = "C68240", Strength = 1f, ClearTex = true, Scale = new Vector3(1.25f, 0.30f, 0.55f) },
            ["herbal_tea"] = new Look { Donor = "iodine", Only = Liquids, Tint = "59B86E", Strength = 1f },
            ["burner_phone"] = new Look { Donor = "battery", Only = null, Tint = "1D2025", Strength = 0.92f },
        };

        private static readonly Dictionary<string, Sprite> Png = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> Rendered = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, GameObject> Visuals = new Dictionary<string, GameObject>();
        private static GameObject _holder;
        private static bool _worldDone;

        private static Transform Holder()
        {
            if (_holder == null) { _holder = new GameObject("HU_LabArt"); _holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(_holder); }
            return _holder.transform;
        }

        /// <summary>Icon for an item id (no "hyland:"): the in-game render once made, else the embedded PNG.</summary>
        internal static Sprite Icon(string id)
        {
            if (Rendered.TryGetValue(id, out var r) && r != null) return r;
            if (Png.TryGetValue(id, out var s)) return s;
            try
            {
                using var st = typeof(LabArt).Assembly.GetManifestResourceStream($"HU.Icons.{id}.png");
                if (st == null) { Png[id] = null; return null; }
                var bytes = new byte[st.Length]; int read = 0; while (read < bytes.Length) read += st.Read(bytes, read, bytes.Length - read);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "HU_" + id };
                if (!ImageConversion.LoadImage(tex, bytes)) { Png[id] = null; return null; }
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                s.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return Png[id] = s;
            }
            catch (Exception e) { Log.Err("LabArt.Icon " + id, e); return Png[id] = null; }
        }

        /// <summary>CPU-readable copy of a sprite's texture area (game icons are GPU-only).</summary>
        internal static Texture2D Readable(Sprite sp)
        {
            var tex = sp.texture; var r = sp.textureRect;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var copy = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0); copy.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            return copy;
        }

        // ---------------- models ----------------

        /// <summary>Plain visual (meshes + recoloured materials, no game scripts) for a drug/ingredient; template under an inactive holder.</summary>
        internal static GameObject Model(string id)
        {
            // a cached model can lose its meshes (e.g. reparented into a viewmodel and stripped): rebuild it then
            if (Visuals.TryGetValue(id, out var v) && v != null)
            {
                if (v.GetComponentsInChildren<MeshFilter>(true).Length > 0) return v;
                Log.Msg($"LabArt: cached model {id} has no meshes (parent {v.transform.parent?.name}, children {v.transform.childCount}); rebuilding");
                Visuals.Remove(id);
            }
            try
            {
                if(id=="burner_phone")
                {
                    var phone=FeatureArt.Phone();
                    if(phone!=null) { phone.transform.SetParent(Holder(),false); return Visuals[id]=phone; }
                }
                if (!Looks.TryGetValue(id, out var look)) return null;
                var src = DonorStored(look.Donor); if (src == null) { Log.Msg($"LabArt: donor '{look.Donor}' has no stored model"); return null; }
                var root = new GameObject("HU_" + id); root.transform.SetParent(Holder(), false);
                CopyVisual(src.transform, root.transform, look, true);
                if (id is "molly" or "oxy" or "xanax")
                {
                    // The Addy donor contains a pile of six tablets. One loose unit should be one tablet.
                    var tablets = root.GetComponentsInChildren<MeshFilter>(true);
                    for (int i = 1; i < tablets.Length; i++) UnityEngine.Object.DestroyImmediate(tablets[i].gameObject);
                }
                root.transform.localScale = look.Scale;
                // centre on the ground plane so packaging/shelves place it like stock items
                var b = Bounds(root); var off = root.transform.InverseTransformPoint(b.center);
                foreach (var t in Children(root.transform)) t.localPosition -= new Vector3(off.x, off.y - b.extents.y / Mathf.Max(0.0001f, root.transform.lossyScale.y), off.z);
                var col = root.AddComponent<BoxCollider>(); var b2 = Bounds(root); col.center = root.transform.InverseTransformPoint(b2.center); col.size = Vector3.Scale(b2.size, new Vector3(1f / look.Scale.x, 1f / look.Scale.y, 1f / look.Scale.z));
                return Visuals[id] = root;
            }
            catch (Exception e) { Log.Err("LabArt.Model " + id, e); return null; }
        }

        private static IEnumerable<Transform> Children(Transform t) { for (int i = 0; i < t.childCount; i++) yield return t.GetChild(i); }

        private static GameObject DonorStored(string donor)
        {
            var def = Il2CppScheduleOne.Registry.GetItem(donor)?.TryCast<StorableItemDefinition>();
            return def?.StoredItem?.gameObject;
        }

        private static bool Match(string name, string[] filter) => filter == null || filter.Any(f => name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0);
        private static bool IsLabel(string name) => name.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Rebuilds src's renderer hierarchy under dst (mesh + materials only), dropping labels, LOD copies and scripts.</summary>
        private static void CopyVisual(Transform src, Transform dst, Look look, bool isRoot)
        {
            for (int i = 0; i < src.childCount; i++)
            {
                var c = src.GetChild(i);
                if (!c.gameObject.activeSelf) continue;
                string n = c.name;
                if (IsLabel(n) || n.Contains("_LOD1") || n.Contains("_LOD2") || n.Contains("_LOD3") || n.EndsWith("LOD1") || n.Contains("Icon")) continue;
                var go = new GameObject(n); go.transform.SetParent(dst, false);
                go.transform.localPosition = c.localPosition; go.transform.localRotation = c.localRotation; go.transform.localScale = c.localScale;
                var mf = c.GetComponent<MeshFilter>(); var mr = c.GetComponent<MeshRenderer>();
                bool keep = look.Keep == null || Match(n, look.Keep) || HasKeptChild(c, look.Keep);
                if (mf != null && mr != null && mr.enabled && keep && (look.Keep == null || Match(n, look.Keep)))
                {
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var r = go.AddComponent<MeshRenderer>();
                    var mats = NoLabels(mr.sharedMaterials.ToArray()).Select(m => Recolor(m, n, look)).ToArray();
                    r.sharedMaterials = mats;
                }
                if (keep) CopyVisual(c, go.transform, look, false);
                else UnityEngine.Object.Destroy(go);
            }
        }

        private static bool HasKeptChild(Transform t, string[] keep)
        {
            for (int i = 0; i < t.childCount; i++) { var c = t.GetChild(i); if (Match(c.name, keep) || HasKeptChild(c, keep)) return true; }
            return false;
        }

        /// <summary>Donor brand labels (IODINE, MOTOR OIL...) are separate materials on the body mesh: paint them with the body material instead.</summary>
        private static Material[] NoLabels(Material[] mats)
        {
            var body = mats.FirstOrDefault(m => m != null && !IsLabel(m.name));
            return body == null ? mats : mats.Select(m => m != null && IsLabel(m.name) ? body : m).ToArray();
        }

        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        internal static bool IsColorProperty(Material mat, string name)
        {
            if (mat?.shader == null) return false;
            for (int i = 0; i < mat.shader.GetPropertyCount(); i++)
                if (mat.shader.GetPropertyName(i) == name) return mat.shader.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color;
            return false;
        }
        private static Material Recolor(Material m, string rendererName, Look look)
        {
            if (m == null || string.IsNullOrEmpty(look.Tint) || !(look.Only == null || Match(rendererName, look.Only) || Match(m.name, look.Only))) return m;
            string key = m.GetInstanceID() + "|" + look.Tint + "|" + look.Strength + "|" + look.ClearTex;
            if (MatCache.TryGetValue(key, out var c) && c != null) return c;
            ColorUtility.TryParseHtmlString("#" + look.Tint, out var tint);
            c = new Material(m) { name = m.name + " (HU)" }; c.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (look.ClearTex)
            {
                foreach (var t in new[] { "_BaseMap", "_MainTex" }) if (c.HasProperty(t)) c.SetTexture(t, null);
                if (c.HasProperty("_Metallic")) c.SetFloat("_Metallic", 0f);
                if (c.HasProperty("_Smoothness")) c.SetFloat("_Smoothness", .15f);
            }
            foreach (var p in new[] { "_BaseColor", "_Color", "_LiquidColor", "_TintColor", "_Tint", "_MainColor" })
                if (IsColorProperty(c, p)) { var o = c.GetColor(p); var n = Color.Lerp(o, tint, look.Strength); n.a = o.a; c.SetColor(p, n); }
            return MatCache[key] = c;
        }

        private static Bounds Bounds(GameObject root)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(root.transform.position, Vector3.one * 0.03f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        // ---------------- icons rendered in game ----------------

        /// <summary>After the world loads (the IconGenerator lives in the game scene): render every icon and swap in the new models.</summary>
        internal static void OnWorldLoaded()
        {
            if (_worldDone) return;
            PackagedSprites.Clear();
            var gen = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.DevUtilities.IconGenerator>();
            if (gen == null) { Log.Msg("LabArt: no IconGenerator in scene, keeping PNG icons"); return; }
            _worldDone = true;
            int icons = 0, models = 0;
            foreach (var id in Looks.Keys)
            {
                try
                {
                    var model = Model(id); if (model == null) continue;
                    var sp = RenderIcon(gen, model, id);
                    var def = Il2CppScheduleOne.Registry.GetItem(LabContent.FullId(id));
                    if (def == null) continue;
                    if (sp != null) { def.Icon = sp; icons++; }
                    if (!LabContent.IsDrug(id) && SwapStoredModel(def, id)) models++;
                    if (LabContent.IsDrug(id)) FixEquippable(def.TryCast<Il2CppScheduleOne.Product.ProductDefinition>(), id);
                }
                catch (Exception e) { Log.Err("LabArt " + id, e); }
            }
            foreach (var (mid, _, tint) in LabContent.MachineList())
            {
                try
                {
                    var def = Il2CppScheduleOne.Registry.GetItem(mid)?.TryCast<Il2CppScheduleOne.ItemFramework.BuildableItemDefinition>();
                    var built = def?.BuiltItem?.gameObject; if (built == null) continue;
                    string id = mid.Substring(mid.IndexOf(':') + 1);
                    var root = new GameObject("HU_" + id); root.transform.SetParent(Holder(), false);
                    var hex = ColorUtility.ToHtmlStringRGB(tint);
                    CopyVisual(built.transform, root.transform, new Look { Tint = hex, Strength = 0.45f }, true);
                    var sp = RenderIcon(gen, root, id);
                    if (sp != null) { def.Icon = sp; icons++; }
                }
                catch (Exception e) { Log.Err("LabArt machine " + mid, e); }
            }
            // reference: a stock item through the same pipeline, to compare with the game's own icon (hu_icons dump)
            foreach (var refId in new[] { "meth", "iodine" })
                try { Looks["_ref_" + refId] = new Look { Donor = refId }; var m = Model("_ref_" + refId); if (m != null) RenderIcon(gen, m, "_ref_" + refId); } catch (Exception e) { Log.Err("LabArt ref", e); }
            try { Consumables.OnWorldLoaded(); } catch (Exception e) { Log.Err("Consumables.OnWorldLoaded", e); }
            Log.Msg($"LabArt: rendered {icons} icons, swapped {models} ingredient models");
        }

        // ---------------- in hand: consume animation + held pose ----------------

        /// <summary>How each drug is taken, borrowed from the stock product whose animation matches it
        /// (shroom = put in mouth / swallow, cocaine = cut a line on the phone and snort, meth = glass pipe, weed = joint), plus the prompt text.</summary>
        private static readonly Dictionary<string, (string src, string verb)> Consume = new Dictionary<string, (string, string)>
        {
            ["molly"] = ("shroom", "Swallow"), ["xanax"] = ("shroom", "Swallow"), ["oxy"] = ("shroom", "Swallow"),
            ["blotter"] = ("shroom", "Place on tongue"), ["lean"] = ("shroom", "Sip"),
            ["ketamine"] = ("cocaine", "Snort"),
            ["crack"] = ("meth", "Smoke"), ["tar"] = ("meth", "Smoke"), ["dmt"] = ("meth", "Smoke"), ["pcp"] = ("ogkush", "Smoke"), // PCP is smoked dipped in a joint, not a pipe
        };

        /// <summary>The template gave every drug meth's or cocaine's in-hand prefab. Give each its own way of being taken,
        /// and pose our model where the template's crystal/rock sat (it came out sideways and oversized).</summary>
        private static void FixEquippable(Il2CppScheduleOne.Product.ProductDefinition def, string id)
        {
            if (def == null || def.Equippable == null) return;
            var eq = def.Equippable.TryCast<Il2CppScheduleOne.Product.Product_Equippable>();
            if (eq == null) { Log.Msg($"LabArt hand {id}: equippable is {def.Equippable.GetIl2CppType().Name}"); return; }
            var root = eq.transform;

            // held pose: copy the template visual's transform, scale to the same size
            Transform tpl = null, ours = null;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name.StartsWith("HU_")) ours = c;
                else if (c.GetComponentsInChildren<MeshFilter>(true).Length > 0 && tpl == null) tpl = c;
            }
            if (tpl != null && ours != null)
            {
                float want = MeshSize(root, tpl);
                if (id is "molly" or "oxy" or "blotter") want = .035f;
                else if (id == "xanax") want = .045f;
                else if (id is "lean" or "pcp") want = .17f;
                ours.localPosition = tpl.localPosition; ours.localRotation = tpl.localRotation; ours.localScale = Looks[id].Scale;
                float have = MeshSize(root, ours);
                if (want > 0f && have > 0f) ours.localScale *= want / have;
                if(id is "lean" or "pcp") { ours.localRotation = Quaternion.identity; ours.localPosition += new Vector3(-.055f,.065f,0f); }
                ours.gameObject.SetActive(true); tpl.gameObject.SetActive(false);
                Log.Msg($"LabArt hand {id}: posed like '{tpl.name}' size {want:F3} (was {have:F3})");
            }
            else Log.Msg($"LabArt hand {id}: template visual={tpl?.name} ours={ours?.name}");

            // consume animation
            if (!Consume.TryGetValue(id, out var how)) return;
            var src = Il2CppScheduleOne.Registry.GetItem(how.src)?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>();
            var srcEq = src?.Equippable?.TryCast<Il2CppScheduleOne.Product.Product_Equippable>();
            var srcAnim = srcEq != null && srcEq.consumeAnimation != null ? srcEq.consumeAnimation : src?.ConsumeAnimation;
            if (srcAnim == null) { Log.Msg($"LabArt hand {id}: no {how.src} animation"); return; }
            var old = eq.consumeAnimation;
            Il2CppScheduleOne.Product.ProductConsumeAnimation anim;
            if (srcEq != null && srcAnim.transform.IsChildOf(srcEq.transform))
            {
                // lives inside the stock prefab: give our prefab its own copy at the same place
                var go = UnityEngine.Object.Instantiate(srcAnim.gameObject, root, false);
                go.name = srcAnim.gameObject.name;
                go.transform.localPosition = srcAnim.transform.localPosition; go.transform.localRotation = srcAnim.transform.localRotation; go.transform.localScale = srcAnim.transform.localScale;
                anim = go.GetComponent<Il2CppScheduleOne.Product.ProductConsumeAnimation>();
                if (old != null && old.transform.IsChildOf(root)) old.gameObject.SetActive(false);
            }
            else anim = srcAnim; // a shared object outside the prefab: point at it like the stock product does
            if (anim == null) return;
            if (anim != srcAnim) anim.ConsumeDescription = how.verb;
            eq.consumeAnimation = anim; def.ConsumeAnimation = anim;
            Log.Msg($"LabArt hand {id}: consume = {how.src} '{anim.ConsumeDescription}' ({(anim == srcAnim ? "shared" : "own copy")}, was {old?.gameObject.name})");
        }

        private static readonly Dictionary<string, Il2CppScheduleOne.Product.ProductConsumeAnimation> LiveAnims = new Dictionary<string, Il2CppScheduleOne.Product.ProductConsumeAnimation>();

        /// <summary>Equip picks the scene's consume animation for the product type (a meth-type drug gets the pipe whatever the
        /// definition says): after Equip, swap in the one that fits this drug and fix the prompt text.</summary>
        internal static void OnEquip(Il2CppScheduleOne.Product.Product_Equippable eq, Il2CppScheduleOne.ItemFramework.ItemInstance item)
        {
            var id = DrugFx.DrugOf(item?.ID); if (id == null || !Consume.TryGetValue(id, out var how)) return;
            if (id is "lean" or "pcp") PhoneStyle.Schedule(.25f, () => PoseBottle(eq, item.ID));
            var cur = eq.consumeAnimation;
            var src = Il2CppScheduleOne.Registry.GetItem(how.src)?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>();
            string want = src?.ConsumeAnimation?.gameObject.name; if (want == null) return;
            if (cur == null || !cur.gameObject.name.StartsWith(want))
            {
                if (!LiveAnims.TryGetValue(want, out var anim) || anim == null)
                {
                    // the game keeps one of each in the player's view rig: find the live one, else make one beside the current
                    foreach (var a in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Product.ProductConsumeAnimation>(true))
                        if (a.gameObject.name.StartsWith(want) && a.gameObject.scene.IsValid() && (cur == null || a.transform.parent == cur.transform.parent)) { anim = a; break; }
                    if (anim == null && cur != null)
                    {
                        var go = UnityEngine.Object.Instantiate(src.ConsumeAnimation.gameObject, cur.transform.parent, false);
                        go.name = want; go.transform.localPosition = cur.transform.localPosition; go.transform.localRotation = cur.transform.localRotation;
                        anim = go.GetComponent<Il2CppScheduleOne.Product.ProductConsumeAnimation>();
                        Log.Msg($"LabArt equip {id}: made {want} under {cur.transform.parent?.name}");
                    }
                    LiveAnims[want] = anim;
                }
                if (anim != null) eq.consumeAnimation = anim;
            }
            try
            {
                Log.Msg($"LabArt equip {id}: anim {cur?.gameObject.name} -> {eq.consumeAnimation?.gameObject.name} (parent {eq.consumeAnimation?.transform.parent?.name}) '{eq.consumeAnimation?.ConsumeDescription}' prompt {eq._consumeInputPrompt?.GetIl2CppType().Name}");
            }
            catch (Exception e) { Log.Err("LabArt.OnEquip prompt", e); }
        }

        private static float _nextHeldPrompt;
        internal static void LateHeldPose()
        {
            if (!Core.WorldLoaded) return;
            var eq=Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance?.Equippable;
            var drug=DrugFx.DrugOf(eq?.itemInstance?.ID);
            if (drug != null && Time.realtimeSinceStartup >= _nextHeldPrompt)
            {
                _nextHeldPrompt = Time.realtimeSinceStartup + .25f;
                var product=eq.TryCast<Il2CppScheduleOne.Product.Product_Equippable>();
                if (product != null) FixConsumePrompt(product);
            }
            if (drug is "lean" or "pcp" || eq?.itemInstance?.ID==BurnerPhone.ItemId) PoseBottle(eq, eq.itemInstance.ID, false);
        }

        private static void PoseBottle(Il2CppScheduleOne.Equipping.Equippable eq, string expectedId, bool report = true)
        {
            if (eq == null || eq.itemInstance?.ID != expectedId || Camera.main == null || eq.TryCast<Il2CppScheduleOne.Product.Product_Equippable>()?.consumingInProgress==true) return;
            var visual = eq.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("HU_") && t.GetComponentsInChildren<MeshFilter>(true).Length > 0);
            if (visual == null) return;
            var camera = Camera.main.transform;
            visual.rotation = camera.rotation;
            float size = MeshSize(camera, visual);
            if (size > .001f) visual.localScale *= .18f / size;
            var bounds = FeatureArt.LocalBounds(camera, visual);
            visual.position += camera.TransformVector(new Vector3(.14f, -.13f, .48f) - bounds.center);
            if (report) Log.Msg($"LabArt held bottle {expectedId}: fitted upright to 0.18m visual={visual.name}");
        }

        internal static void FixConsumePrompt(Il2CppScheduleOne.Product.Product_Equippable eq)
        {
            var id = DrugFx.DrugOf(eq.itemInstance?.ID);
            if (id == null || !Consume.TryGetValue(id, out var how) || eq._consumeInputPrompt == null) return;
            // Override only this active prompt; the donor's shared animation and prompt assets stay intact.
            var manager = Il2CppScheduleOne.UI.Input.InputPromptsManager.Instance;
            if (manager != null && manager.HasActivePrompt(eq._consumeInputPrompt.Id))
            {
                manager.UpdateDisplayTextOverride(eq._consumeInputPrompt.Id, "(Hold) " + how.verb);
                manager.RefreshInputPrompts();
            }
        }

        /// <summary>Size (bounds diagonal) of the meshes under <paramref name="t"/>, in <paramref name="space"/>'s local units. Works on inactive objects.</summary>
        private static float MeshSize(Transform space, Transform t)
        {
            bool any = false; var b = new Bounds();
            var toLocal = space.worldToLocalMatrix;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.Contains("LOD1") || mf.name.Contains("LOD2") || mf.name.Contains("LOD3")) continue;
                var mb = mf.sharedMesh.bounds; var m = toLocal * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any ? b.size.magnitude : 0f;
        }

        private static Sprite RenderIcon(Il2CppScheduleOne.DevUtilities.IconGenerator gen, GameObject template, string id)
        {
            GameObject inst = null;
            try
            {
                if (_stage == null) { _stage = new GameObject("HU_IconStage"); _stage.transform.position = new Vector3(0f, -500f, 0f); UnityEngine.Object.DontDestroyOnLoad(_stage); }
                inst = UnityEngine.Object.Instantiate(template, _stage.transform, false);
                inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
                if(LabContent.MachineList().Any(m=>m.id.EndsWith(":"+id,StringComparison.Ordinal)))
                    foreach(var renderer in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        string name=renderer.name.ToLowerInvariant();
                        // Prefab-only placement guides and uninitialized flask contents are not part of
                        // the built machine. Their behaviours normally hide them during native setup.
                        if(new[]{"liquid","contents","grid","arrow","footprint","selection"}.Any(name.Contains)
                           || renderer.sharedMaterials.Any(m=>m?.shader!=null && (m.shader.name.Contains("Liquid",StringComparison.OrdinalIgnoreCase) || m.shader.name.Contains("Error",StringComparison.OrdinalIgnoreCase)))) renderer.enabled=false;
                    }
                foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;
                inst.SetActive(true);
                var tex = Shoot(gen, inst, 256, Rendered.Count == 0);
                if (tex == null) { Log.Msg($"LabArt: no icon texture for {id}"); return null; }
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                sp.name = "HU_" + id; sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                if (Rendered.Count == 0) Dump(tex, id);
                return Rendered[id] = sp;
            }
            catch (Exception e) { Log.Err("LabArt.RenderIcon " + id, e); return null; }
            finally { if (inst != null) { inst.SetActive(false); UnityEngine.Object.Destroy(inst); } } // Destroy is deferred: hide now or the next render in this frame sees it
        }

        private static GameObject _stage;
        private const int PreviewLayer = 20; // "RuntimePreviewGeneration": the game's own layer for preview renders, unseen by the player camera

        /// <summary>Renders the model like the stock icons: 3/4 view from slightly above, warm key + cool fill light, transparent background,
        /// framed to fill the square. (The game's IconGenerator sits inactive at runtime, so it can't be used directly.)</summary>
        private static Texture2D Shoot(Il2CppScheduleOne.DevUtilities.IconGenerator gen, GameObject inst, int size, bool log)
        {
            var b0 = Bounds(inst); inst.transform.localScale *= 0.5f / Mathf.Max(0.001f, b0.extents.magnitude);
            var b = Bounds(inst); inst.transform.position += _stage.transform.position - b.center;
            const float fov = 30f; float dist = 0.5f / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad) * 0.98f;
            var rot = Quaternion.Euler(18f, 225f, 0f);
            var cgo = new GameObject("HU_IconCam"); var cam = cgo.AddComponent<Camera>(); cam.enabled = false;
            cgo.transform.SetPositionAndRotation(_stage.transform.position - rot * Vector3.forward * dist, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = dist + 5f;
            cam.cullingMask = 1 << PreviewLayer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            var key = new GameObject("HU_IconKey").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.25f; key.color = new Color(1f, 0.96f, 0.9f);
            key.transform.rotation = Quaternion.Euler(40f, 200f, 0f); key.cullingMask = 1 << PreviewLayer;
            var fill = new GameObject("HU_IconFill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.45f; fill.color = new Color(0.85f, 0.9f, 1f);
            fill.transform.rotation = Quaternion.Euler(20f, 300f, 0f); fill.cullingMask = 1 << PreviewLayer;
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(key.gameObject); UnityEngine.Object.Destroy(fill.gameObject); UnityEngine.Object.Destroy(cgo);
            tex = FitToSquare(tex, size, 0.05f);
            if (log) { int vis = 0; foreach (var p in tex.GetPixels32()) if (p.a > 10) vis++; Log.Msg($"LabArt: shot {inst.name} renderers={inst.GetComponentsInChildren<Renderer>(true).Length} covered={vis}/{size * size} active={inst.activeInHierarchy}"); }
            return tex;
        }

        /// <summary>Crop to the drawn pixels and scale them to fill the square (stock icons fill ~90% of the frame).</summary>
        private static Texture2D FitToSquare(Texture2D src, int size, float pad)
        {
            var px = src.GetPixels32(); int w = src.width, h = src.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 8) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 < 0) return src;
            float bw = x1 - x0 + 1, bh = y1 - y0 + 1, side = Mathf.Max(bw, bh) / (1f - 2f * pad);
            float cx = (x0 + x1 + 1) * 0.5f, cy = (y0 + y1 + 1) * 0.5f;
            var dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var o = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float u = (cx - side / 2f + (x + 0.5f) * side / size) / w, v = (cy - side / 2f + (y + 0.5f) * side / size) / h;
                o[y * size + x] = (u < 0 || u > 1 || v < 0 || v > 1) ? new Color(0, 0, 0, 0) : src.GetPixelBilinear(u, v);
            }
            dst.SetPixels(o); dst.Apply(); UnityEngine.Object.Destroy(src);
            return dst;
        }

        /// <summary>Debug: write rendered icons to shots/icons_hu.</summary>
        internal static void DumpAll()
        {
            foreach (var kv in Rendered) if (kv.Value != null) Dump(kv.Value.texture, kv.Key);
            Log.Msg($"LabArt: dumped {Rendered.Count} rendered icons");
        }

        private static void Dump(Texture2D tex, string id)
        {
            try
            {
                string dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "HylandUnderworld", "shots", "icons_hu");
                System.IO.Directory.CreateDirectory(dir);
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0); Graphics.Blit(tex, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var c = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); c.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, id + ".png"), ImageConversion.EncodeToPNG(c));
            }
            catch (Exception e) { Log.Err("LabArt.Dump " + id, e); }
        }

        /// <summary>Ingredients are acid clones; give their shelf/hand models the donor's mesh, recoloured, label removed.</summary>
        private static bool SwapStoredModel(ItemDefinition def, string id)
        {
            var sd = def.TryCast<StorableItemDefinition>(); if (sd == null) return false;
            var look = Looks[id];
            var donor = Il2CppScheduleOne.Registry.GetItem(look.Donor)?.TryCast<StorableItemDefinition>(); if (donor == null) return false;
            bool any = false;
            if (donor.StoredItem != null)
            {
                var si = UnityEngine.Object.Instantiate(donor.StoredItem.gameObject, Holder(), false);
                Restyle(si, look); si.name = "HU_" + id + "_Stored";
                if(id=="burner_phone") Consumables.AttachVisualToEquippable(si,Model(id),.16f);
                sd.StoredItem = si.GetComponent<Il2CppScheduleOne.Storage.StoredItem>(); any = true;
            }
            if (donor.Equippable != null && !Consumables.IsConsumableId(def.ID))
            {
                var eq = UnityEngine.Object.Instantiate(donor.Equippable.gameObject, Holder(), false);
                Restyle(eq, look); eq.name = "HU_" + id + "_Equippable";
                if(id=="burner_phone") Consumables.AttachVisualToEquippable(eq,Model(id),.16f);
                sd.Equippable = eq.GetComponent<Il2CppScheduleOne.Equipping.Equippable>(); any = true;
            }
            if (sd.StationItem != null)
            {
                // keep the acid bottle's station behaviour (pouring), only recolour it and drop the ACID label
                var st = UnityEngine.Object.Instantiate(sd.StationItem.gameObject, Holder(), false);
                Restyle(st, new Look { Tint = look.Tint ?? "C8C8C8", Strength = 1f, Only = Liquids }); st.name = "HU_" + id + "_Station";
                sd.StationItem = st.GetComponent<Il2CppScheduleOne.StationFramework.StationItem>(); any = true;
                Log.Msg($"LabArt: station item {id} recoloured ({st.GetComponentsInChildren<Renderer>(true).Length} renderers)");
            }
            return any;
        }

        private static void Restyle(GameObject go, Look look)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (IsLabel(r.name)) { r.enabled = false; continue; }
                r.sharedMaterials = NoLabels(r.sharedMaterials.ToArray()).Select(m => Recolor(m, r.name, look)).ToArray();
            }
        }

        private static readonly Dictionary<string, Sprite> PackagedSprites = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> PkgTexCache = new(StringComparer.OrdinalIgnoreCase);

        internal static Sprite PackagedIcon(ProductIconManager mgr, string productID, string packagingID)
        {
            try
            {
                string pkgKey = string.IsNullOrEmpty(packagingID) ? "none" : packagingID;
                string cacheKey = productID + "|" + pkgKey;
                if (PackagedSprites.TryGetValue(cacheKey, out var cached) && cached != null)
                {
                    AttachIconEntry(mgr, productID, pkgKey, cached);
                    return cached;
                }

                var drug = LabDemand.DrugOf(productID);
                if (drug == null && !productID.StartsWith("hyland:", StringComparison.OrdinalIgnoreCase)) return null;

                var pdef = Il2CppScheduleOne.Registry.GetItem(productID)?.TryCast<ProductDefinition>();
                var prodSprite = pdef?.Icon ?? (drug != null ? Icon(drug) : null);
                if (prodSprite == null) return null;

                Sprite result = prodSprite;
                if (pkgKey != "none")
                {
                    var pkgSprite = Il2CppScheduleOne.Registry.GetItem(pkgKey)?.Icon;
                    if (pkgSprite != null) result = CompositePackagedSprite(pkgSprite, prodSprite, pkgKey) ?? prodSprite;
                }

                if (_worldDone) PackagedSprites[cacheKey] = result;
                AttachIconEntry(mgr, productID, pkgKey, result);
                return result;
            }
            catch (Exception e) { Log.Err("LabArt.PackagedIcon " + productID, e); return null; }
        }

        private static void AttachIconEntry(ProductIconManager mgr, string productID, string pkgKey, Sprite sprite)
        {
            if (mgr?.icons == null || sprite == null) return;
            foreach (var existing in mgr.icons)
                if (existing != null && existing.ProductID == productID && existing.PackagingID == pkgKey)
                    return;
            var entry = new ProductIconManager.ProductIcon();
            entry.ProductID = productID;
            entry.PackagingID = pkgKey;
            entry.Icon = sprite;
            mgr.icons.Add(entry);
        }

        private static Sprite CompositePackagedSprite(Sprite pkgSprite, Sprite prodSprite, string pkgKey)
        {
            Texture2D prodTex = null;
            try
            {
                if (!PkgTexCache.TryGetValue(pkgKey, out var pkgTex) || pkgTex == null)
                {
                    pkgTex = Readable(pkgSprite);
                    pkgTex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    PkgTexCache[pkgKey] = pkgTex;
                }
                prodTex = Readable(prodSprite);
                const int size = 256;
                var buf = new Color[size * size];
                const int innerSize = 136;
                const int offsetX = (size - innerSize) / 2;
                const int offsetY = 34; // Lower pouch center below baggie seal.

                for (int y = 0; y < size; y++)
                {
                    float vPkg = (y + 0.5f) / size;
                    for (int x = 0; x < size; x++)
                    {
                        float uPkg = (x + 0.5f) / size;
                        Color bg = pkgTex.GetPixelBilinear(uPkg, vPkg);
                        int px = x - offsetX;
                        int py = y - offsetY;
                        if (px >= 0 && px < innerSize && py >= 0 && py < innerSize)
                        {
                            Color fg = prodTex.GetPixelBilinear((px + 0.5f) / innerSize, (py + 0.5f) / innerSize);
                            float outA = fg.a + bg.a * (1f - fg.a);
                            if (outA > 0.001f)
                            {
                                float invA = 1f / outA;
                                float bWeight = bg.a * (1f - fg.a);
                                bg = new Color(
                                    (fg.r * fg.a + bg.r * bWeight) * invA,
                                    (fg.g * fg.a + bg.g * bWeight) * invA,
                                    (fg.b * fg.a + bg.b * bWeight) * invA,
                                    outA);
                            }
                            else bg = Color.clear;
                        }
                        buf[y * size + x] = bg;
                    }
                }

                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.SetPixels(buf);
                tex.Apply();
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return sp;
            }
            finally
            {
                if (prodTex != null) UnityEngine.Object.Destroy(prodTex);
            }
        }
    }

    [HarmonyPatch(typeof(ProductIconManager), nameof(ProductIconManager.GetIcon))]
    internal static class LabPackagedIconPatch
    {
        private static void Prefix(string productID, ref bool ignoreError)
        {
            if (!string.IsNullOrEmpty(productID) &&
                (productID.StartsWith("hyland:", StringComparison.OrdinalIgnoreCase) || LabDemand.DrugOf(productID) != null))
                ignoreError = true;
        }

        private static void Postfix(ProductIconManager __instance, string productID, string packagingID, ref Sprite __result)
        {
            if (__result != null || string.IsNullOrEmpty(productID) || productID == "none") return;
            var sp = LabArt.PackagedIcon(__instance, productID, packagingID);
            if (sp != null) __result = sp;
        }
    }
}
