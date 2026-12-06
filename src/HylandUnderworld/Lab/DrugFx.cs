using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Il2CppScheduleOne.Product;

namespace HylandUnderworld
{
    /// <summary>
    /// What each Lab drug looks like from the inside. When the game applies a Hyland product's effects to the local
    /// player, a global post-processing volume (on top of the game's own, so stock property effects still play) fades
    /// in that drug's look, holds, and fades out over the product's effect duration.
    /// Looks follow the real highs: molly = warm, saturated, glowing; ket = grey, tunnel, warped, detached;
    /// xanax/oxy/tar = soft, dim, heavy; lean = purple, slow; crack/pcp = harsh, twitchy, grainy;
    /// blotter/DMT = colour cycling, breathing walls, prism edges.
    /// </summary>
    internal static class DrugFx
    {
        private sealed class Look
        {
            public float Sat, Contrast, Exposure, Hue = 0f, HueSwing, HuePeriod = 10f;
            public Color Filter = Color.white;
            public float Chroma, ChromaJitter, Lens, LensSwing, LensPeriod = 8f;
            public float Vignette, VigPulse, VigPeriod = 1.2f; public Color VigColor = Color.black;
            public float Grain, Bloom, BlurStart = -1f, BlurEnd = 20f, Nod; // Nod: periodic heavy-eyelid dimming
            public float MaxSeconds = 0f; // 0 = product duration
        }

        private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            ["molly"] = new Look { Sat = 45, Contrast = 10, Exposure = 0.15f, Filter = new Color(1f, 0.93f, 0.97f), HueSwing = 8, HuePeriod = 9, Chroma = 0.15f, Bloom = 1.6f, Vignette = 0.15f, VigPulse = 0.06f, VigPeriod = 0.5f },
            ["ketamine"] = new Look { Sat = -45, Contrast = -15, Filter = new Color(0.9f, 0.95f, 1f), Chroma = 0.3f, Lens = -0.3f, LensSwing = 0.12f, LensPeriod = 6, Vignette = 0.45f, BlurStart = 3, BlurEnd = 12 },
            ["xanax"] = new Look { Sat = -20, Exposure = -0.2f, Filter = new Color(0.95f, 0.96f, 1f), Vignette = 0.35f, BlurStart = 6, BlurEnd = 25, Nod = 0.25f },
            ["oxy"] = new Look { Sat = -10, Filter = new Color(1f, 0.93f, 0.82f), Bloom = 2f, Vignette = 0.3f, Lens = 0.08f, LensSwing = 0.05f, LensPeriod = 12, BlurStart = 8, BlurEnd = 30, Nod = 0.2f },
            ["lean"] = new Look { Sat = -10, Filter = new Color(0.88f, 0.78f, 1f), Chroma = 0.2f, Lens = -0.12f, LensSwing = 0.08f, LensPeriod = 10, Vignette = 0.4f, VigColor = new Color(0.12f, 0f, 0.18f), BlurStart = 6, BlurEnd = 28, Nod = 0.15f },
            ["crack"] = new Look { Sat = 15, Contrast = 35, Exposure = 0.25f, Chroma = 0.35f, ChromaJitter = 0.35f, Grain = 0.6f, Vignette = 0.25f, VigPulse = 0.12f, VigPeriod = 0.45f, MaxSeconds = 90f },
            ["tar"] = new Look { Sat = -55, Exposure = -0.35f, Filter = new Color(1f, 0.95f, 0.85f), Vignette = 0.55f, BlurStart = 3, BlurEnd = 10, Nod = 0.6f, Bloom = 0.8f },
            ["blotter"] = new Look { Sat = 60, HueSwing = 60, HuePeriod = 20, Chroma = 0.7f, Lens = 0f, LensSwing = 0.25f, LensPeriod = 7, Bloom = 2f, Vignette = 0.15f },
            ["dmt"] = new Look { Sat = 80, Contrast = 20, HueSwing = 180, HuePeriod = 6, Chroma = 1f, Lens = -0.45f, LensSwing = 0.3f, LensPeriod = 3, Bloom = 4f, Vignette = 0.2f, VigColor = new Color(0.25f, 0.05f, 0.35f), MaxSeconds = 75f },
            ["pcp"] = new Look { Sat = 10, Contrast = 30, Filter = new Color(1f, 0.82f, 0.78f), Chroma = 0.4f, ChromaJitter = 0.4f, Grain = 0.8f, Lens = 0.15f, LensSwing = 0.1f, LensPeriod = 2.5f, Vignette = 0.3f, VigColor = new Color(0.35f, 0f, 0f), VigPulse = 0.1f, VigPeriod = 0.7f },
        };

