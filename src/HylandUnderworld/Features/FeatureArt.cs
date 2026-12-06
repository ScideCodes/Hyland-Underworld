using System;
using System.Linq;
using UnityEngine;
using Il2CppScheduleOne.AvatarFramework;

namespace HylandUnderworld
{
    /// <summary>Visual-only copies of stock game geometry. No NPC AI, colliders, or network behaviours are cloned.</summary>
    internal static class FeatureArt
    {
        internal static GameObject Prop(string kind)
        {
            Transform donorRoot=null;
            if(kind=="speaker") donorRoot=Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.ItemFramework.BuildableItemDefinition>().FirstOrDefault(d=>d.ID=="jukebox" && d.BuiltItem!=null)?.BuiltItem?.transform;
            if(donorRoot==null) donorRoot=Resources.FindObjectsOfTypeAll<MeshFilter>().FirstOrDefault(m=>m.sharedMesh!=null && m.GetComponent<MeshRenderer>()!=null && (m.name+" "+m.sharedMesh.name).Contains(kind=="crate"?"box":"speaker",StringComparison.OrdinalIgnoreCase) && !m.name.StartsWith("HU_"))?.transform;
            if(donorRoot==null) { Log.Warn("FeatureArt: stock "+kind+" mesh unavailable"); return null; }
            var wrapper=new GameObject("HU_"+kind);
            var body=new GameObject("HU_StockVisual"); body.transform.SetParent(wrapper.transform,false);
            bool initialized=false; int count=0;
            foreach(var donor in donorRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=donor.GetComponent<MeshRenderer>(); if(donor.sharedMesh==null || renderer==null) continue;
                var go=new GameObject("HU_"+donor.name); go.transform.SetParent(body.transform,false);
                go.transform.localPosition=donorRoot.InverseTransformPoint(donor.transform.position);
                go.transform.localRotation=Quaternion.Inverse(donorRoot.rotation)*donor.transform.rotation;
                var scale=donor.transform.lossyScale; var rootScale=donorRoot.lossyScale;
                go.transform.localScale=new Vector3(scale.x/rootScale.x,scale.y/rootScale.y,scale.z/rootScale.z);
                go.AddComponent<MeshFilter>().sharedMesh=donor.sharedMesh;
                var copy=go.AddComponent<MeshRenderer>(); copy.sharedMaterials=renderer.sharedMaterials;
                CopyProperties(renderer,copy);
                initialized=true;
                count++;
            }
            if(!initialized) { UnityEngine.Object.Destroy(wrapper); return null; }
            Fit(body.transform, kind=="crate"?.55f:1.4f);
            Log.Msg($"FeatureArt: {kind} uses {count} stock meshes from {donorRoot.name}");
            return wrapper;
        }

