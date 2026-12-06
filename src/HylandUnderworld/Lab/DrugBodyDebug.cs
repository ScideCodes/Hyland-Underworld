using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Il2CppScheduleOne.Product;
using S1API.Console;

namespace HylandUnderworld
{
    public sealed class HuBodyCommand : BaseConsoleCommand
    {
        private static ProductItemInstance _testProduct;
        public override string CommandWord => "hu_body";
        public override string CommandDescription => "Test character cues on Vince: <drug> | off | status | shot <name>";
        public override string ExampleUsage => "hu_body molly";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args.Count > 0 && args[0] == "player_shot")
                {
                    var playerAvatar = Il2CppScheduleOne.PlayerScripts.Player.Local?.Avatar;
                    if (playerAvatar != null) Shot(playerAvatar, args.Count > 1 ? args[1] : "player_body");
                    return;
                }
                var npc = Actors.Vince?.gameObject.GetComponent<Il2CppScheduleOne.NPCs.NPC>();
                if (npc?.Avatar == null) { Log.Msg("hu_body: Vince unavailable"); return; }
                string op = args.Count > 0 ? args[0] : "status";
                if (op == "off") { _testProduct?.ClearEffectsFromNPC(npc); _testProduct = null; DrugBody.Stop(); Log.Msg("DrugBody: restored all avatars"); }
                else if (op == "status") DrugBody.Describe();
                else if (op == "shot") Shot(npc.Avatar, args.Count > 1 ? args[1] : "body");
                else
                {
                    var def = Il2CppScheduleOne.Registry.GetItem("hyland:products/" + op)?.TryCast<ProductDefinition>();
                    if (def == null) { Log.Msg("hu_body: unknown drug " + op); return; }
                    _testProduct = def.GetDefaultInstance(1).TryCast<ProductItemInstance>();
                    int duration = def.NPCEffectDuration;
                    try
                    {
                        if (args.Count > 1 && int.TryParse(args[1], out int testDuration)) def.NPCEffectDuration = Math.Max(31, testDuration);
                        _testProduct.ApplyEffectsToNPC(npc);
                    }
                    finally { def.NPCEffectDuration = duration; }
                }
            }
            catch (Exception e) { Log.Err("hu_body", e); }
        }

        internal static void Shot(Il2CppScheduleOne.AvatarFramework.Avatar avatar, string name, bool fullBody = false)
        {
            var layers = new List<(GameObject go, int layer)>();
            GameObject cameraGo = null, keyGo = null, fillGo = null;
            RenderTexture rt = null; Texture2D texture = null; var previous = RenderTexture.active;
            bool culled = avatar.IsCulled;
            try
            {
                avatar.SetVisible(true);
                int normalMask = Camera.main != null ? Camera.main.cullingMask : ~0;
                foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
                {
                    // Preserve the game's exclusion of the simplified shadow-caster avatar.
                    if (renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ||
                        renderer.name.Contains("shadow", StringComparison.OrdinalIgnoreCase) ||
                        (avatar._impostor != null && renderer.transform.IsChildOf(avatar._impostor.transform)) ||
                        (normalMask & (1 << renderer.gameObject.layer)) == 0) continue;
                    layers.Add((renderer.gameObject, renderer.gameObject.layer)); renderer.gameObject.layer = 20;
                }
                var left = avatar.Eyes.LeftEye; var right = avatar.Eyes.RightEye;
                Vector3 center = (left.transform.position + right.transform.position) * .5f;
                Vector3 up = avatar.transform.up, forward = fullBody ? avatar.transform.forward : left.transform.forward;
                Log.Msg($"DrugBody rig: culled={culled} eyeForward={forward} avatarForward={avatar.transform.forward} left={left.transform.position} right={right.transform.position}");
                var target = fullBody ? avatar.transform.position + up * .95f : center - up * .12f;
                cameraGo = new GameObject("HU_BodyCamera"); var camera = cameraGo.AddComponent<Camera>(); camera.enabled = false;
                camera.transform.position = target + forward * (fullBody ? 4.1f : 1.15f);
                camera.transform.rotation = Quaternion.LookRotation(target - camera.transform.position, up);
                camera.fieldOfView = 35; camera.nearClipPlane = .03f; camera.farClipPlane = 5;
                camera.cullingMask = 1 << 20; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.13f, .15f, .18f);
                keyGo = new GameObject("HU_BodyKey"); var key = keyGo.AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.3f;
                key.transform.rotation = Quaternion.LookRotation(-forward - up * .5f); key.cullingMask = 1 << 20;
                fillGo = new GameObject("HU_BodyFill"); var fill = fillGo.AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = .45f;
                fill.transform.rotation = Quaternion.LookRotation(-forward + avatar.transform.right); fill.cullingMask = 1 << 20;
                rt = RenderTexture.GetTemporary(1000, 1000, 24); camera.targetTexture = rt; camera.Render();
                RenderTexture.active = rt; texture = new Texture2D(1000, 1000, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1000, 1000), 0, 0); texture.Apply();
                string dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "HylandUnderworld", "shots");
                Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, Path.GetFileName(name) + ".png"), ImageConversion.EncodeToPNG(texture));
                Log.Msg($"DrugBody shot {name}: eye weights={left._pupilRenderer.GetBlendShapeWeight(0):F1}/{right._pupilRenderer.GetBlendShapeWeight(0):F1} lids={left._eyelidRestingPosition} offset={left._currentPupilOffset}");
            }
            finally
            {
                RenderTexture.active = previous;
                foreach (var (go, layer) in layers) if (go != null) go.layer = layer;
                avatar.SetVisible(!culled);
                if (cameraGo != null) UnityEngine.Object.Destroy(cameraGo); if (keyGo != null) UnityEngine.Object.Destroy(keyGo); if (fillGo != null) UnityEngine.Object.Destroy(fillGo);
                if (rt != null) RenderTexture.ReleaseTemporary(rt); if (texture != null) UnityEngine.Object.Destroy(texture);
            }
        }
    }
}
