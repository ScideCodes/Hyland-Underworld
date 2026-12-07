using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Il2CppScheduleOne.AvatarFramework;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.Product;
using Avatar = Il2CppScheduleOne.AvatarFramework.Avatar;

namespace HylandUnderworld
{
    /// <summary>Transient, additive character cues. Values are art direction, not a medical simulation.</summary>
    internal static class DrugBody
    {
        internal sealed class Profile
        {
            internal float Pupils, Droop, Alert, Jaw, Tremor, Sway, Nod, Nystagmus, Stiffness;
        }

        internal static readonly Dictionary<string, Profile> Profiles = new()
        {
            ["molly"] = new() { Pupils = .65f, Alert = .28f, Jaw = 1f, Tremor = .2f, Sway = .15f, Nystagmus = .12f },
            ["crack"] = new() { Pupils = .55f, Alert = .55f, Jaw = .3f, Tremor = .85f, Sway = .18f, Stiffness = .2f },
            ["ketamine"] = new() { Pupils = .22f, Droop = .35f, Sway = .85f, Nod = .15f, Nystagmus = .85f, Stiffness = .3f },
            ["xanax"] = new() { Droop = .65f, Sway = .65f, Nod = .45f },
            ["oxy"] = new() { Pupils = -.65f, Droop = .65f, Sway = .25f, Nod = .6f },
            ["lean"] = new() { Pupils = -.55f, Droop = .75f, Sway = .45f, Nod = .65f },
            ["tar"] = new() { Pupils = -.75f, Droop = .8f, Sway = .35f, Nod = .85f },
            ["blotter"] = new() { Pupils = .7f, Alert = .25f, Tremor = .2f, Sway = .25f },
            ["dmt"] = new() { Pupils = .6f, Droop = .25f, Tremor = .18f, Sway = .65f, Nystagmus = .25f },
            ["pcp"] = new() { Alert = .1f, Sway = .7f, Nystagmus = 1f, Stiffness = .85f, Tremor = .12f }
        };

        private sealed class BoneOffset
        {
            internal Transform Bone;
            private Quaternion _before, _after;
            private bool _applied;
            internal BoneOffset(Transform bone) { Bone = bone; }
            internal void Undo()
            {
                // Only undo our own pose. Animation or ragdoll may already have replaced it.
                if (_applied && Bone != null && Quaternion.Angle(Bone.localRotation, _after) < .02f) Bone.localRotation = _before;
                _applied = false;
            }
            internal void Apply(Vector3 angles)
            {
                if (Bone == null) return;
                _before = Bone.localRotation; _after = _before * Quaternion.Euler(angles);
                Bone.localRotation = _after; _applied = true;
            }
        }

        private sealed class State
        {
            internal Avatar Avatar;
            internal Il2CppScheduleOne.NPCs.NPC Npc;
            internal Il2CppScheduleOne.PlayerScripts.Player Player;
            internal readonly DrugDoseTimeline Timeline = new();
            internal readonly List<BoneOffset> Bones = new();
            internal readonly List<DrugJaw.Morph> Jaw = new();
            internal bool JawAttempted;
            internal float NextJawAttempt;
            internal float Phase, BlinkInterval, BlinkSpread, BlinkDuration;
            internal Eye Left, Right;
            internal State(Avatar avatar)
            {
                Avatar = avatar; Phase = Mathf.Abs(avatar.GetInstanceID() % 997) * .17f;
                Left = avatar.Eyes?.LeftEye; Right = avatar.Eyes?.RightEye;
                if (avatar.Eyes != null)
                { BlinkInterval = avatar.Eyes.blinkInterval; BlinkSpread = avatar.Eyes.blinkIntervalSpread; BlinkDuration = avatar.Eyes.blinkDuration; }
                Bones.Add(new(avatar.Effects?.HeadBone ?? avatar.LookController?.HeadBone));
                Bones.Add(new(avatar.MiddleSpine));
                Bones.Add(new(avatar.LeftShoulder)); Bones.Add(new(avatar.RightShoulder));
            }
            internal void Restore()
            {
                foreach (var b in Bones) b.Undo();
                foreach (var m in Jaw) m.Dispose(); Jaw.Clear();
                if (Avatar == null) return;
                foreach (var eye in new[] { Left, Right }) if (eye != null && (!Net.Coop || eye._eyeballRenderer != null))
                { eye.ResetDilation(); eye.ResetEyelidRestingState(); eye.ResetPupilOffset(); }
                if (Avatar.Eyes != null)
                { Avatar.Eyes.blinkInterval = BlinkInterval; Avatar.Eyes.blinkIntervalSpread = BlinkSpread; Avatar.Eyes.blinkDuration = BlinkDuration; }
            }
        }

