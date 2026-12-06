using System;
using System.Linq;
using System.Collections.Generic;
using S1API.Console;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 8: Paranoia (client-only visuals & audio, zero arrest/combat side effects).
    /// Active when ModSettings.ParanoiaEnabled && (CaseFile >= 65 || stimulants crack/pcp active || forced).
    /// Spawns peripheral shadow-cop figures that vanish when looked directly at + soft siren/footstep audio.
    /// Reduced immediately by calming consumables (herbal_tea / water_bottle / recovery_snack / gum).
    /// </summary>
    internal static class Paranoia
    {
        private static GameObject _ghost, _audioGo;
        private static AudioSource _src;
        private static AudioClip _sirenClip, _stepClip;
        private static float _nextSpawn, _vanishAt, _nextSound;
        private static bool _forced;
        internal static int Sightings { get; private set; }
        internal static int Vanishes { get; private set; }

        internal static void ResetRuntime()
        {
            _forced = false;
            _nextSpawn = _vanishAt = _nextSound = 0f; Sightings = Vanishes = 0;
            ClearGhost();
            if (_audioGo != null) UnityEngine.Object.Destroy(_audioGo);
            _audioGo = null; _src = null;
        }

        private static bool ShouldTrigger()
        {
            if (!ModSettings.ParanoiaEnabled || DrugNeeds.CalmBuffer > 0f) return false;
            if (_forced) return true;
            return StoryState.CaseFile >= 65 || DrugNeeds.Paranoia >= 0.40f || DrugFx.DrugDoseCount("crack") > 0 || DrugFx.DrugDoseCount("pcp") > 0;
        }

        internal static void Tick()
        {
            if (!Core.WorldLoaded || !ShouldTrigger()) { if (_ghost != null) ClearGhost(); return; }
            var cam = Camera.main;
            if (cam == null) return;
            float now = Time.realtimeSinceStartup;

            if (_ghost != null)
            {
                Vector3 toGhost = _ghost.transform.position - cam.transform.position;
                float dist = toGhost.magnitude;
                float dot = dist > 0.01f ? Vector3.Dot(cam.transform.forward, toGhost / dist) : 0f;
                if (dot > 0.96f || now >= _vanishAt || dist < 3.5f)
                {
                    ClearGhost();
                    Vanishes++;
                    Log.Msg($"Paranoia: shadow cop vanished (dot={dot:F2}, vanishes={Vanishes})");
                }
            }
            else if (now >= _nextSpawn)
            {
                _nextSpawn = now + (_forced ? 4f : 14f);
                SpawnPeripheralGhost(cam);
            }

            if (now >= _nextSound)
            {
                _nextSound = now + (_forced ? 6f : 18f);
                PlayParanoiaCue();
            }
        }

        private static void SpawnPeripheralGhost(Camera cam)
        {
            try
            {
                var rng = new System.Random();
                float side = rng.Next(2) == 0 ? -1f : 1f;
                Vector3 dir = (cam.transform.right * side * 0.42f + cam.transform.forward * 0.90f).normalized;
                Vector3 pos = cam.transform.position + dir * (float)(11.0 + rng.NextDouble() * 5.0);
                pos.y = Places.PlayerPos().y;
                if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;

                var officer = UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.Police.PoliceOfficer>().FirstOrDefault(o => o?.Avatar != null && !GameNpcs.IsDown(o));
                var root = FeatureArt.Figure(officer?.Avatar, true);
                if (root == null) return;
                root.transform.position = pos;
                root.transform.rotation = Quaternion.LookRotation(cam.transform.position - pos);
                _ghost = root;
                _vanishAt = Time.realtimeSinceStartup + 8f;
                Sightings++;
                Log.Msg($"Paranoia: spawned shadow cop #{Sightings} at peripheral pos {pos} (non-lethal visual only)");
            }
            catch { }
        }

        private static void ClearGhost()
        {
            if (_ghost != null) { FeatureArt.Destroy(_ghost); _ghost = null; }
        }

        private static void PlayParanoiaCue()
        {
            try
            {
                if (_audioGo == null)
                {
                    _audioGo = new GameObject("HU_ParanoiaAudio");
                    UnityEngine.Object.DontDestroyOnLoad(_audioGo);
                    _src = _audioGo.AddComponent<AudioSource>();
                    _src.spatialBlend = 0f; _src.playOnAwake = false;
                    _sirenClip = MakeSweepClip("HU_ParaSiren", 540f, 760f, 0.9f);
                    _stepClip = MakeSweepClip("HU_ParaStep", 95f, 45f, 0.22f);
                }
                if (_src == null) return;
                var audio = Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.DevUtilities.Settings>.Instance?.AudioSettings;
                _src.volume = 0.18f * ModSettings.ScreenFxStrength * (audio?.MasterVolume ?? 1f) * (audio?.SFXVolume ?? 1f);
                _src.PlayOneShot(Sightings % 2 == 0 ? _sirenClip : _stepClip);
            }
            catch { }
        }

        private static AudioClip MakeSweepClip(string name, float f0, float f1, float dur)
        {
            int sr = 16000, n = Mathf.RoundToInt(sr * dur);
            var clip = AudioClip.Create(name, n, 1, sr, false);
            var buf = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float hz = Mathf.Lerp(f0, f1, Mathf.Sin(u * Mathf.PI));
                ph += 2f * Mathf.PI * hz / sr;
                float env = Mathf.Sin(u * Mathf.PI);
                buf[i] = Mathf.Sin(ph) * env * 0.45f;
            }
            clip.SetData(buf, 0);
            return clip;
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            switch (a)
            {
                case "on": case "spawn": _forced = true; var cam = Camera.main; if (cam != null) SpawnPeripheralGhost(cam); PlayParanoiaCue(); break;
                case "off": case "clear": _forced = false; ClearGhost(); break;
            }
            Log.Msg($"Paranoia: enabled={ModSettings.ParanoiaEnabled} forced={_forced} ghost={(_ghost != null)} sightings={Sightings} vanishes={Vanishes}");
        }
    }

    public sealed class HuParanoiaCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_paranoia";
        public override string CommandDescription => "Paranoia visual/audio test: hu_paranoia [status|spawn|on|off|clear]";
        public override string ExampleUsage => "hu_paranoia spawn";
        public override void ExecuteCommand(List<string> args)
        {
            try { Paranoia.Command(args); }
            catch (Exception e) { Log.Err("hu_paranoia", e); }
        }
    }
}
