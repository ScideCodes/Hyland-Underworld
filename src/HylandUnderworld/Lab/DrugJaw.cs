using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Avatar = Il2CppScheduleOne.AvatarFramework.Avatar;

namespace HylandUnderworld
{
    /// <summary>Small additive jaw morphs on private copies of the game's skinned meshes; shared assets are never edited.</summary>
    internal static class DrugJaw
    {
        internal sealed class Morph
        {
            private readonly SkinnedMeshRenderer _renderer;
            private readonly Mesh _original, _copy;
            private readonly int _side, _clench;
            internal Morph(SkinnedMeshRenderer renderer, Mesh original, Mesh copy)
            { _renderer = renderer; _original = original; _copy = copy; _side = copy.GetBlendShapeIndex("HU_JawSide"); _clench = copy.GetBlendShapeIndex("HU_JawClench"); }
            internal void Apply(float side, float clench)
            {
                if (_renderer == null || _renderer.sharedMesh != _copy) return;
                _renderer.SetBlendShapeWeight(_side, side * 100f); _renderer.SetBlendShapeWeight(_clench, clench * 100f);
            }
            internal void Dispose()
            {
                if (_renderer != null && _renderer.sharedMesh == _copy) _renderer.sharedMesh = _original;
                if (_copy != null) UnityEngine.Object.Destroy(_copy);
            }
        }

        internal static void Build(Avatar avatar, List<Morph> result)
        {
            try
            {
                var left = avatar.Eyes?.LeftEye; var right = avatar.Eyes?.RightEye;
                if (left?._eyeballRenderer == null || right?._eyeballRenderer == null) return;
                Vector3 leftCenter = left._eyeballRenderer.bounds.center, rightCenter = right._eyeballRenderer.bounds.center;
                Vector3 center = (leftCenter + rightCenter) * .5f;
                float span = Vector3.Distance(leftCenter, rightCenter);
                if (span < .01f) return;
                Vector3 up = left.transform.up, across = (rightCenter - leftCenter).normalized, forward = left.transform.forward;
                foreach (var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r != avatar.Appearance?._faceMesh && !r.name.StartsWith("Body_", StringComparison.OrdinalIgnoreCase)) continue;
                    var original = r.sharedMesh; if (original == null) continue;
                    var verts = Positions(original); var weights = original.GetBoneWeightsImpl(); var binds = original.bindposes; var bones = r.bones;
                    Log.Msg($"DrugJaw source {r.name}: readable={original.isReadable}, vertices={verts.Length}, weights={weights.Length}, bones={bones.Length}");
                    if (weights.Length != verts.Length || binds.Length != bones.Length) continue;
                    var side = new Vector3[verts.Length]; var clench = new Vector3[verts.Length]; int moved = 0;
                    var skin = new Matrix4x4[bones.Length];
                    for (int i = 0; i < skin.Length; i++) skin[i] = bones[i] != null ? bones[i].localToWorldMatrix * binds[i] : r.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var b = weights[i]; var m = new Matrix4x4();
                        for (int k = 0; k < 4; k++) m.SetColumn(k, skin[b.boneIndex0].GetColumn(k) * b.weight0 + skin[b.boneIndex1].GetColumn(k) * b.weight1 + skin[b.boneIndex2].GetColumn(k) * b.weight2 + skin[b.boneIndex3].GetColumn(k) * b.weight3);
                        Vector3 relative = m.MultiplyPoint3x4(verts[i]) - center;
                        float down = -Vector3.Dot(relative, up) / span;
                        float x = Mathf.Abs(Vector3.Dot(relative, across)) / span;
                        float front = Vector3.Dot(relative, forward) / span;
                        float mask = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .65f, down)) * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.6f, 2.1f, down)))
                            * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, 1.3f, x))) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1f, -.3f, front));
                        if (mask < .001f) continue;
                        var inv = m.inverse;
                        side[i] = inv.MultiplyVector(across * (span * .025f * mask));
                        clench[i] = inv.MultiplyVector(up * (span * .012f * mask)); moved++;
                    }
                    if (moved == 0) continue;
                    var copy = UnityEngine.Object.Instantiate(original); copy.name = original.name + "_HU_Jaw";
                    var zero = new Vector3[verts.Length];
                    copy.AddBlendShapeFrame("HU_JawSide", 100f, side, zero, zero);
                    copy.AddBlendShapeFrame("HU_JawClench", 100f, clench, zero, zero);
                    r.sharedMesh = copy; result.Add(new Morph(r, original, copy));
                    Log.Msg($"DrugJaw: {r.name} {moved}/{verts.Length} lower-face vertices, eye span={span:F3}");
                }
            }
            catch (Exception e) { Log.Err("DrugJaw.Build", e); }
        }

        private static Vector3[] Positions(Mesh mesh)
        {
            if (mesh.isReadable) return mesh.vertices.ToArray();
            // Imported game meshes discard their CPU vertex copy. Read their unchanged GPU buffer once.
            if (mesh.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32)
                throw new InvalidOperationException("Unsupported face vertex format");
            int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
            var buffer = mesh.GetVertexBuffer(stream);
            try
            {
                var bytes = new Il2CppStructArray<byte>(buffer.count * buffer.stride);
                buffer.InternalGetData(new Il2CppSystem.Array(bytes.Pointer), 0, 0, bytes.Length, 1);
                var raw = bytes.ToArray(); var positions = new Vector3[mesh.vertexCount];
                for (int i = 0; i < positions.Length; i++)
                {
                    int at = i * buffer.stride + offset;
                    positions[i] = new Vector3(BitConverter.ToSingle(raw, at), BitConverter.ToSingle(raw, at + 4), BitConverter.ToSingle(raw, at + 8));
                }
                return positions;
            }
            finally { buffer.Dispose(); }
        }
    }
}