        private sealed class PendingPlayer
        {
            internal Il2CppScheduleOne.PlayerScripts.Player Player;
            internal readonly DrugDoseTimeline Timeline = new();
            internal float NextAttempt;
        }
        // PlayerCode is synchronized by the game and survives a delayed/replaced avatar.
        private static readonly Dictionary<string, PendingPlayer> Pending = new();
        private static string PlayerKey(Il2CppScheduleOne.PlayerScripts.Player player)
            => string.IsNullOrEmpty(player.PlayerCode) ? "instance:" + player.GetInstanceID() : "player:" + player.PlayerCode;

        internal static void AddPlayer(Il2CppScheduleOne.PlayerScripts.Player player, string drug, float duration)
        {
            if (player == null || !Profiles.ContainsKey(drug)) return;
            if (!Net.Coop) { Add(player.Avatar, drug, duration, player: player); return; }
            string key = PlayerKey(player);
            if (!Pending.TryGetValue(key, out var pending)) Pending[key] = pending = new PendingPlayer();
            pending.Player = player;
            if (drug == "crack") duration = Mathf.Min(duration, 90f);
            if (drug == "dmt") duration = Mathf.Min(duration, 75f);
            pending.Timeline.Prune(Time.time);
            pending.Timeline.Add(drug, Time.time, duration);
        }

        private static bool AvatarReady(Avatar avatar)
            => avatar != null && avatar.gameObject.activeInHierarchy && avatar.Eyes?.LeftEye?._eyeballRenderer != null
                && avatar.Eyes?.RightEye?._eyeballRenderer != null && avatar.MiddleSpine != null
                && avatar.LeftShoulder != null && avatar.RightShoulder != null
                && (avatar.Effects?.HeadBone ?? avatar.LookController?.HeadBone) != null;

        private static void RetryPlayers()
        {
            if (Pending.Count == 0) return;
            if (!Core.WorldLoaded) return;
            var remove = new List<string>();
            foreach (var pair in Pending)
            {
                var pending = pair.Value;
                pending.Timeline.Prune(Time.time);
                if (pending.Timeline.Doses.Count == 0) { remove.Add(pair.Key); continue; }
                if (Time.time < pending.NextAttempt) continue;
                pending.NextAttempt = Time.time + .5f;
                try
                {
                    var player = pending.Player;
                    // A player object can be replaced during spawning. Resolve its stable code again.
                    foreach (var candidate in Places.Players())
                        if (PlayerKey(candidate) == pair.Key) { player = candidate; break; }
                    if (player == null) continue;
                    var avatar = player.Avatar;
                    if (!AvatarReady(avatar)) continue;
                    if (player.Health?.IsAlive == false) { remove.Add(pair.Key); continue; }
                    int key = avatar.GetInstanceID();
                    if (!States.TryGetValue(key, out var state)) States[key] = state = new State(avatar);
                    state.Player = player;
                    // Transfer the original Dose objects: never restart onset or extend expiry on retry.
                    state.Timeline.Doses.AddRange(pending.Timeline.Doses);
                    remove.Add(pair.Key);
                }
                catch (Exception e) { Log.Err("DrugBody pending player", e); }
            }
            foreach (var key in remove) Pending.Remove(key);
        }