        private static Volume _vol;
        private static ColorAdjustments _ca; private static ChromaticAberration _chroma; private static LensDistortion _lens;
        private static Vignette _vig; private static FilmGrain _grain; private static Bloom _bloom; private static DepthOfField _dof;
        private static readonly DrugDoseTimeline Timeline = new DrugDoseTimeline();

        internal static bool Active => Timeline.Doses.Count > 0;

        internal static string StrongestDrug()
        {
            if (Timeline.Doses.Count == 0) return null;
            float t = Time.time;
            Timeline.Prune(t);
            string best = null; float bestW = -1f;
            foreach (var d in Timeline.Doses)
            {
                float w = d.Weight(t);
                if (w >= bestW) { bestW = w; best = d.Drug; }
            }
            return best;
        }

        internal static float DrugWeight(string drug)
        {
            float t = Time.time, sum = 0f;
            foreach (var d in Timeline.Doses) if (d.Drug == drug) sum += d.Weight(t);
            return sum;
        }

        internal static int DrugDoseCount(string drug)
        {
            int n = 0;
            foreach (var d in Timeline.Doses) if (d.Drug == drug) n++;
            return n;
        }

        internal static void RemoveDrugs(params string[] drugs)
        {
            var set = new HashSet<string>(drugs);
            Timeline.Doses.RemoveAll(d => set.Contains(d.Drug));
            if (Timeline.Doses.Count == 0 && _vol != null) _vol.weight = 0f;
        }

        internal static void ShortenDrugs(float fraction, params string[] drugs)
        {
            var set = new HashSet<string>(drugs);
            float t = Time.time;
            foreach (var d in Timeline.Doses)
            {
                if (!set.Contains(d.Drug)) continue;
                float rem = Mathf.Max(8f, (d.End - t) * fraction);
                d.End = t + rem;
            }
        }

        /// <summary>Add a dose without restarting the onset or expiry of earlier doses.</summary>
        internal static void Start(string drug, float seconds)
        {
            if (!Looks.TryGetValue(drug, out var look)) return;
            if (!Ensure()) return;
            float dur = look.MaxSeconds > 0 ? Mathf.Min(seconds, look.MaxSeconds) : seconds;
            Timeline.Prune(Time.time);
            Timeline.Add(drug, Time.time, dur);
            Discoveries.Taken(drug);
            DrugNeeds.OnDoseAdded(drug, dur);
            Log.Msg($"DrugFx: {drug} dose added for {dur:F0}s; {Timeline.Doses.Count} active dose(s), existing onset preserved");
        }

        internal static void Stop() { Timeline.Clear(); if (_vol != null) _vol.weight = 0f; DrugNeeds.Stop(); }

        internal static void ResetRuntime() { Stop(); }

        internal static void Describe()
        {
            foreach (var dose in Timeline.Doses)
                Log.Msg($"DrugFx dose {dose.Drug}: age={Time.time - dose.Start:F1}s remaining={dose.End - Time.time:F1}s weight={dose.Weight(Time.time):F3}");
        }

        private static T Add<T>(VolumeProfile p) where T : VolumeComponent
            => p.Add(Il2CppType.Of<T>(), true).TryCast<T>();

        private static bool Ensure()
        {
            if (_vol != null) return true;
            try
            {
                var go = new GameObject("HU_DrugFx"); UnityEngine.Object.DontDestroyOnLoad(go);
                _vol = go.AddComponent<Volume>(); _vol.isGlobal = true; _vol.priority = 500f; _vol.weight = 0f;
                var p = ScriptableObject.CreateInstance<VolumeProfile>(); p.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _ca = Add<ColorAdjustments>(p); _chroma = Add<ChromaticAberration>(p); _lens = Add<LensDistortion>(p);
                _vig = Add<Vignette>(p); _grain = Add<FilmGrain>(p); _bloom = Add<Bloom>(p); _dof = Add<DepthOfField>(p);
                _vol.sharedProfile = p;
                Log.Msg("DrugFx: volume ready");
                return true;
            }
            catch (Exception e) { Log.Err("DrugFx.Ensure", e); _vol = null; return false; }
        }

