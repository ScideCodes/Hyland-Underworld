using System.Linq;
using System;
using System.Collections.Generic;
using S1API.Console;

namespace HylandUnderworld
{
    public sealed class HuLabCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_lab";
        public override string CommandDescription => "Log Lab drugs/ingredients/machines/recipes.";
        public override string ExampleUsage => "hu_lab [unlock <drugId>]";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args != null && args.Count > 1 && args[0] == "unlock") LabContent.Unlock(args[1]);
                else if (args != null && args.Count > 1 && args[0] == "lock" && Net.IsHost) LabContent.Unlock(args[1],false);
                else if (args != null && args.Count > 1 && args[0] == "station") { StationRules.Debug(args[1]); return; }
                LabContent.Describe();
            }
            catch (Exception e) { Log.Err("hu_lab", e); }
        }
    }

    public sealed class HuGiveCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_give";
        public override string CommandDescription => "Give the player an item: hu_give <itemId> [qty]";
        public override string ExampleUsage => "hu_give hyland:safrole_oil 5";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count < 1) { Log.Msg("Usage: hu_give <itemId> [qty]"); return; }
                int q = 1; if (args.Count > 1) int.TryParse(args[1], out q);
                LabContent.Give(args[0], q);
            }
            catch (Exception e) { Log.Err("hu_give", e); }
        }
    }

    public sealed class HuPlugCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_plug";
        public override string CommandDescription => "Lab plugs: hu_plug list | hu_plug <mouse|dutch|sable> <item> [qty]";
        public override string ExampleUsage => "hu_plug dutch molly 3";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count < 1 || args[0] == "list") { Plugs.List(); return; }
                if (args.Count < 2) { Plugs.List(); return; }
                int q = 1; if (args.Count > 2) int.TryParse(args[2], out q);
                Plugs.Buy(args[0], args[1], q);
            }
            catch (Exception e) { Log.Err("hu_plug", e); }
        }
    }
}

namespace HylandUnderworld
{
    /// <summary>hu_icons id1 id2 ...: exports each item's game icon to shots/icons and logs its stored/equippable model parts (picking model donors).</summary>
    public sealed class HuIconsCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_icons";
        public override string CommandDescription => "Export game icons + log model parts for item ids.";
        public override string ExampleUsage => "hu_icons acid gasoline";
        public override void ExecuteCommand(List<string> args)
        {
            string dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "HylandUnderworld", "shots", "icons");
            System.IO.Directory.CreateDirectory(dir);
            if (args.Count > 0 && args[0] == "dump") { LabArt.DumpAll(); return; }
            var gen = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.DevUtilities.IconGenerator>();
            Log.Msg($"hu_icons: IconGenerator in scene = {gen != null}");
            foreach (var id in args)
            {
                try
                {
                    var def = Il2CppScheduleOne.Registry.GetItem(id);
                    if (def == null) { Log.Msg($"hu_icons {id}: not found"); continue; }
                    string fileName = id.Replace(':', '_').Replace('/', '_').Replace('\\', '_');
                    if (def.Icon != null) System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, fileName + ".png"), UnityEngine.ImageConversion.EncodeToPNG(LabArt.Readable(def.Icon)));
                    var sd = def.TryCast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
                    string Parts(UnityEngine.GameObject g)
                    {
                        if (g == null) return "-";
                        var sb = new System.Text.StringBuilder(g.name + "[");
                        foreach (var r in g.GetComponentsInChildren<UnityEngine.Renderer>(true))
                        { sb.Append(r.name).Append(':'); foreach (var m in r.sharedMaterials) sb.Append(m != null ? m.name : "null").Append(','); sb.Append(' '); }
                        return sb.Append(']').ToString();
                    }
                    Log.Msg($"hu_icons {id}: type={def.GetIl2CppType().Name} icon={(def.Icon != null)} stored={Parts(sd?.StoredItem?.gameObject)} equip={Parts(def.Equippable?.gameObject)}");
                    if (def.TryCast<Il2CppScheduleOne.Product.ProductDefinition>() != null)
                    {
                        var pim = Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.Product.ProductIconManager>.Instance;
                        var bagSp = pim != null ? pim.GetIcon(def.ID, "baggie", false) : null;
                        int opaque = 0;
                        if (bagSp != null)
                        {
                            var btex = LabArt.Readable(bagSp);
                            foreach (var px in btex.GetPixels()) if (px.a > 0.05f) opaque++;
                            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, fileName + "_baggie.png"), UnityEngine.ImageConversion.EncodeToPNG(btex));
                            UnityEngine.Object.Destroy(btex);
                        }
                        Log.Msg($"hu_icons {id} baggie: sprite={(bagSp != null)} opaquePx={opaque}");
                    }
                }
                catch (Exception e) { Log.Err("hu_icons " + id, e); }
            }
        }
    }
}