        private static readonly Dictionary<int, State> States = new();
        private static readonly List<int> Expired = new();
        internal static void Add(Avatar avatar, string drug, float duration, Il2CppScheduleOne.NPCs.NPC npc = null, Il2CppScheduleOne.PlayerScripts.Player player = null)
        {
            if (avatar == null || !Profiles.ContainsKey(drug)) return;
            int key = avatar.GetInstanceID();
            if (!States.TryGetValue(key, out var s)) States[key] = s = new State(avatar);
            s.Npc = npc; s.Player = player;
            if (drug == "crack") duration = Mathf.Min(duration, 90f);
            if (drug == "dmt") duration = Mathf.Min(duration, 75f);
            s.Timeline.Prune(Time.time); s.Timeline.Add(drug, Time.time, duration);
            if (Profiles[drug].Jaw > 0 && !s.JawAttempted)
            { s.JawAttempted = true; DrugJaw.Build(avatar, s.Jaw); }
            Log.Msg($"DrugBody: {avatar.name} +{drug}, {s.Timeline.Doses.Count} dose(s), jaw meshes={s.Jaw.Count}");
        }

        internal static void Stop()
        {
            foreach (var s in States.Values) s.Restore();
            States.Clear(); Pending.Clear();
        }

        internal static void RemovePlayerDrugs(Il2CppScheduleOne.PlayerScripts.Player player, params string[] drugs)
        {
            if (player == null) return;
            var set = new HashSet<string>(drugs);
            if (Pending.TryGetValue(PlayerKey(player), out var pending))
            {
                pending.Timeline.Doses.RemoveAll(d => set.Contains(d.Drug));
                if (pending.Timeline.Doses.Count == 0) Pending.Remove(PlayerKey(player));
            }
            foreach (var s in States.Values)
            {
                if (s.Player == player) s.Timeline.Doses.RemoveAll(d => set.Contains(d.Drug));
            }
        }
        internal static void BeforeAnimation() { foreach (var s in States.Values) foreach (var b in s.Bones) b.Undo(); }