        internal static GameObject Figure(Il2CppScheduleOne.AvatarFramework.Avatar avatar, bool shadow, Color? crowdTint = null)
        {
            if (avatar == null) return null;
            var root = new GameObject(crowdTint.HasValue ? "HU_RaveGuest" : shadow ? "HU_ShadowOfficer" : "HU_RaveGuest");
            var body = new GameObject("HU_AvatarVisual"); body.transform.SetParent(root.transform, false);
            bool wasCulled = avatar.IsCulled;
            try
            {
                avatar.SetVisible(true);
                int count = 0;
                foreach (var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.sharedMesh == null || !r.enabled || !ActiveWithin(r.transform,avatar.transform) || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly || r.name.Contains("shadow", StringComparison.OrdinalIgnoreCase) || (avatar._impostor!=null && r.transform.IsChildOf(avatar._impostor.transform))) continue;
                    var mesh = new Mesh { name = "HU_Frozen_" + r.sharedMesh.name };
                    r.BakeMesh(mesh);
                    var go = new GameObject(r.name); go.transform.SetParent(body.transform, false);
                    go.transform.localPosition = avatar.transform.InverseTransformPoint(r.transform.position);
                    go.transform.localRotation = Quaternion.Inverse(avatar.transform.rotation) * r.transform.rotation;
                    var a = avatar.transform.lossyScale; var b = r.transform.lossyScale;
                    go.transform.localScale = new Vector3(b.x/a.x,b.y/a.y,b.z/a.z);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = r.sharedMaterials;
                    if(!shadow) CopyProperties(r,renderer);
                    count++;
                }
                foreach (var f in avatar.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer=f.GetComponent<MeshRenderer>();
                    if(f.sharedMesh==null || renderer==null || !renderer.enabled || !ActiveWithin(f.transform,avatar.transform) || (avatar._impostor!=null && f.transform.IsChildOf(avatar._impostor.transform))) continue;
                    CopyRigid(f, avatar.transform, body.transform,!shadow); count++;
                }
                if (count == 0) { UnityEngine.Object.Destroy(root); return null; }
                if(shadow) foreach(var renderer in body.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.sharedMaterials=renderer.sharedMaterials.ToArray().Select(m=>
                    {
                        if(m==null) return m;
                        var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                        var copy=shader!=null?new Material(shader):new Material(m); copy.name="HU_ShadowMat";
                        for(int i=0;i<copy.shader.GetPropertyCount();i++)
                            if(copy.shader.GetPropertyType(i)==UnityEngine.Rendering.ShaderPropertyType.Color) copy.SetColor(copy.shader.GetPropertyName(i),crowdTint ?? new Color(.025f,.035f,.055f,1f));
                        return copy;
                    }).ToArray();
                var poseBounds=LocalBounds(root.transform,body.transform);
                if(poseBounds.size.y < .75f*Mathf.Max(poseBounds.size.x,poseBounds.size.z))
                {
                    Log.Msg("FeatureArt: skipped horizontal/invalid avatar pose"); Destroy(root); return null;
                }
                Fit(body.transform, 1.8f);
                Log.Msg($"FeatureArt: {(crowdTint.HasValue ? "rave silhouette" : shadow ? "shadow officer" : "rave guest")} uses {count} baked stock avatar meshes");
                return root;
            }
            finally { avatar.SetVisible(!wasCulled); }
        }
        internal static GameObject Phone()
        {
            var phone=Il2CppScheduleOne.UI.Phone.Phone.Instance?.transform.Find("phone");
            if(phone==null) return null;
            var root=new GameObject("HU_burner_phone"); var body=new GameObject("HU_PhoneVisual"); body.transform.SetParent(root.transform,false);
            int count=0;
            foreach(var filter in phone.GetComponentsInChildren<MeshFilter>(true))
            {
                if(filter.sharedMesh==null || filter.GetComponent<MeshRenderer>()==null) continue;
                CopyRigid(filter,phone,body.transform); count++;
            }
            if(count==0) { UnityEngine.Object.Destroy(root); return null; }
            Fit(body.transform,.16f); Log.Msg("FeatureArt: burner uses native phone meshes="+count); return root;
        }
        private static void CopyRigid(MeshFilter source, Transform space, Transform parent,bool properties=true)
        {
            var go=new GameObject(source.name); go.transform.SetParent(parent,false);
            go.transform.localPosition=space.InverseTransformPoint(source.transform.position);
            go.transform.localRotation=Quaternion.Inverse(space.rotation)*source.transform.rotation;
            var s=source.transform.lossyScale; var p=space.lossyScale;
            go.transform.localScale=new Vector3(s.x/p.x,s.y/p.y,s.z/p.z);
            go.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var renderer=go.AddComponent<MeshRenderer>(); var donor=source.GetComponent<MeshRenderer>();
            renderer.sharedMaterials=donor.sharedMaterials;
            if(properties) CopyProperties(donor,renderer);
        }
        private static void CopyProperties(Renderer source,Renderer target)
        {
            // Native avatars supply their composed skin/clothing textures through property blocks.
            var block=new MaterialPropertyBlock(); source.GetPropertyBlock(block); target.SetPropertyBlock(block);
            for(int i=0;i<source.sharedMaterials.Length;i++) { source.GetPropertyBlock(block,i); target.SetPropertyBlock(block,i); }
        }
        private static bool ActiveWithin(Transform child,Transform root)
        {
            // NPC roots can be parked/inactive while their prepared avatar visuals are valid.
            for(var current=child;current!=null && current!=root;current=current.parent)
                if(!current.gameObject.activeSelf) return false;
            return true;
        }
        // Mesh bounds are current even before the next renderer update.
        internal static Bounds LocalBounds(Transform space, Transform visual)
        {
            var bounds = new Bounds(); bool any = false;
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var b = filter.sharedMesh.bounds; var matrix = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i=0; i<8; i++)
                {
                    var point = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    if (!any) { bounds = new Bounds(point, Vector3.zero); any=true; } else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }
        private static void Fit(Transform body, float height)
        {
            var bounds=LocalBounds(body.parent,body);
            float scale=height/Mathf.Max(.001f,bounds.size.y);
            body.localScale=Vector3.one*scale;
            body.localPosition=-bounds.center*scale+Vector3.up*height*.5f;
        }
        internal static void Destroy(GameObject root)
        {
            if (root == null) return;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.sharedMesh.name.StartsWith("HU_Frozen_")) UnityEngine.Object.Destroy(f.sharedMesh);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m.name == "HU_ShadowMat") UnityEngine.Object.Destroy(m);
            UnityEngine.Object.Destroy(root);
        }
    }
}