namespace HylandUnderworld
{
    /// <summary>hu_look cams | shelf | hold &lt;hotbarIndex&gt;: puts the Lab drugs where their models show (shelf, hand) and lists cameras.</summary>
    public sealed class HuLookCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_look";
        public override string CommandDescription => "Debug views: cams | shelf | hold <i> | use | fx <drug> [s] | consume | phone";
        public override string ExampleUsage => "hu_look shelf";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                string a = args.Count > 0 ? args[0] : "cams";
                if(a=="scene" && args.Count>1)
                {
                    string rootName=args[1]=="rave"?"HU_RaveRig":"HU_ShadowOfficer";
                    var subject=UnityEngine.GameObject.Find(rootName);
                    if(subject==null) { Log.Msg("hu_look scene subject absent: "+rootName); return; }
                    WorldShot(subject.transform,args.Count>2?args[2]:"scene_"+args[1],args[1]=="rave"?7f:4f); return;
                }
                if(a=="actor" && args.Count>1)
                {
                    var actor=Actors.Get(args[1]); var npc=actor?.gameObject.GetComponent<Il2CppScheduleOne.NPCs.NPC>();
                    if(npc?.Avatar==null) { Log.Msg("hu_look actor unavailable "+args[1]); return; }
                    Actors.RestoreLook(actor); // use the same appearance restoration as actual street placement
                    MelonLoader.MelonCoroutines.Start(ActorShot(npc,args.Count>2?args[2]:"full_actor_"+args[1]));
                    return;
                }
                if (a == "cams")
                {
                    foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Camera>())
                        Log.Msg($"cam '{c.name}' enabled={c.enabled} active={c.gameObject.activeInHierarchy} depth={c.depth} mask={c.cullingMask} target={(c.targetTexture != null ? c.targetTexture.name : "-")} parent={c.transform.parent?.name}");
                }
                else if (a == "shelf")
                {
                    var me = Il2CppScheduleOne.PlayerScripts.Player.Local.transform.position;
                    Il2CppScheduleOne.Storage.StorageEntity best = null; float bd = 99f;
                    foreach (var st in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Storage.StorageEntity>())
                    {
                        int free = 0; foreach (var s in st.ItemSlots) if (s.ItemInstance == null) free++;
                        float d = UnityEngine.Vector3.Distance(me, st.transform.position); if (free >= 4 && d < bd) { bd = d; best = st; }
                    }
                    if (best == null) { Log.Msg("hu_look shelf: no storage near"); return; }
                    var baggie = Il2CppScheduleOne.Registry.GetItem("baggie")?.TryCast<Il2CppScheduleOne.Product.Packaging.PackagingDefinition>();
                    var jar = Il2CppScheduleOne.Registry.GetItem("jar")?.TryCast<Il2CppScheduleOne.Product.Packaging.PackagingDefinition>();
                    var plan = new (string id, int q, Il2CppScheduleOne.Product.Packaging.PackagingDefinition pk)[]
                    { ("molly", 10, null), ("crack", 10, null), ("lean", 5, null), ("tar", 5, null), ("molly", 3, baggie), ("crack", 3, jar), ("dmt", 3, baggie), ("blotter", 5, null) };
                    int slot = 0, n = 0;
                    foreach (var (id, q, pk) in plan)
                    {
                        var def = Il2CppScheduleOne.Registry.GetItem($"hyland:products/{id}")?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>();
                        if (def == null) continue;
                        var inst = def.GetDefaultInstance(q).TryCast<Il2CppScheduleOne.Product.ProductItemInstance>();
                        if (pk != null) inst.SetPackaging(pk);
                        while (slot < best.ItemSlots.Count && best.ItemSlots[slot].ItemInstance != null) slot++;
                        if (slot >= best.ItemSlots.Count) break;
                        best.ItemSlots[slot].InsertItem(inst); n++;
                    }
                    Log.Msg($"hu_look shelf: '{best.StorageEntityName}' {bd:F1} m away, placed {n} stacks");
                    // face the shelf so the capture shows it
                    var p = Il2CppScheduleOne.PlayerScripts.Player.Local;
                    var dir = best.transform.position - p.transform.position; dir.y = 0;
                    if (dir.sqrMagnitude > 0.01f) p.transform.rotation = UnityEngine.Quaternion.LookRotation(dir);
                }
                else if (a == "phone")
                {
                    // the phone never rises into view in unfocused test runs: aim a temporary camera at it and render its layer only
                    var ph = Il2CppScheduleOne.UI.Phone.Phone.Instance; if (ph == null) return;
                    var screen = ph.transform.Find("phone/HomeScreen")?.TryCast<UnityEngine.RectTransform>();
                    if (screen == null) { Log.Msg("hu_look phone: HomeScreen not found"); return; }
                    UnityEngine.Canvas.ForceUpdateCanvases();
                    var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<UnityEngine.Vector3>(4);
                    screen.GetWorldCorners(corners);
                    var center = (corners[0] + corners[2]) * 0.5f;
                    float width = UnityEngine.Vector3.Distance(corners[1], corners[2]);
                    float height = UnityEngine.Vector3.Distance(corners[0], corners[1]);
                    if (width <= 0f || height <= 0f) { Log.Msg("hu_look phone: screen has no size"); return; }
                    var go = new UnityEngine.GameObject("HU_PhoneCam"); var cam = go.AddComponent<UnityEngine.Camera>(); cam.enabled = false;
                    bool landscape = ph.isHorizontal;
                    int imageW = landscape ? 1300 : 900, imageH = landscape ? 900 : 1300;
                    var fwd = screen.forward;
                    go.transform.position = center - fwd * UnityEngine.Mathf.Max(width, height); go.transform.rotation = UnityEngine.Quaternion.LookRotation(fwd, landscape ? screen.right : screen.up);
                    cam.orthographic = true; cam.aspect = (float)imageW / imageH;
                    cam.orthographicSize = UnityEngine.Mathf.Max((landscape ? width : height) * 0.5f, (landscape ? height : width) * 0.5f / cam.aspect) * 1.08f;
                    cam.nearClipPlane = 0.001f; cam.farClipPlane = UnityEngine.Mathf.Max(10f, height * 4f);
                    cam.cullingMask = (1 << ph.gameObject.layer) | (1 << screen.gameObject.layer);
                    cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.1f, 0.1f, 0.12f, 1f);
                    var rt = new UnityEngine.RenderTexture(imageW, imageH, 24);
                    var was = UnityEngine.RenderTexture.active;
                    UnityEngine.Texture2D tex = null;
                    try
                    {
                        cam.targetTexture = rt; cam.Render(); UnityEngine.RenderTexture.active = rt;
                        tex = new UnityEngine.Texture2D(imageW, imageH, UnityEngine.TextureFormat.RGB24, false);
                        tex.ReadPixels(new UnityEngine.Rect(0, 0, imageW, imageH), 0, 0); tex.Apply();
                        string name = args.Count > 1 ? args[1] : "phone";
                        string dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "HylandUnderworld", "shots");
                        System.IO.Directory.CreateDirectory(dir);
                        string path = System.IO.Path.Combine(dir, name + ".png");
                        System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
                        Log.Msg($"hu_look phone -> {path} (screen {width:F3}x{height:F3}, fit {cam.orthographicSize:F3})");
                    }
                    finally
                    {
                        UnityEngine.RenderTexture.active = was; cam.targetTexture = null;
                        rt.Release(); UnityEngine.Object.Destroy(rt);
                        if (tex != null) UnityEngine.Object.Destroy(tex);
                        UnityEngine.Object.Destroy(go);
                    }
                }
                else if (a == "consume")
                {
                    foreach (var id in new[] { "ogkush", "meth", "cocaine", "shroom", "hyland:products/molly", "hyland:products/crack" })
                    {
                        var def = Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>();
                        if (def == null) { Log.Msg($"consume {id}: no def"); continue; }
                        var ca = def.ConsumeAnimation;
                        Log.Msg($"consume {id}: anim={(ca != null ? ca.gameObject.name : "null")} desc='{ca?.ConsumeDescription}' prep={ca?.PrepareDuration} delay={ca?.EffectsApplyDelay} equip={def.Equippable?.gameObject.name} dur={def.PlayerEffectDuration}");
                        void Walk(UnityEngine.Transform t, int d)
                        {
                            if (d > 6) return;
                            var comps = string.Join(",", t.GetComponents<UnityEngine.Component>().Select(c => c.GetIl2CppType().Name).Where(n => n != "Transform"));
                            Log.Msg($"  {new string(' ', d * 2)}{t.name} [{comps}] active={t.gameObject.activeSelf}");
                            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), d + 1);
                        }
                        if (ca != null) Walk(ca.transform, 0);
                        if (def.Equippable != null && (ca == null || def.Equippable.gameObject != ca.gameObject)) Walk(def.Equippable.transform, 0);
                    }
                }
                else if (a == "weapons")
                {
                    // which NPC melee weapons exist and which Resources paths load (crew arming fell back to the baton)
                    foreach (var p in new[] { S1API.Entities.Equippables.EquippablePath.Baton, S1API.Entities.Equippables.EquippablePath.Hammer, S1API.Entities.Equippables.EquippablePath.Knife, S1API.Entities.Equippables.EquippablePath.Pipe })
                        Log.Msg($"weapon path '{p.ResourcePath}' loads={UnityEngine.Resources.Load(p.ResourcePath) != null}");
                    foreach (var w in UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.AvatarFramework.Equipping.AvatarEquippable>())
                        Log.Msg($"avatar equippable '{w.name}' type={w.GetIl2CppType().Name} assetPath='{w.AssetPath}' scene={w.gameObject.scene.IsValid()}");
                }
                else if (a == "fx")
                {
                    // hu_look fx <drug> [seconds] | fx off
                    if (args.Count < 2 || args[1] == "off") { DrugFx.Stop(); return; }
                    DrugFx.Start(args[1], args.Count > 2 ? float.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) : 60f);
                }
                else if (a == "use")
                {
                    // run the held product's or consumable's real consume routine (animation + effects), as the use key would
                    var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                    var pe = inv?.Equippable?.TryCast<Il2CppScheduleOne.Product.Product_Equippable>();
                    if (pe != null)
                    {
                        DrugConsume.CaptureNext = args.Contains("capture");
                        Log.Msg($"hu_look use: {inv.EquippedItem?.ID} quantity={inv.EquippedItem?.Quantity} anim={pe.consumeAnimation?.gameObject.name} '{pe.consumeAnimation?.ConsumeDescription}'");
                        pe.Consume();
                    }
                    else if (Consumables.TryUseEquipped(inv?.Equippable))
                    {
                        Log.Msg($"hu_look use: consumable {inv?.EquippedItem?.ID} quantity={inv?.EquippedItem?.Quantity}");
                    }
                    else Log.Msg("hu_look use: no product or consumable equipped");
                }
                else if (a == "status")
                {
                    DrugFx.Describe();
                    var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                    Log.Msg($"hu_look status: held={inv?.EquippedItem?.ID}, quantity={inv?.EquippedItem?.Quantity}");
                    if (inv?.EquipContainer != null)
                        foreach (var eq in inv.EquipContainer.GetComponentsInChildren<Il2CppScheduleOne.Product.Product_Equippable>(true))
                            Log.Msg($"hu_look rig: {eq.name} active={eq.gameObject.activeInHierarchy} current={eq == inv.Equippable} item={eq.itemInstance?.ID} parent={eq.transform.parent?.name}");
                }
                else if (a == "inventory")
                {
                    var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                    if (inv == null) return;
                    for (int i = 0; i < inv.hotbarSlots.Count; i++) Log.Msg($"Inventory slot {i + 1}: {inv.hotbarSlots[i].ItemInstance?.ID ?? "empty"} x{inv.hotbarSlots[i].Quantity}");
                }
                else if (a == "avatar")
                {
                    var av = Actors.Vince?.gameObject.GetComponent<Il2CppScheduleOne.NPCs.NPC>()?.Avatar;
                    if (av == null) { Log.Msg("avatar unavailable"); return; }
                    foreach (var mesh in av.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true))
                    {
                        var m = mesh.sharedMesh;
                        Log.Msg($"avatar mesh {mesh.name}: vertices={m?.vertexCount} bounds={m?.bounds} face={mesh == av.Appearance?._faceMesh}");
                        if (m != null) for (int j = 0; j < m.blendShapeCount; j++) Log.Msg($"avatar shape {mesh.name}: {j}={m.GetBlendShapeName(j)}");
                    }
                    foreach (var t in av.GetComponentsInChildren<UnityEngine.Transform>(true))
                        if (t.name.ToLowerInvariant().Contains("jaw") || t.name.ToLowerInvariant().Contains("mouth")) Log.Msg("avatar bone " + t.name);
                    Log.Msg($"avatar eyes: dilation={av.Eyes?.LeftEye?._defaultPupilDilation} lids={av.Eyes?.LeftEye?._defaultEyelidRestingPosition}");
                }
                else if (a == "testitem" && args.Count > 1)
                {
                    // Explicit disposable-save helper: replace slot 4 to inspect every model with the real equip path.
                    var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                    var def = Il2CppScheduleOne.Registry.GetItem("hyland:products/" + args[1])
                           ?? Il2CppScheduleOne.Registry.GetItem("hyland:" + args[1])
                           ?? Il2CppScheduleOne.Registry.GetItem(args[1]);
                    if (inv == null || def == null) { Log.Msg("hu_look testitem: unknown " + args[1]); return; }
                    inv.hotbarSlots[3].SetStoredItem(def.GetDefaultInstance(def.ID==BurnerPhone.ItemId?3:5), false);
                    Log.Msg("hu_look testitem: temporary slot 4 = " + def.ID);
                }
                else if (a == "hold")
                {
                    int i = args.Count > 1 ? int.Parse(args[1]) : 3;
                    var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                    if (inv == null || i < 0 || i >= inv.hotbarSlots.Count) { Log.Msg("hu_look hold: invalid hotbar slot"); return; }
                    inv.HotbarSlotSelected(inv.hotbarSlots[i]);
                    if (inv.EquippedItem != inv.hotbarSlots[i]?.ItemInstance)
                    {
                        // Unfocused test selection bypasses the normal hotbar event. Retire the previous
                        // viewmodel before the direct equip, otherwise a stock weapon remains in captures.
                        inv.equippedSlot?.Deselect();
                        inv.Equip(inv.hotbarSlots[i]);
                    }
                    Log.Msg($"hu_look hold: slot {i} = {inv.hotbarSlots[i]?.ItemInstance?.Name}");
                }
            }
            catch (Exception e) { Log.Err("hu_look", e); }
        }
        private static System.Collections.IEnumerator ActorShot(Il2CppScheduleOne.NPCs.NPC npc, string name)
        {
            bool active=npc.gameObject.activeSelf, culled=npc.Avatar.IsCulled;
            var animation=npc.Avatar.Animation;
            var animator=animation?._animator;
            var culling=animator!=null?animator.cullingMode:UnityEngine.AnimatorCullingMode.AlwaysAnimate;
            bool animationEnabled=animation!=null && animation.animationEnabled;
            try
            {
                npc.gameObject.SetActive(true); npc.Avatar.SetVisible(true);
                animation?.SetAnimationEnabled(true);
                if(animator!=null) animator.cullingMode=UnityEngine.AnimatorCullingMode.AlwaysAnimate;
                // Parked native avatars need animation frames before their skinned bones are current.
                yield return new UnityEngine.WaitForSeconds(.3f);
                // The holding area has no floor; render an idle diagnostic pose rather than the fall loop.
                if(animation!=null && animator!=null)
                {
                    animation.SetGrounded(true); animation.SetTimeAirborne(0f); animation.SetMotion(UnityEngine.Vector3.zero,false);
                    animator.enabled=true; animator.Update(.5f);
                }
                HuBodyCommand.Shot(npc.Avatar,name,true);
            }
            finally
            {
                if(animator!=null) animator.cullingMode=culling;
                animation?.SetAnimationEnabled(animationEnabled);
                if(npc!=null) { npc.Avatar.SetVisible(!culled); npc.gameObject.SetActive(active); }
            }
        }
        private static void WorldShot(UnityEngine.Transform subject,string name,float distance)
        {
            var go=new UnityEngine.GameObject("HU_AuditSceneCamera"); var camera=go.AddComponent<UnityEngine.Camera>(); camera.enabled=false;
            if(UnityEngine.Camera.main!=null) camera.CopyFrom(UnityEngine.Camera.main);
            camera.enabled=false; camera.fieldOfView=55f; camera.nearClipPlane=.05f; camera.farClipPlane=250f;
            camera.transform.position=subject.position+subject.forward*(-distance)+UnityEngine.Vector3.up*2.2f;
            camera.transform.rotation=UnityEngine.Quaternion.LookRotation(subject.position+UnityEngine.Vector3.up-camera.transform.position);
            var target=new UnityEngine.RenderTexture(1600,900,24); var previous=UnityEngine.RenderTexture.active; UnityEngine.Texture2D texture=null;
            try
            {
                camera.targetTexture=target; camera.Render(); UnityEngine.RenderTexture.active=target;
                texture=new UnityEngine.Texture2D(1600,900,UnityEngine.TextureFormat.RGB24,false); texture.ReadPixels(new UnityEngine.Rect(0,0,1600,900),0,0); texture.Apply();
                string path=System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"HylandUnderworld","shots",System.IO.Path.GetFileName(name)+".png");
                System.IO.File.WriteAllBytes(path,UnityEngine.ImageConversion.EncodeToPNG(texture)); Log.Msg("hu_look scene -> "+path);
            }
            finally { UnityEngine.RenderTexture.active=previous; camera.targetTexture=null; target.Release(); UnityEngine.Object.Destroy(target); if(texture!=null) UnityEngine.Object.Destroy(texture); UnityEngine.Object.Destroy(go); }
        }
    }
}