        /// <summary>Every frame from Core's UI tick: animate the active look.</summary>
        internal static void Tick()
        {
            bool hasNeedsVis = DrugNeeds.EdgeDarken > 0.01f || DrugNeeds.TunnelExtra > 0.01f || DrugNeeds.PulseIntensity > 0.01f || DrugNeeds.BadTripVisual > 0.01f || DrugNeeds.CrashVisual > 0.01f;
            float fxStrength = ModSettings.ScreenFxStrength;
            if ((!Active && !hasNeedsVis) || fxStrength <= 0.005f) { if (_vol != null) _vol.weight = 0f; return; }
            if (!Ensure()) return;
            try
            {
                float t = Time.time;
                Timeline.Prune(t);
                if ((!Active && !hasNeedsVis) || !Core.WorldLoaded || Il2CppScheduleOne.PlayerScripts.Player.Local?.Health?.IsAlive == false) { Stop(); return; }
                float sat = 0, contrast = 0, exposure = 0, hue = 0, chroma = 0, lens = 0, vig = 0, grain = 0, bloom = 0;
                float blurStart = 200, blurEnd = 300;
                Color filter = Color.white, vigColor = Color.black;
                bool blur = false;
                float W(float period) => Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.1f, period));
                foreach (var dose in Timeline.Doses)
                {
                    var L = Looks[dose.Drug]; float e = dose.Weight(t);
                    float nod = L.Nod > 0 ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 0.35f)), 6f) * L.Nod : 0f;
                    sat += L.Sat * e; contrast += L.Contrast * e; exposure += (L.Exposure - nod * 1.5f) * e;
                    hue += (L.Hue + L.HueSwing * W(L.HuePeriod)) * e;
                    filter *= Color.Lerp(Color.white, L.Filter, e);
                    chroma += (L.Chroma + UnityEngine.Random.value * L.ChromaJitter) * e;
                    lens += (L.Lens + L.LensSwing * W(L.LensPeriod)) * e;
                    float v = (L.Vignette + L.VigPulse * Mathf.Abs(W(L.VigPeriod)) + nod) * e;
                    if (v > 0f) vigColor = Color.Lerp(vigColor, L.VigColor, v / (vig + v));
                    vig += v; grain += L.Grain * e; bloom += L.Bloom * e;
                    if (L.BlurStart >= 0f && e > 0f)
                    {
                        blur = true;
                        blurStart = Mathf.Min(blurStart, Mathf.Lerp(200f, L.BlurStart, e));
                        blurEnd = Mathf.Min(blurEnd, Mathf.Lerp(300f, L.BlurEnd, e));
                    }
                }
                // Counter/needs modifiers: Molly edge darken, K-hole tunnel, Crack/PCP pulse/crash, Blotter/DMT bad trip.
                if (DrugNeeds.EdgeDarken > 0f) { vig += DrugNeeds.EdgeDarken; exposure -= DrugNeeds.EdgeDarken * 0.35f; }
                if (DrugNeeds.TunnelExtra > 0f) { vig += DrugNeeds.TunnelExtra * 0.30f; lens -= DrugNeeds.TunnelExtra * 0.25f; sat -= DrugNeeds.TunnelExtra * 25f; }
                if (DrugNeeds.PulseIntensity > 0f)
                {
                    float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (DrugNeeds.HeartBpm / 60f) * Mathf.PI)), 4f);
                    vig += beat * DrugNeeds.PulseIntensity * 0.28f;
                    if (beat > 0.2f) vigColor = Color.Lerp(vigColor, new Color(0.35f, 0f, 0f), DrugNeeds.PulseIntensity * 0.5f);
                }
                if (DrugNeeds.CrashVisual > 0f) { sat -= 45f * DrugNeeds.CrashVisual; exposure -= 0.25f * DrugNeeds.CrashVisual; vig += 0.22f * DrugNeeds.CrashVisual; }
                if (DrugNeeds.BadTripVisual > 0f)
                {
                    float bt = DrugNeeds.BadTripVisual;
                    hue += 65f * bt * Mathf.Sin(t * 1.4f);
                    chroma += 0.35f * bt;
                    lens += 0.25f * bt * Mathf.Sin(t * 1.1f);
                    vig += 0.25f * bt;
                    vigColor = Color.Lerp(vigColor, new Color(0.28f, 0.02f, 0.25f), bt * 0.6f);
                }
                // Multiple doses strengthen and extend the high; limits keep the view playable.
                _vol.weight = Mathf.Clamp01(fxStrength);
                _ca.saturation.Override(Mathf.Clamp(sat, -100f, 100f));
                _ca.contrast.Override(Mathf.Clamp(contrast, -100f, 100f));
                _ca.postExposure.Override(Mathf.Clamp(exposure, -1.5f, 1f));
                _ca.hueShift.Override(Mathf.Clamp(hue, -180f, 180f));
                _ca.colorFilter.Override(filter);
                _chroma.intensity.Override(Mathf.Clamp(chroma, 0f, 1f));
                _lens.intensity.Override(Mathf.Clamp(lens, -0.8f, 0.8f));
                _vig.intensity.Override(Mathf.Clamp(vig, 0f, 0.75f));
                _vig.color.Override(vigColor); _vig.smoothness.Override(0.6f);
                _grain.intensity.Override(Mathf.Clamp01(grain));
                _bloom.intensity.Override(Mathf.Clamp(bloom, 0f, 5f));
                if (blur)
                {
                    _dof.active = true; _dof.mode.Override(DepthOfFieldMode.Gaussian);
                    _dof.gaussianStart.Override(blurStart); _dof.gaussianEnd.Override(blurEnd);
                }
                else _dof.active = false;
            }
            catch (Exception ex) { Log.Err("DrugFx.Tick", ex); Stop(); }
        }

        internal static string DrugOf(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !itemId.StartsWith("hyland:products/")) return null;
            return itemId.Substring("hyland:products/".Length);
        }
    }

    /// <summary>The game applies a product's effects to the player here (after the consume animation's delay).</summary>
    [HarmonyPatch(typeof(ProductItemInstance), nameof(ProductItemInstance.ApplyEffectsToPlayer))]
    internal static class DrugFxApplyPatch
    {
        private static void Postfix(ProductItemInstance __instance, Il2CppScheduleOne.PlayerScripts.Player player)
        {
            try
            {
                if (player == null) return;
                var drug = DrugFx.DrugOf(__instance?.ID);
                if (drug == null)
                {
                    // Stock "Calming" property route also eases a blotter/DMT bad trip.
                    if (player == Il2CppScheduleOne.PlayerScripts.Player.Local)
                    {
                        var pdef = __instance?.Definition?.TryCast<ProductDefinition>();
                        if (pdef?.Properties != null)
                        {
                            for (int i = 0; i < pdef.Properties.Count; i++)
                                if (pdef.Properties[i] != null && pdef.Properties[i].Name.IndexOf("Calm", StringComparison.OrdinalIgnoreCase) >= 0)
                                { DrugNeeds.OnCalmingConsumed(); break; }
                        }
                    }
                    return;
                }
                var def = __instance.Definition?.TryCast<ProductDefinition>();
                float duration = def != null ? def.PlayerEffectDuration : 180f;
                DrugBody.AddPlayer(player, drug, duration);
                if (player == Il2CppScheduleOne.PlayerScripts.Player.Local) DrugFx.Start(drug, duration);
            }
            catch (Exception e) { Log.Err("DrugFxApplyPatch", e); }
        }
    }

    [HarmonyPatch(typeof(Product_Equippable), nameof(Product_Equippable.Equip))]
    internal static class DrugEquipPatch
    {
        private static void Postfix(Product_Equippable __instance, Il2CppScheduleOne.ItemFramework.ItemInstance item)
        {
            try { LabArt.OnEquip(__instance, item); }
            catch (Exception e) { Log.Err("DrugEquipPatch", e); }
        }
    }

    [HarmonyPatch(typeof(Product_Equippable), nameof(Product_Equippable.LoadInputPrompts))]
    internal static class DrugConsumePromptPatch
    {
        private static void Postfix(Product_Equippable __instance)
        {
            try { LabArt.FixConsumePrompt(__instance); }
            catch (Exception e) { Log.Err("DrugConsumePromptPatch", e); }
        }
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.PlayerScripts.PlayerInventory), nameof(Il2CppScheduleOne.PlayerScripts.PlayerInventory.Equip))]
    internal static class DrugHeldCleanupPatch
    {
        private static void Postfix(Il2CppScheduleOne.PlayerScripts.PlayerInventory __instance)
        {
            try
            {
                // S1API's runtime clones can remain active after switching slots. Only retire our old viewmodels.
                if (__instance.EquipContainer == null) return;
                foreach (var old in __instance.EquipContainer.GetComponentsInChildren<Product_Equippable>(true))
                    if (old != __instance.Equippable && DrugFx.DrugOf(old.itemInstance?.ID) != null && old.gameObject.activeSelf)
                    { old.UnloadInputPrompts(); old.gameObject.SetActive(false); }
                var current = __instance.Equippable?.TryCast<Product_Equippable>();
                if (current != null && DrugFx.DrugOf(current.itemInstance?.ID) != null)
                { current.gameObject.SetActive(true); LabArt.FixConsumePrompt(current); }
            }
            catch (Exception e) { Log.Err("DrugHeldCleanupPatch", e); }
        }
    }

    // The game's shared ClearEffectsFromPlayer is also used when replacing a high. Our per-dose
    // timers expire independently; scene changes, death and "hu_look fx off" explicitly clear them.
}

