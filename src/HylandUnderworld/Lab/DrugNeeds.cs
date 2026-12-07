using System;
using System.Collections.Generic;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Tools;
using Il2CppScheduleOne.UI;
using S1API.Console;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Per-drug counter/needs mechanics for the local player:
    ///  - Molly: Hydration drain (low -> edge darken, 0 -> blackout + hospital death; Water restores) + Jaw clench shake (Gum stops)
    ///  - Ketamine: K-Hole slowdown + tunnel vision (Coffee / Energy Drink pulls out)
    ///  - Xanax / Oxy / Tar / Lean: Drowsiness, nodding off, dangerous stacking overdose (Narcan reverses opioids, Coffee/Energy help Xanax/Lean)
    ///  - Crack / PCP: Heart rate + paranoia + PCP NPC aggression + come-down crash (Water + Snack eases crash)
    ///  - Blotter / DMT: Bad trip on heavy doses (Herbal Tea / calming item shortens)
    /// </summary>
    internal static class DrugNeeds
    {
        internal sealed class HudRow
        {
            public string Label, Value, Hint;
            public float Fill;
            public Color Color;
        }

        // Molly
        internal static float Hydration { get; private set; } = 100f;
        internal static float JawTension { get; private set; }
        internal static float GumTimer { get; private set; }
        internal static bool GumActive => GumTimer > 0f;
        internal static bool IsBlackoutActive => BlackoutAlpha > 0.1f;
        // Time to grab water / Narcan / a counter-item once a need hits 100% (dehydration 0%, overdose risk 100%).
        internal const float Grace = 30f;
        private static float _dehydBlackout;

        // Ketamine / Downers / Lean
        internal static float KHole { get; private set; }
        internal static float Drowsiness { get; private set; }
        internal static float OverdoseRisk { get; private set; }
        internal static float LeanSedation { get; private set; }
        internal static float StimBuffer { get; private set; }
        private static float _odCollapse, _nodTimer, _nodStrength;

        // Crack / PCP
        internal static float HeartBpm { get; private set; } = 72f;
        internal static float Paranoia { get; private set; }
        internal static float CrashTimer { get; private set; }
        internal static float CrashSeverity { get; private set; }
        private static float _stimPeakSince, _nextNpcAggro;
        private static bool _wasOnStim;
        private static readonly List<NPC> AggroNpcs = new List<NPC>();

        // Blotter / DMT
        internal static float BadTrip { get; private set; }
        internal static float CalmBuffer { get; private set; }

        // HUD / Screen outputs
        internal static float BlackoutAlpha { get; private set; }
        internal static string BlackoutText { get; private set; } = "";
        internal static float EdgeDarken { get; private set; }
        internal static float TunnelExtra { get; private set; }
        internal static float PulseIntensity { get; private set; }
        internal static float BadTripVisual { get; private set; }
        internal static float CrashVisual { get; private set; }

        // Camera offset undo tracking (never alters mouseX / mouseY aim)
        private static Vector3 _camPosOffset;
        private static Quaternion _camRotOffset = Quaternion.identity;
        private static bool _camApplied;

        // Notification cooldowns & state flags
        private static readonly Dictionary<string, float> WarnAt = new Dictionary<string, float>();
        private static bool _dying, _slowApplied, _dehydLogged, _odLogged;
        private static float _lastSpeedMult = 1f;

        internal static void ResetRuntime() => Stop();

        internal static void Stop()
        {
            UndoCamera();
            ClearSpeedSlow();
            ClearNpcAggro();
            Hydration = 100f; JawTension = 0f; GumTimer = 0f; _dehydBlackout = 0f;
            KHole = 0f; Drowsiness = 0f; OverdoseRisk = 0f; LeanSedation = 0f; StimBuffer = 0f;
            _odCollapse = 0f; _nodTimer = 0f; _nodStrength = 0f;
            HeartBpm = 72f; Paranoia = 0f; CrashTimer = 0f; CrashSeverity = 0f; _wasOnStim = false; _stimPeakSince = 0f;
            BadTrip = 0f; CalmBuffer = 0f;
            BlackoutAlpha = 0f; BlackoutText = "";
            EdgeDarken = 0f; TunnelExtra = 0f; PulseIntensity = 0f; BadTripVisual = 0f; CrashVisual = 0f;
            _dying = false; _dehydLogged = false; _odLogged = false;
            WarnAt.Clear();
        }

        internal static void OnDoseAdded(string drug, float duration)
        {
            if (drug == "molly")
            {
                if (DrugFx.DrugDoseCount("molly") <= 1 && Hydration > 98f) Hydration = 100f;
                Warn("molly_start", "Molly kicking in", "Drink Water often. Chew Gum if your jaw clenches.", 30f, "water_bottle", HudTips.Kind.Info);
            }
            else if (drug == "ketamine" && DrugFx.DrugDoseCount("ketamine") >= 2)
            {
                Warn("ket_stack", "Deep K-hole", "Drink Black Coffee or Volt Energy.", 20f, "coffee");
            }
            else if (drug is "xanax" or "oxy" or "tar" or "lean")
            {
                int downers = DrugFx.DrugDoseCount("xanax") + DrugFx.DrugDoseCount("oxy") + DrugFx.DrugDoseCount("tar") + DrugFx.DrugDoseCount("lean");
                bool mixLean = DrugFx.DrugDoseCount("lean") > 0 && (DrugFx.DrugDoseCount("xanax") > 0 || DrugFx.DrugDoseCount("oxy") > 0 || DrugFx.DrugDoseCount("tar") > 0);
                if (mixLean) Warn("lean_mix", "Dangerous mix: Lean + downers", "Stop dosing. Keep Narcan Spray ready.", 15f, "narcan", HudTips.Kind.Danger);
                else if (downers >= 2) Warn("downer_stack", "Too many downers", "Stop dosing. Black Coffee or Narcan Spray.", 15f, "narcan", HudTips.Kind.Danger);
            }
            else if (drug is "crack" or "pcp")
            {
                _wasOnStim = true;
                CrashTimer = 0f; CrashSeverity = 0f;
                if (drug == "pcp") Warn("pcp_start", "PCP rush", "Avoid people. Water + Electrolyte Bar after.", 25f, "recovery_snack");
            }
            else if (drug is "blotter" or "dmt")
            {
                int psy = DrugFx.DrugDoseCount("blotter") + DrugFx.DrugDoseCount("dmt");
                if (psy >= 2) Warn("badtrip_warn", "Trip getting too strong", "Drink Chamomile Tea.", 20f, "herbal_tea");
            }
        }

        // ---------------- consumable effects ----------------

        internal static void ApplyConsumable(string id)
        {
            switch (id)
            {
                case "water_bottle":
                    Hydration = Mathf.Clamp(Hydration + 60f, 0f, 100f);
                    _dehydBlackout = 0f;
                    if (CrashTimer > 0f)
                    {
                        CrashSeverity = Mathf.Max(0f, CrashSeverity - 0.45f);
                        CrashTimer *= 0.55f;
                        if (CrashSeverity <= 0.1f) { CrashTimer = 0f; CrashSeverity = 0f; }
                    }
                    Log.Msg($"DrugNeeds: Water Bottle consumed -> hydration={Hydration:F0}%, crash={CrashSeverity:F2}");
                    Toast("Hydrated", Hydration < 99f ? $"Hydration restored ({Hydration:F0}%)." : "Refreshed and hydrated.", "water_bottle");
                    break;

                case "gum":
                    GumTimer = 75f;
                    JawTension = 0f;
                    UndoCamera();
                    Log.Msg("DrugNeeds: Mint Gum chewed -> jaw clench suppressed for 75s");
                    Toast("Chewing Gum", "Jaw tension eased for 75 seconds.", "gum");
                    break;

                case "coffee":
                    StimBuffer = Mathf.Max(StimBuffer, 60f);
                    KHole = Mathf.Max(0f, KHole - 0.65f);
                    Drowsiness = Mathf.Max(0f, Drowsiness - 0.60f);
                    _nodStrength = 0f;
                    OverdoseRisk = Mathf.Max(0f, OverdoseRisk - 0.20f);
                    Log.Msg($"DrugNeeds: Coffee consumed -> K-hole={KHole:F2}, drowsiness={Drowsiness:F2}, stimBuffer=60s");
                    Toast("Black Coffee", "Head clearing. K-hole and Xanax drowsiness reduced.", "coffee");
                    break;

                case "energy_drink":
                    StimBuffer = Mathf.Max(StimBuffer, 60f);
                    KHole = Mathf.Max(0f, KHole - 0.65f);
                    LeanSedation = Mathf.Max(0f, LeanSedation - 0.70f);
                    Drowsiness = Mathf.Max(0f, Drowsiness - 0.45f);
                    Log.Msg($"DrugNeeds: Energy Drink consumed -> K-hole={KHole:F2}, leanSedation={LeanSedation:F2}, stimBuffer=60s");
                    Toast("Volt Energy", "Energy surge! Movement and focus returning.", "energy_drink");
                    break;

                case "narcan":
                    Overdose.OnNarcanUsed();
                    DrugFx.RemoveDrugs("oxy", "tar", "lean");
                    if (Player.Local != null) DrugBody.RemovePlayerDrugs(Player.Local, "oxy", "tar", "lean");
                    OverdoseRisk = 0f;
                    _odCollapse = 0f;
                    Drowsiness = Mathf.Max(0f, Drowsiness * 0.25f);
                    LeanSedation = 0f;
                    _nodStrength = 0f;
                    BlackoutAlpha = 0f;
                    Log.Msg("DrugNeeds: Narcan administered -> opioids (oxy/tar/lean) and overdose reversed instantly");
                    Toast("Narcan Applied", "Opioids reversed! Overdose stopped.", "narcan");
                    break;

                case "recovery_snack":
                    CrashSeverity = Mathf.Max(0f, CrashSeverity - 0.55f);
                    CrashTimer *= 0.45f;
                    Paranoia = Mathf.Max(0f, Paranoia - 0.40f);
                    HeartBpm = Mathf.Max(74f, HeartBpm - 32f);
                    if (Hydration >= 85f || CrashSeverity <= 0.12f) { CrashTimer = 0f; CrashSeverity = 0f; }
                    Log.Msg($"DrugNeeds: Electrolyte Bar eaten -> crash={CrashSeverity:F2}, bpm={HeartBpm:F0}, paranoia={Paranoia:F2}");
                    Toast("Come-Down Eased", CrashTimer <= 0f ? "Crash cleared." : "Crash eased. Drink water to finish recovering.", "recovery_snack");
                    break;

                case "herbal_tea":
                    OnCalmingConsumed();
                    Log.Msg($"DrugNeeds: Chamomile Tea consumed -> badTrip={BadTrip:F2}, calmBuffer={CalmBuffer:F0}s");
                    Toast("Calming Tea", "Breathing steadies. Visuals dialing back.", "herbal_tea");
                    break;
            }
        }

        internal static void OnCalmingConsumed()
        {
            CalmBuffer = Mathf.Max(CalmBuffer, 60f);
            BadTrip = Mathf.Max(0f, BadTrip - 0.60f);
            DrugFx.ShortenDrugs(0.50f, "blotter", "dmt");
        }

        // ---------------- frame tick ----------------

        internal static void Tick()
        {
            if (!Core.WorldLoaded || Player.Local == null || Player.Local.Health?.IsAlive == false)
            {
                if (_camApplied || _slowApplied || AggroNpcs.Count > 0 || BlackoutAlpha > 0f) Stop();
                return;
            }
            if (_dying) return;

            float dt = Time.deltaTime;
            if (dt <= 0f || dt > 0.5f) dt = 0.016f;
            float diffDt = dt * ModSettings.DifficultyScale;

            // Timers
            if (GumTimer > 0f) GumTimer = Mathf.Max(0f, GumTimer - dt);
            if (StimBuffer > 0f) StimBuffer = Mathf.Max(0f, StimBuffer - dt);
            if (CalmBuffer > 0f) CalmBuffer = Mathf.Max(0f, CalmBuffer - dt);

            float wMolly = DrugFx.DrugWeight("molly");
            int nMolly = DrugFx.DrugDoseCount("molly");
            float wKet = DrugFx.DrugWeight("ketamine");
            int nKet = DrugFx.DrugDoseCount("ketamine");
            float wXan = DrugFx.DrugWeight("xanax");
            float wOxy = DrugFx.DrugWeight("oxy");
            float wTar = DrugFx.DrugWeight("tar");
            float wLean = DrugFx.DrugWeight("lean");
            int nDowner = DrugFx.DrugDoseCount("xanax") + DrugFx.DrugDoseCount("oxy") + DrugFx.DrugDoseCount("tar") + DrugFx.DrugDoseCount("lean");
            int nUpper = DrugFx.DrugDoseCount("crack") + DrugFx.DrugDoseCount("pcp");
            if (nUpper >= 3 && !Overdose.PlayerDowned)
                AddUpperOverdosePressure(diffDt * .08f * (nUpper - 1));
            float wCrack = DrugFx.DrugWeight("crack");
            float wPcp = DrugFx.DrugWeight("pcp");
            float wBlot = DrugFx.DrugWeight("blotter");
            float wDmt = DrugFx.DrugWeight("dmt");
            int nPsy = DrugFx.DrugDoseCount("blotter") + DrugFx.DrugDoseCount("dmt");

            // 1. Molly: Hydration + Jaw Clench
            if (nMolly > 0)
            {
                float drain = (0.55f + 0.50f * Mathf.Max(0, nMolly - 1)) * Mathf.Max(0.4f, wMolly);
                Hydration = Mathf.Max(0f, Hydration - drain * diffDt);
                if (Hydration <= 35f && Hydration > 0f)
                    Warn("molly_thirst", "Dehydrated", "Drink a Water Bottle now.", 18f, "water_bottle", HudTips.Kind.Danger);
                if (Hydration <= 0f)
                {
                    _dehydBlackout += dt;
                    if (!_dehydLogged) { _dehydLogged = true; Log.Msg("DrugNeeds: Molly hydration hit 0% -> blackout starting"); }
                    if (_dehydBlackout >= Grace) { TriggerDeath("Molly dehydration"); return; }
                }
                else { _dehydBlackout = Mathf.Max(0f, _dehydBlackout - dt * 2f); _dehydLogged = false; }

                if (!GumActive)
                {
                    JawTension = Mathf.Min(1f, JawTension + dt * (0.024f + 0.014f * Mathf.Max(0, nMolly - 1)));
                    if (JawTension >= 0.55f)
                        Warn("molly_jaw", "Jaw clenching", "Chew Mint Gum.", 25f, "gum");
                }
                else JawTension = Mathf.Max(0f, JawTension - dt * 0.5f);
            }
            else
            {
                _dehydBlackout = 0f; _dehydLogged = false;
                Hydration = Mathf.Min(100f, Hydration + dt * 2.5f);
                JawTension = Mathf.Max(0f, JawTension - dt * 0.25f);
            }

            // 2. Ketamine: K-Hole
            if (nKet > 0)
            {
                float target = Mathf.Clamp01(0.32f + 0.34f * (nKet - 1));
                float rate = (StimBuffer > 0f ? 0.015f : 0.055f) * Mathf.Max(0.4f, wKet);
                if (StimBuffer > 0f) target *= 0.35f;
                KHole = Mathf.MoveTowards(KHole, target, rate * dt);
                if (KHole >= 0.45f) Warn("ket_hole", "Entering a K-hole", "Drink Black Coffee or Volt Energy.", 22f, "coffee");
            }
            else KHole = Mathf.Max(0f, KHole - dt * 0.14f);

            // 3. Xanax / Oxy / Tar / Lean: Drowsiness, Nodding off, Overdose
            if (nDowner > 0)
            {
                float dLoad = wXan * 0.45f + wOxy * 0.55f + wTar * 0.72f + wLean * 0.50f;
                float stimCut = StimBuffer > 0f ? 0.45f : 1f;
                Drowsiness = Mathf.Clamp01(Drowsiness + dLoad * 0.035f * stimCut * dt);
                if (Drowsiness >= 0.55f && StimBuffer <= 0f)
                {
                    _nodTimer += dt;
                    float period = Mathf.Lerp(11f, 5.5f, Drowsiness);
                    if (_nodTimer >= period)
                    {
                        _nodTimer = 0f;
                        _nodStrength = 1f;
                        Warn("nod_off", "Nodding off", "Drink Black Coffee. Stop taking downers.", 16f, "coffee");
                    }
                }
                _nodStrength = Mathf.Max(0f, _nodStrength - dt * 0.55f);

                // Lean sedation
                if (DrugFx.DrugDoseCount("lean") > 0)
                {
                    float lTarget = StimBuffer > 0f ? 0.25f : Mathf.Clamp01(0.48f + 0.25f * (DrugFx.DrugDoseCount("lean") - 1));
                    LeanSedation = Mathf.MoveTowards(LeanSedation, lTarget, dt * 0.06f);
                }
                else LeanSedation = Mathf.Max(0f, LeanSedation - dt * 0.15f);

                // Overdose risk (stacking downers or mixing Lean + Xanax/Oxy/Tar)
                float odLoad = DrugFx.DrugDoseCount("tar") * 0.44f
                             + DrugFx.DrugDoseCount("oxy") * 0.38f
                             + DrugFx.DrugDoseCount("xanax") * 0.32f
                             + DrugFx.DrugDoseCount("lean") * 0.30f;
                bool dangerousMix = (DrugFx.DrugDoseCount("lean") > 0 && (DrugFx.DrugDoseCount("xanax") > 0 || DrugFx.DrugDoseCount("oxy") > 0 || DrugFx.DrugDoseCount("tar") > 0))
                                 || nDowner >= 2;
                if (dangerousMix && odLoad >= 0.65f)
                {
                    float climb = (odLoad - 0.55f) * 0.095f;
                    OverdoseRisk = Mathf.Clamp01(OverdoseRisk + climb * diffDt);
                    if (OverdoseRisk >= 0.45f && OverdoseRisk < 1f)
                        Warn("od_risk", "Overdose", "Use Narcan Spray now.", 12f, "narcan", HudTips.Kind.Danger);
                }
                else if (nUpper < 3)
                {
                    OverdoseRisk = Mathf.Max(0f, OverdoseRisk - dt * 0.05f);
                }
            }
            else
            {
                Drowsiness = Mathf.Max(0f, Drowsiness - dt * 0.10f);
                LeanSedation = Mathf.Max(0f, LeanSedation - dt * 0.15f);
                if (nUpper < 3) OverdoseRisk = Mathf.Max(0f, OverdoseRisk - dt * 0.15f);
                _nodStrength = Mathf.Max(0f, _nodStrength - dt);
            }

            // Both overdose sources share one timer, ticked once before drawing the overlay.
            if (OverdoseRisk >= 1f && !Overdose.PlayerDowned)
            {
                _odCollapse = Mathf.Min(Grace, _odCollapse + diffDt);
                string reason = nUpper >= 3 ? "upper overdose" : "downer overdose";
                if (!_odLogged) { _odLogged = true; Log.Msg("DrugNeeds: " + reason + " collapse triggered!"); }
                if (_odCollapse >= Grace && !Overdose.HandlePlayerCollapse(reason)) { TriggerDeath(reason); return; }
            }
            else if (!Overdose.PlayerDowned) { _odCollapse = Mathf.Max(0f, _odCollapse - dt * 1.5f); _odLogged = false; }

            // 4. Crack / PCP: Heart Rate, Paranoia, NPC Aggression, Come-Down Crash
            float stimW = wCrack + wPcp * 1.1f;
            if (DrugFx.DrugDoseCount("crack") + DrugFx.DrugDoseCount("pcp") > 0)
            {
                _wasOnStim = true;
                _stimPeakSince += dt;
                float targetBpm = Mathf.Clamp(112f + stimW * 42f + (DrugFx.DrugDoseCount("crack") + DrugFx.DrugDoseCount("pcp") - 1) * 22f, 80f, 195f);
                HeartBpm = Mathf.MoveTowards(HeartBpm, targetBpm, dt * 18f);
                Paranoia = Mathf.Clamp01(Paranoia + dt * (0.022f + 0.018f * stimW));
                if (HeartBpm >= 155f) Warn("stim_bpm", "Heart racing", "Drink Water. Eat an Electrolyte Bar.", 24f, "recovery_snack");
                if (wPcp > 0.25f && Paranoia >= 0.35f) TickPcpNpcAggro();
            }
            else
            {
                if (_wasOnStim && _stimPeakSince > 4f)
                {
                    _wasOnStim = false;
                    CrashTimer = 42f;
                    CrashSeverity = Mathf.Clamp(0.45f + Paranoia * 0.45f, 0.45f, 0.9f);
                    _stimPeakSince = 0f;
                    Warn("stim_crash", "Crashing", "Drink Water + eat an Electrolyte Bar.", 20f, "recovery_snack");
                    Log.Msg($"DrugNeeds: Crack/PCP crash started (severity={CrashSeverity:F2}, dur={CrashTimer:F0}s)");
                }
                ClearNpcAggro();
                HeartBpm = Mathf.MoveTowards(HeartBpm, 72f, dt * 12f);
                Paranoia = Mathf.Max(0f, Paranoia - dt * 0.08f);
                if (CrashTimer > 0f)
                {
                    CrashTimer = Mathf.Max(0f, CrashTimer - dt);
                    if (CrashTimer <= 0f) CrashSeverity = 0f;
                }
            }

            // 5. Blotter / DMT: Bad Trip
            if (nPsy >= 2 || (DrugFx.DrugDoseCount("blotter") > 0 && DrugFx.DrugDoseCount("dmt") > 0))
            {
                float rate = CalmBuffer > 0f ? 0.005f : 0.045f * Mathf.Max(1, nPsy - 1);
                BadTrip = Mathf.Clamp01(BadTrip + rate * dt);
                if (BadTrip >= 0.35f) Warn("bad_trip", "Bad trip", "Drink Chamomile Tea.", 22f, "herbal_tea", HudTips.Kind.Danger);
            }
            else if (nPsy == 0)
            {
                BadTrip = Mathf.Max(0f, BadTrip - dt * 0.16f);
            }
            else
            {
                BadTrip = Mathf.Max(0f, BadTrip - dt * (CalmBuffer > 0f ? 0.25f : 0.05f));
            }

            // 6. Apply outputs (movement slow, disorientation, visual flags, blackout)
            float speedMult = 1f;
            if (KHole > 0.15f) speedMult *= Mathf.Lerp(1f, 0.42f, Mathf.InverseLerp(0.15f, 1f, KHole));
            if (LeanSedation > 0.15f) speedMult *= Mathf.Lerp(1f, 0.56f, Mathf.InverseLerp(0.15f, 1f, LeanSedation));
            if (CrashTimer > 0f) speedMult *= Mathf.Lerp(1f, 0.72f, CrashSeverity);
            if (_odCollapse > 0f) speedMult *= 0.6f;
            ApplySpeedSlow(speedMult);

            try { Player.Local.Disoriented = BadTrip >= 0.45f; } catch { }

            EdgeDarken = Hydration < 35f ? Mathf.InverseLerp(35f, 5f, Hydration) * 0.55f : 0f;
            TunnelExtra = KHole * 0.85f;
            PulseIntensity = HeartBpm > 125f ? Mathf.InverseLerp(125f, 190f, HeartBpm) : 0f;
            BadTripVisual = BadTrip;
            CrashVisual = CrashTimer > 0f ? CrashSeverity : 0f;

            // Blackout overlay priority: Overdose > Dehydration > Nod off
            if (_odCollapse > 0f)
            {
                // dim but keep the screen usable so the player can still reach the cure; fully dark only at the very end
                BlackoutAlpha = Blackout(_odCollapse);
                int left = Mathf.CeilToInt(Grace - _odCollapse);
                BlackoutText = ((DrugFx.DrugDoseCount("oxy") + DrugFx.DrugDoseCount("tar") + DrugFx.DrugDoseCount("lean")) > 0
                    ? "OVERDOSE: USE NARCAN NOW"
                    : "OVERDOSE: COLLAPSING") + $"  {left}s";
            }
            else if (_dehydBlackout > 0f)
            {
                BlackoutAlpha = Blackout(_dehydBlackout);
                BlackoutText = $"BLACKING OUT: DRINK WATER  {Mathf.CeilToInt(Grace - _dehydBlackout)}s";
            }
            else if (_nodStrength > 0.05f)
            {
                BlackoutAlpha = Mathf.SmoothStep(0f, 0.88f, _nodStrength);
                BlackoutText = "NODDING OFF";
            }
            else
            {
                BlackoutAlpha = 0f;
                BlackoutText = "";
            }
        }

        // ---------------- camera shake (Molly jaw clench) ----------------

        internal static void BeforeCamera() => UndoCamera();

        internal static void LateTick()
        {
            if (!Core.WorldLoaded || _dying || Player.Local?.Health?.IsAlive == false || !ModSettings.CameraShakeEnabled) return;
            float shake = 0f;
            if (DrugFx.DrugDoseCount("molly") > 0 && !GumActive) shake = JawTension * 0.85f;
            if (BadTrip >= 0.4f) shake = Mathf.Max(shake, (BadTrip - 0.3f) * 0.45f);
            if (shake <= 0.01f) return;
            try
            {
                var cam = PlayerSingleton<PlayerCamera>.Instance?.Camera;
                if (cam == null) return;
                float t = Time.time;
                // High-frequency subtle jaw tremor (camera only, bounded so aiming/play stays smooth)
                float rx = (Mathf.Sin(t * 37f) + 0.5f * Mathf.Sin(t * 53f)) * 0.32f * shake;
                float ry = (Mathf.Cos(t * 41f) + 0.5f * Mathf.Cos(t * 61f)) * 0.25f * shake;
                float rz = Mathf.Sin(t * 29f) * 0.55f * shake;
                _camPosOffset = new Vector3(Mathf.Sin(t * 43f), Mathf.Cos(t * 47f), 0f) * (0.0032f * shake);
                _camRotOffset = Quaternion.Euler(rx, ry, rz);
                cam.transform.localPosition += _camPosOffset;
                cam.transform.localRotation = cam.transform.localRotation * _camRotOffset;
                _camApplied = true;
            }
            catch { }
        }

        private static void UndoCamera()
        {
            if (!_camApplied) return;
            _camApplied = false;
            try
            {
                var cam = PlayerSingleton<PlayerCamera>.Instance?.Camera;
                if (cam == null) return;
                cam.transform.localPosition -= _camPosOffset;
                cam.transform.localRotation = cam.transform.localRotation * Quaternion.Inverse(_camRotOffset);
            }
            catch { }
            _camPosOffset = Vector3.zero;
            _camRotOffset = Quaternion.identity;
        }

        // ---------------- movement speed & NPCs ----------------

        private static void ApplySpeedSlow(float mult)
        {
            if (Mathf.Abs(mult - _lastSpeedMult) < 0.02f && (mult < 0.99f) == _slowApplied) return;
            _lastSpeedMult = mult;
            try
            {
                var stack = PlayerSingleton<PlayerMovement>.Instance?.MoveSpeedMultiplierStack;
                if (stack == null) return;
                stack.Remove("HU_NeedsSlow");
                if (mult < 0.99f)
                {
                    var entry = new FloatStack.StackEntry("HU_NeedsSlow", Mathf.Clamp(mult, 0.35f, 1f), FloatStack.EStackMode.Multiplicative, 50);
                    stack.Add(entry);
                    _slowApplied = true;
                }
                else _slowApplied = false;
            }
            catch { }
        }

        private static void ClearSpeedSlow()
        {
            if (!_slowApplied) return;
            _slowApplied = false;
            _lastSpeedMult = 1f;
            try { PlayerSingleton<PlayerMovement>.Instance?.MoveSpeedMultiplierStack?.Remove("HU_NeedsSlow"); } catch { }
        }

        private static void TickPcpNpcAggro()
        {
            if (Time.realtimeSinceStartup < _nextNpcAggro) return;
            _nextNpcAggro = Time.realtimeSinceStartup + 14f;
            try
            {
                var me = Player.Local;
                if (me == null) return;
                Vector3 pos = me.transform.position;
                foreach (var npc in UnityEngine.Object.FindObjectsOfType<NPC>())
                {
                    if (npc == null || npc.Health == null || npc.Health.IsDead || npc.Health.IsKnockedOut) continue;
                    if (npc.gameObject.name.StartsWith("hu_", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Vector3.Distance(pos, npc.transform.position) > 5.5f) continue;
                    var cb = npc.Behaviour?.CombatBehaviour;
                    if (cb == null || cb.Target != null) continue;
                    cb.GiveUpAfterSuccessfulHits = 1;
                    cb.GiveUpRange = 12f;
                    cb.SetTargetAndEnable_Server(me.NetworkObject);
                    AggroNpcs.Add(npc);
                    Warn("pcp_npc", $"{npc.FirstName} is angry at you", "Walk away. Avoid eye contact.", 15f);
                    Log.Msg($"DrugNeeds: PCP provoked nearby NPC '{npc.FullName}'");
                    break;
                }
            }
            catch (Exception e) { Log.Warn("DrugNeeds PCP aggro: " + e.Message); }
        }

        private static void ClearNpcAggro()
        {
            if (AggroNpcs.Count == 0) return;
            foreach (var npc in AggroNpcs)
            {
                try { npc?.Behaviour?.CombatBehaviour?.EndCombat(); } catch { }
            }
            AggroNpcs.Clear();
        }

        // ---------------- death through stock game flow ----------------

        internal static void AddUpperOverdosePressure(float delta)
        {
            OverdoseRisk = Mathf.Clamp01(OverdoseRisk + delta);
            if (OverdoseRisk >= 0.45f && OverdoseRisk < 1f)
                Warn("upper_od", "Stimulant overdose", "Drink Water + eat an Electrolyte Bar now.", 12f, "recovery_snack", HudTips.Kind.Danger);
        }

        internal static void SetDownedOverlay(float alpha, string text)
        {
            BlackoutAlpha = Mathf.Clamp01(alpha);
            BlackoutText = text ?? "";
        }

        private static float Blackout(float t) => t < Grace - 4f ? Mathf.Lerp(0.15f, 0.6f, t / (Grace - 4f)) : Mathf.Lerp(0.6f, 1f, (t - (Grace - 4f)) / 4f);

        internal static void ForceDeathNow(string reason) => TriggerDeath(reason);

        private static void TriggerDeath(string reason)
        {
            if (_dying) return;
            _dying = true;
            Log.Msg($"DrugNeeds: triggering stock death flow ({reason})");
            Stop();
            DrugFx.Stop();
            DrugBody.Stop();
            try
            {
                var h = Player.Local?.Health;
                if (h != null)
                {
                    h.TakeDamage(10000f, false, false);
                    if (h.IsAlive) h.SendDie();
                }
            }
            catch (Exception e) { Log.Err("DrugNeeds.TriggerDeath", e); }
        }

        // ---------------- HUD rows ----------------

        internal static void GetHudRows(List<HudRow> rows)
        {
            rows.Clear();
            if (!Core.WorldLoaded || Player.Local?.Health?.IsAlive == false) return;

            if (DrugFx.DrugDoseCount("molly") > 0 || Hydration < 98f)
            {
                Color c = Hydration <= 25f ? UiTheme.Red2 : Hydration <= 45f ? UiTheme.Amber : UiTheme.H("4FB8F0");
                string hint = Hydration <= 35f ? "DRINK WATER" : "";
                rows.Add(new HudRow { Label = "HYDRATION", Value = $"{Hydration:F0}%", Fill = Hydration / 100f, Color = c, Hint = hint });
            }
            if (DrugFx.DrugDoseCount("molly") > 0 || JawTension > 0.1f || GumActive)
            {
                if (GumActive)
                    rows.Add(new HudRow { Label = "MINT GUM", Value = $"{GumTimer:F0}s", Fill = GumTimer / 75f, Color = UiTheme.Money, Hint = "JAW CALM" });
                else
                    rows.Add(new HudRow { Label = "JAW CLENCH", Value = $"{JawTension * 100f:F0}%", Fill = JawTension, Color = JawTension > 0.55f ? UiTheme.Amber : UiTheme.Paper, Hint = JawTension > 0.55f ? "CHEW GUM" : "" });
            }
            if (KHole > 0.1f)
                rows.Add(new HudRow { Label = "K-HOLE", Value = $"{KHole * 100f:F0}%", Fill = KHole, Color = KHole > 0.5f ? UiTheme.Red2 : UiTheme.Amber, Hint = KHole > 0.4f ? "COFFEE / ENERGY" : "" });
            if (OverdoseRisk > 0.15f)
                rows.Add(new HudRow { Label = "OVERDOSE RISK", Value = $"{OverdoseRisk * 100f:F0}%", Fill = OverdoseRisk, Color = UiTheme.Red2, Hint = "USE NARCAN" });
            else if (Drowsiness > 0.15f)
                rows.Add(new HudRow { Label = "DROWSINESS", Value = $"{Drowsiness * 100f:F0}%", Fill = Drowsiness, Color = Drowsiness > 0.55f ? UiTheme.Amber : UiTheme.Muted, Hint = Drowsiness > 0.5f ? "COFFEE / NARCAN" : "" });
            if (LeanSedation > 0.15f)
                rows.Add(new HudRow { Label = "SEDATION", Value = $"{LeanSedation * 100f:F0}%", Fill = LeanSedation, Color = UiTheme.H("9D5CE6"), Hint = LeanSedation > 0.45f ? "ENERGY DRINK" : "" });
            if (HeartBpm > 105f)
                rows.Add(new HudRow { Label = "HEART RATE", Value = $"{HeartBpm:F0} BPM", Fill = Mathf.InverseLerp(70f, 195f, HeartBpm), Color = HeartBpm > 155f ? UiTheme.Red2 : UiTheme.Amber, Hint = HeartBpm > 150f ? "WATER + SNACK" : "" });
            if (CrashTimer > 0f)
                rows.Add(new HudRow { Label = "CRASH", Value = $"{CrashTimer:F0}s", Fill = CrashSeverity, Color = UiTheme.Amber, Hint = "WATER + SNACK" });
            if (BadTrip > 0.1f)
                rows.Add(new HudRow { Label = "BAD TRIP", Value = $"{BadTrip * 100f:F0}%", Fill = BadTrip, Color = UiTheme.Red2, Hint = "HERBAL TEA" });
        }

        // ---------------- warnings & debug ----------------

        private static void Warn(string key, string title, string msg, float cooldown, string iconId = null, HudTips.Kind kind = HudTips.Kind.Warn)
        {
            float now = Time.realtimeSinceStartup;
            if (WarnAt.TryGetValue(key, out float next) && now < next) return;
            WarnAt[key] = now + cooldown;
            HudTips.Show(key, title, msg, kind, iconId);
            Log.Msg($"DrugNeeds warning [{key}]: {msg}");
        }

        private static void Toast(string title, string msg, string iconId = null)
        {
            HudTips.Show("used_" + (iconId ?? title), title, msg, HudTips.Kind.Good, iconId, 4f);
        }

        internal static void DebugCmd(List<string> args)
        {
            string sub = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            switch (sub)
            {
                case "clear": Stop(); Log.Msg("DrugNeeds: cleared"); break;
                case "molly_mild":
                    DrugFx.Start("molly", 120f);
                    Hydration = 85f; JawTension = 0.05f; GumTimer = 0f;
                    Tick();
                    break;
                case "molly_low":
                    DrugFx.Start("molly", 120f);
                    Hydration = 22f; JawTension = 0.7f; GumTimer = 0f;
                    Tick();
                    break;
                case "molly_empty":
                    DrugFx.Start("molly", 120f);
                    Hydration = 0f; _dehydBlackout = 1.6f;
                    Tick();
                    break;
                case "ket":
                    DrugFx.Start("ketamine", 120f); DrugFx.Start("ketamine", 120f);
                    KHole = 0.78f;
                    Tick();
                    break;
                case "od":
                    DrugFx.Start("oxy", 120f); DrugFx.Start("tar", 120f); DrugFx.Start("lean", 120f);
                    Drowsiness = 0.80f; OverdoseRisk = 0.72f; _odCollapse = 0f;
                    Tick();
                    break;
                case "od_fatal":
                    DrugFx.Start("oxy", 120f); DrugFx.Start("tar", 120f); DrugFx.Start("lean", 120f);
                    Drowsiness = 0.95f; OverdoseRisk = 1.0f; _odCollapse = 4.5f;
                    Tick();
                    break;
                case "crash":
                    HeartBpm = 148f; Paranoia = 0.65f; CrashTimer = 38f; CrashSeverity = 0.8f;
                    Tick();
                    break;
                case "badtrip":
                    DrugFx.Start("blotter", 120f); DrugFx.Start("dmt", 75f);
                    BadTrip = 0.78f;
                    Tick();
                    break;
                case "shops":
                    Consumables.LogShopListings();
                    break;
            }
            Log.Msg($"DrugNeeds status: hydration={Hydration:F1}% jaw={JawTension:F2} gum={GumTimer:F0}s kHole={KHole:F2} drowsy={Drowsiness:F2} od={OverdoseRisk:F2} leanSed={LeanSedation:F2} bpm={HeartBpm:F0} crash={CrashTimer:F0}s badTrip={BadTrip:F2} blackout={BlackoutAlpha:F2} alive={Player.Local?.Health?.IsAlive}");
        }
    }

    public sealed class HuNeedsCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_needs";
        public override string CommandDescription => "Inspect or test drug needs/neutralizer states: hu_needs [status|molly_low|molly_empty|ket|od|crash|badtrip|clear]";
        public override string ExampleUsage => "hu_needs status";
        public override void ExecuteCommand(List<string> args)
        {
            try { DrugNeeds.DebugCmd(args); }
            catch (Exception e) { Log.Err("hu_needs", e); }
        }
    }

    public sealed class HuHintCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_hint";
        public override string CommandDescription => "Debug: show the stock game hint box (hu_hint text) or a drug tip (hu_hint tip)";
        public override string ExampleUsage => "hu_hint Press TAB to open your phone";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args.Count > 0 && args[0] == "tip") { HudTips.Show("debug", "Jaw clenching", "Chew Mint Gum.", HudTips.Kind.Warn, "gum", 8f); return; }
                HudTips.DebugStockHint(args.Count > 0 ? string.Join(" ", args) : "Press TAB to open your phone");
            }
            catch (Exception e) { Log.Err("hu_hint", e); }
        }
    }
}