        internal static void LateTick()
        {
            RetryPlayers();
            if (States.Count == 0) return;
            Expired.Clear();
            foreach (var pair in States)
            {
                var s = pair.Value;
                try
                {
                    s.Timeline.Prune(Time.time);
                    if (!Core.WorldLoaded || s.Avatar == null || s.Timeline.Doses.Count == 0 || s.Npc?.Health?.IsDead == true || s.Player?.Health?.IsAlive == false)
                    { Expired.Add(pair.Key); continue; }
                    if (!s.Avatar.gameObject.activeInHierarchy || s.Avatar.Ragdolled || s.Player?.IsUnconscious == true) continue;
                    var p = Mix(s.Timeline);
                    if (s.Player == Il2CppScheduleOne.PlayerScripts.Player.Local && DrugNeeds.GumActive) p.Jaw *= 0.15f;
                    if (Net.Coop && p.Jaw > 0 && s.Jaw.Count == 0 && Time.time >= s.NextJawAttempt)
                    {
                        s.NextJawAttempt = Time.time + 2f;
                        DrugJaw.Build(s.Avatar, s.Jaw);
                    }
                    float t = Time.time + s.Phase;
                    float nod = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * .38f)), 5) * p.Nod;
                    foreach (var eye in new[] { s.Left, s.Right })
                    {
                        if (eye == null || (Net.Coop && eye._eyeballRenderer == null)) continue;
                        eye.SetDilation(Mathf.Clamp(eye._defaultPupilDilation + p.Pupils, .12f, 1.85f), false);
                        var lids = EyelidPosition.Lerp(eye._defaultEyelidRestingPosition, EyelidPosition.Alert, Mathf.Clamp01(p.Alert));
                        lids = EyelidPosition.Lerp(lids, EyelidPosition.Sedated, Mathf.Clamp01(p.Droop + nod * .3f));
                        eye.SetEyelidRestingState(lids, false);
                        // Slow drift and a quick corrective movement: bounded ocular nystagmus.
                        float saw = Mathf.Repeat(t * 1.6f, 1f);
                        float drift = saw < .82f ? Mathf.Lerp(-1, 1, saw / .82f) : Mathf.Lerp(1, -1, (saw - .82f) / .18f);
                        eye.SetPupilOffset(eye._defaultPupilAngleOffset + new Vector2(drift * p.Nystagmus * 2.2f, Mathf.Sin(t * 7.3f) * p.Nystagmus * .5f), false);
                    }
                    if (s.Avatar.Eyes != null)
                    {
                        s.Avatar.Eyes.blinkDuration = s.BlinkDuration * (1f + p.Droop * .8f);
                        s.Avatar.Eyes.blinkInterval = s.BlinkInterval * (1f + p.Alert * .5f);
                    }
                    float tremor = (Mathf.Sin(t * 31f) + .4f * Mathf.Sin(t * 47f)) * p.Tremor;
                    float sway = Mathf.Sin(t * .9f) * p.Sway;
                    s.Bones[0].Apply(new Vector3(nod * 9f + tremor * .3f, tremor * .35f, sway * 1.6f));
                    s.Bones[1].Apply(new Vector3(p.Droop * 1.8f - p.Stiffness * 1.2f, Mathf.Sin(t * .67f) * p.Sway * .7f, sway * 1.8f));
                    s.Bones[2].Apply(new Vector3(tremor * .6f, 0, -p.Stiffness * 2f));
                    s.Bones[3].Apply(new Vector3(-tremor * .5f, 0, p.Stiffness * 2f));
                    float clench = (.3f + .7f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.1f)), 2)) * p.Jaw;
                    float jaw = Mathf.Sin(t * 13f) * clench;
                    foreach (var morph in s.Jaw) morph.Apply(jaw, clench);
                }
                catch (Exception e) { Log.Err("DrugBody", e); Expired.Add(pair.Key); }
            }
            foreach (int key in Expired)
            {
                var s = States[key];
                string who = "removed avatar";
                try { who = s.Npc != null ? s.Npc.name : s.Player != null ? s.Player.name : "removed avatar"; } catch { }
                Log.Msg($"DrugBody: restoring {who}; remaining doses={s.Timeline.Doses.Count}");
                try { s.Restore(); } catch { }
                States.Remove(key);
            }
        }

        private static Profile Mix(DrugDoseTimeline timeline)
        {
            var p = new Profile();
            foreach (var dose in timeline.Doses)
            {
                var d = Profiles[dose.Drug]; float w = dose.Weight(Time.time);
                p.Pupils += d.Pupils * w; p.Droop += d.Droop * w; p.Alert += d.Alert * w;
                p.Jaw += d.Jaw * w; p.Tremor += d.Tremor * w; p.Sway += d.Sway * w;
                p.Nod += d.Nod * w; p.Nystagmus += d.Nystagmus * w; p.Stiffness += d.Stiffness * w;
            }
            p.Jaw = Mathf.Min(p.Jaw, 1.6f); p.Tremor = Mathf.Min(p.Tremor, 1.5f);
            p.Sway = Mathf.Min(p.Sway, 1.5f); p.Nod = Mathf.Min(p.Nod, 1.3f);
            p.Nystagmus = Mathf.Min(p.Nystagmus, 1.4f); p.Stiffness = Mathf.Min(p.Stiffness, 1.3f);
            p.Droop = Mathf.Min(p.Droop, 1f); p.Alert = Mathf.Min(p.Alert, 1f);
            return p;
        }

        internal static void Describe()
        {
            foreach (var s in States.Values)
            {
                var p = Mix(s.Timeline);
                Log.Msg($"DrugBody state {s.Avatar?.name}: doses={s.Timeline.Doses.Count} pupils={p.Pupils:F2} droop={p.Droop:F2} jaw={p.Jaw:F2} sway={p.Sway:F2} tremor={p.Tremor:F2} nystagmus={p.Nystagmus:F2}");
            }
        }
    }

    [HarmonyPatch(typeof(ProductItemInstance), nameof(ProductItemInstance.ApplyEffectsToNPC))]
    internal static class DrugBodyNpcPatch
    {
        private static void Postfix(ProductItemInstance __instance, Il2CppScheduleOne.NPCs.NPC npc)
        {
            try
            {
                var drug = DrugFx.DrugOf(__instance?.ID); if (drug == null || npc == null) return;
                var def = __instance.Definition?.TryCast<ProductDefinition>();
                DrugBody.Add(npc.Avatar, drug, def != null ? def.NPCEffectDuration : 180f, npc);
            }
            catch (Exception e) { Log.Err("DrugBodyNpcPatch", e); }
        }
    }
}
