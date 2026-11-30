using System;
using System.Collections.Generic;
using System.Linq;
using Fbt.Vfx;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    public sealed partial class UnityParticleModel
    {
        ParticleModelGeometry geometry;
        string[] bonePaths;
        float boneUnitScale;
        public ParticleModelGeometry Geometry => geometry ?? (geometry = BuildGeometry());

        ParticleModelGeometry BuildGeometry()
        {
            var data = new ParticleModelGeometry();
            var metadata = Prefab.GetComponent<ParticleModelHitboxes>();
            boneUnitScale = metadata != null && metadata.BoneUnitScale > 0f ? metadata.BoneUnitScale : WorldScale.MetersPerUnit;
            var all = Prefab.GetComponentsInChildren<Transform>(true);
            var skin = Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var wanted = new HashSet<Transform>();
            foreach (var renderer in skin)
                foreach (var bone in renderer.bones)
                    for (var t = bone; t != null && t != Prefab.transform; t = t.parent) wanted.Add(t);
            if (metadata != null)
                foreach (var box in metadata.Boxes)
                {
                    var bone = all.FirstOrDefault(t => t.name == box.Bone);
                    if (bone == null) bone = all.FirstOrDefault(t => SourceBoneName(t.name) == box.Bone);
                    if (bone != null) wanted.Add(bone);
                }
            var bones = all.Where(wanted.Contains).ToArray();
            bonePaths = bones.Select(b => RelativePath(b, Prefab.transform)).ToArray();
            data.BindPose = new Num.Matrix4x4[bones.Length];
            GetPose(Prefab.transform, bones, data.BindPose);
            if (metadata != null)
                foreach (var set in metadata.Boxes.GroupBy(b => b.Set))
                    data.HitboxSets[set.Key] = set.Select(box => new ModelHitbox(
                        Array.FindIndex(bones, t => t.name == box.Bone || SourceBoneName(t.name) == box.Bone),
                        new Num.Vector3(box.Min.x,box.Min.y,box.Min.z), new Num.Vector3(box.Max.x,box.Max.y,box.Max.z))).ToArray();
            var meshes = new List<ParticleMesh>();
            foreach (var renderer in skin)
                if (renderer.sharedMesh != null) meshes.Add(ReadMesh(renderer.sharedMesh, renderer.transform, renderer, bones));
            foreach (var filter in Prefab.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null) meshes.Add(ReadMesh(filter.sharedMesh, filter.transform, null, bones));
            data.Meshes = meshes.ToArray();
            bool first = true;
            foreach (var mesh in meshes)
                foreach (var p in mesh.Positions)
                    if (first) { data.BoundsMin = data.BoundsMax = p; first = false; }
                    else { data.BoundsMin = Num.Vector3.Min(data.BoundsMin, p); data.BoundsMax = Num.Vector3.Max(data.BoundsMax, p); }
            return data;
        }

        ParticleMesh ReadMesh(Mesh mesh, Transform at, SkinnedMeshRenderer skin, Transform[] bones)
        {
            var transform = Prefab.transform.worldToLocalMatrix * at.localToWorldMatrix;
            var data = new ParticleMesh { Positions = mesh.vertices.Select(p => ToSourceLocal(transform.MultiplyPoint3x4(p))).ToArray(), Triangles = mesh.triangles };
            // Source conversion reflects an axis; an already mirrored renderer cancels that reflection.
            if (transform.determinant >= 0f)
                for (int i = 0; i + 2 < data.Triangles.Length; i += 3)
                    (data.Triangles[i + 1], data.Triangles[i + 2]) = (data.Triangles[i + 2], data.Triangles[i + 1]);
            if (skin == null) return data;
            var weights = mesh.boneWeights; var localBones = skin.bones; var bind = mesh.bindposes;
            data.Bones = new ulong[data.Positions.Length]; data.Weights = new Num.Vector4[data.Positions.Length];
            data.InverseBindPose = Enumerable.Repeat(Num.Matrix4x4.Identity, bones.Length).ToArray();
            var remap = localBones.Select(b => Array.IndexOf(bones, b)).ToArray();
            for (int i = 0; i < remap.Length && i < bind.Length; i++)
                if (remap[i] >= 0) data.InverseBindPose[remap[i]] = RootToBone(bind[i] * transform.inverse);
            for (int i = 0; i < data.Bones.Length; i++)
            {
                data.Bones[i] = ulong.MaxValue;
                if (i >= weights.Length) continue;
                var w = weights[i]; data.Weights[i] = new Num.Vector4(w.weight0,w.weight1,w.weight2,w.weight3);
                int Map(int index, float weight) => weight > 0f && (uint)index < remap.Length && remap[index] >= 0 ? remap[index] : PackedBones.None;
                data.Bones[i] = PackedBones.Pack(Map(w.boneIndex0,w.weight0),0) | PackedBones.Pack(Map(w.boneIndex1,w.weight1),1)
                    | PackedBones.Pack(Map(w.boneIndex2,w.weight2),2) | PackedBones.Pack(Map(w.boneIndex3,w.weight3),3);
            }
            return data;
        }

        internal Transform[] FindBones(Transform root)
        {
            _ = Geometry;
            return bonePaths.Select(p => p.Length == 0 ? root : root.Find(p)).ToArray();
        }
        internal void GetPose(Transform root, Transform[] bones, Num.Matrix4x4[] into)
        {
            var inverse = root.worldToLocalMatrix;
            for (int i = 0; i < into.Length; i++)
                into[i] = i < bones.Length && bones[i] != null ? BoneToRoot(inverse * bones[i].localToWorldMatrix)
                    : geometry != null && i < geometry.BindPose.Length ? geometry.BindPose[i] : Num.Matrix4x4.Identity;
        }
        Num.Matrix4x4 BoneToRoot(Matrix4x4 m)
        {
            // FBX bone coordinates reflect Source X; root/model coordinates use (-Y, Z, X).
            float invMeters = 1f / WorldScale.MetersPerUnit;
            float boneScale = boneUnitScale * invMeters;
            return new Num.Matrix4x4(
                -m.m20 * boneScale,  m.m00 * boneScale, -m.m10 * boneScale, 0f,
                 m.m21 * boneScale, -m.m01 * boneScale,  m.m11 * boneScale, 0f,
                 m.m22 * boneScale, -m.m02 * boneScale,  m.m12 * boneScale, 0f,
                 m.m23 * invMeters, -m.m03 * invMeters,  m.m13 * invMeters, 1f);
        }
        Num.Matrix4x4 RootToBone(Matrix4x4 m)
        {
            Num.Vector3 Bone(Vector3 v) => new Num.Vector3(-v.x,v.y,v.z) / boneUnitScale;
            return Matrix(Bone(m.MultiplyVector(Vector3.forward * WorldScale.MetersPerUnit)),
                Bone(m.MultiplyVector(Vector3.left * WorldScale.MetersPerUnit)),
                Bone(m.MultiplyVector(Vector3.up * WorldScale.MetersPerUnit)), Bone(m.MultiplyPoint3x4(Vector3.zero)));
        }
        internal static Num.Matrix4x4 SourceTransform(Transform root)
        {
            var m = root.localToWorldMatrix;
            float invMeters = 1f / WorldScale.MetersPerUnit;
            return new Num.Matrix4x4(
                 m.m02,  m.m22,  m.m12, 0f,
                -m.m00, -m.m20, -m.m10, 0f,
                 m.m01,  m.m21,  m.m11, 0f,
                 m.m03 * invMeters, m.m23 * invMeters, m.m13 * invMeters, 1f);
        }
        static Num.Matrix4x4 Matrix(Num.Vector3 f, Num.Vector3 l, Num.Vector3 u, Num.Vector3 p) =>
            new Num.Matrix4x4(f.X,f.Y,f.Z,0, l.X,l.Y,l.Z,0, u.X,u.Y,u.Z,0, p.X,p.Y,p.Z,1);
        static string RelativePath(Transform bone, Transform root)
        {
            var parts = new List<string>();
            for (var t = bone; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse(); return string.Join("/", parts);
        }
        static string SourceBoneName(string name) => new string(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
    }
}
