using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Dark copies of the heroes' own weapons: the very mesh cut out of the owner's model, at the size it has on the owner.
    /// A model that is not listed (bare hands, masters, new heroes) gives no copy, and Lancelot keeps his own black sword.
    /// </summary>
    static class LancelotTrophies
    {
        const float Darkness = 0.38f;

        internal sealed class Copy
        {
            public PropShape Shape;
            public LancelotHeld.Hold Hold;
            /// <summary>Turns like a propeller in flight; blades fly point first.</summary>
            public bool Tumbles;
        }

        /// <summary>Where the weapon is in a model, and how it is held.</summary>
        sealed class Source
        {
            /// <summary>Renderers of the weapon.</summary>
            public string[] Parts;
            /// <summary>Only the triangles of this bone (a blade without its scabbard); null takes everything.</summary>
            public string Bone;
            /// <summary>The hand's place, as a share of the length from the near end.</summary>
            public float Grip;
            public bool Gun, Tumbles;
        }

        // By the name of the model, because some heroes change it during a match.
        static readonly Dictionary<string, Source> sources = new Dictionary<string, Source>
        {
            ["htyh2222"] = new Source { Parts = new[] { "Geoset_3" }, Grip = 0.12f },
            ["HeroGmZenitsu"] = new Source { Parts = new[] { "Geoset_3" }, Bone = "YDFBone003_dao130", Grip = 0.12f },
            ["okada"] = new Source { Parts = new[] { "Okada_Body" }, Bone = "sword_r", Grip = 0.12f },
            ["toono_shiki2"] = new Source { Parts = new[] { "Geoset_1" }, Bone = "bone62", Grip = 0.25f },
            ["tohno_saju"] = new Source { Parts = new[] { "Geoset_2" }, Bone = "Bone016", Grip = 0.25f },
            ["valencina"] = new Source { Parts = new[] { "Mesh_Sword_2" }, Grip = 0.12f },
            ["lei_heng"] = new Source { Parts = new[] { "Gunblade" }, Grip = 0.12f },
            ["vespa"] = new Source { Parts = new[] { "Mesh_harpoon" }, Grip = 0.35f },
            ["metal_bat"] = new Source { Parts = new[] { "mesh_bat" }, Grip = 0.1f, Tumbles = true },
            ["Billy_model"] = new Source { Parts = new[] { "gun", "cylinder", "cylinder_opener", "hammer", "trigger" }, Gun = true, Tumbles = true },
            ["hei"] = new Source { Parts = new[] { "Geoset_1" }, Grip = 0.2f },
        };

        static readonly Dictionary<GameObject, Copy> copies = new Dictionary<GameObject, Copy>();
        static readonly Dictionary<Material, Material> darkened = new Dictionary<Material, Material>();

        internal static void DisposeSharedAssets()
        {
            foreach (var copy in copies.Values) if (copy != null) ViewRuntimeUtils.DestroySafe(copy.Shape.Mesh);
            foreach (var material in darkened.Values) ViewRuntimeUtils.DestroySafe(material);
            copies.Clear();
            darkened.Clear();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif

        /// <summary>The copy of the weapon of this model, or null when it has none.</summary>
        public static Copy Of(GameObject model)
        {
            if (model == null) return null;
            if (copies.TryGetValue(model, out var known) && (known == null || known.Shape.IsValid)) return known;
            return copies[model] = sources.TryGetValue(model.name, out var source) ? Cut(model, source) : null;
        }

        static Copy Cut(GameObject model, Source source)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var parts = new List<List<int>>();
            var materials = new List<Material>();
            var root = Vector3.zero;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (Array.IndexOf(source.Parts, skin.name) < 0 || mesh == null || !mesh.isReadable) continue;
                var bones = skin.bones;
                var bind = mesh.bindposes;
                var toModel = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) toModel[i] = bones[i] != null ? bones[i].localToWorldMatrix * bind[i] : Matrix4x4.identity;
                Vector3[] from = mesh.vertices, fromNormals = mesh.normals;
                var fromUvs = mesh.uv;
                var weights = mesh.boneWeights;
                var used = skin.sharedMaterials;
                var remap = new Dictionary<int, int>();
                for (int s = 0; s < mesh.subMeshCount && s < used.Length; s++)
                {
                    var triangles = new List<int>();
                    var all = mesh.GetTriangles(s);
                    for (int i = 0; i < all.Length; i += 3)
                    {
                        if (source.Bone != null && bones[weights[all[i]].boneIndex0]?.name != source.Bone) continue;
                        for (int k = 0; k < 3; k++) triangles.Add(Take(all[i + k]));
                    }
                    if (triangles.Count == 0) continue;
                    parts.Add(triangles);
                    materials.Add(Darkened(used[s]));
                }

                int Take(int index)
                {
                    if (remap.TryGetValue(index, out int at)) return at;
                    var w = weights[index];
                    var point = Vector3.zero;
                    var normal = Vector3.zero;
                    Add(w.boneIndex0, w.weight0);
                    Add(w.boneIndex1, w.weight1);
                    Add(w.boneIndex2, w.weight2);
                    Add(w.boneIndex3, w.weight3);
                    if (vertices.Count == 0) root = bones[w.boneIndex0].position;
                    remap[index] = at = vertices.Count;
                    vertices.Add(point);
                    normals.Add(normal.normalized);
                    uvs.Add(index < fromUvs.Length ? fromUvs[index] : default);
                    return at;

                    void Add(int bone, float weight)
                    {
                        if (weight <= 0f) return;
                        point += toModel[bone].MultiplyPoint3x4(from[index]) * weight;
                        if (index < fromNormals.Length) normal += toModel[bone].MultiplyVector(fromNormals[index]) * weight;
                    }
                }
            }
            if (vertices.Count < 3) return null;

            var result = new Mesh { name = model.name + "_Trophy", hideFlags = HideFlags.HideAndDontSave };
            if (vertices.Count > 65000) result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var box = new Bounds(vertices[0], Vector3.zero);
            foreach (var v in vertices) box.Encapsulate(v);
            var center = box.center;
            for (int i = 0; i < vertices.Count; i++) vertices[i] -= center;
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetUVs(0, uvs);
            result.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) result.SetTriangles(parts[i], i);
            result.RecalculateBounds();
            result.RecalculateTangents();
            return new Copy
            {
                Shape = new PropShape(result, materials.ToArray(), null),
                Hold = source.Gun ? HoldGun(vertices, root - center) : HoldBlade(vertices, result.triangles, root - center, source),
                Tumbles = source.Tumbles,
            };
        }

        /// <summary>The same material with everything stolen turned dark; one copy for all who use it.</summary>
        internal static Material Darkened(Material source)
        {
            if (source == null) return null;
            if (darkened.TryGetValue(source, out var dark) && dark != null) return dark;
            darkened[source] = dark = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            foreach (var name in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                if (dark.HasProperty(name))
                {
                    var c = dark.GetColor(name);
                    dark.SetColor(name, new Color(c.r * Darkness, c.g * Darkness * 0.8f, c.b * Darkness * 0.8f, c.a));
                }
            return dark;
        }

        // ------------------------------------------------------------------ how to hold it

        /// <summary>The line along the weapon, away from <paramref name="root"/>, and the limits of the mesh on it.</summary>
        static Vector3 Length(List<Vector3> vertices, Vector3 root, out float low, out float high)
        {
            var middle = Vector3.zero;
            foreach (var v in vertices) middle += v;
            middle /= vertices.Count;
            Vector3 one = Farthest(middle), axis = (Farthest(one) - one).normalized;
            for (int step = 0; step < 12; step++)
            {
                var next = Vector3.zero;
                foreach (var v in vertices) next += (v - middle) * Vector3.Dot(v - middle, axis);
                axis = next.normalized;
            }
            Limits(vertices, axis, out low, out high);
            if (Vector3.Dot(root, axis) - low > high - Vector3.Dot(root, axis))
            {
                axis = -axis;
                (low, high) = (-high, -low);
            }
            return axis;

            Vector3 Farthest(Vector3 from)
            {
                var best = from;
                foreach (var v in vertices)
                    if ((v - from).sqrMagnitude > (best - from).sqrMagnitude) best = v;
                return best;
            }
        }

        static void Limits(List<Vector3> vertices, Vector3 axis, out float low, out float high)
        {
            low = float.PositiveInfinity;
            high = float.NegativeInfinity;
            foreach (var v in vertices)
            {
                float d = Vector3.Dot(v, axis);
                low = Mathf.Min(low, d);
                high = Mathf.Max(high, d);
            }
        }

        static LancelotHeld.Hold HoldBlade(List<Vector3> vertices, int[] triangles, Vector3 root, Source source)
        {
            var along = Length(vertices, root, out float low, out float high);
            float length = high - low;
            // A curved blade cuts with its outer side; a straight one is turned by its widest side.
            var bow = At(0.55f) - Vector3.Lerp(At(0.2f), At(0.9f), 0.5f);
            bow -= along * Vector3.Dot(bow, along);
            var edge = bow.magnitude > length * 0.012f ? bow.normalized : Widest();
            return Hold(vertices, At(source.Grip), along, edge, low, high);

            Vector3 At(float share) => LancelotHeld.Section(vertices, triangles, along, low + length * share);

            Vector3 Widest()
            {
                var side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.8f ? Vector3.up : Vector3.right).normalized;
                var best = side;
                float width = 0f;
                for (int i = 0; i < 18; i++)
                {
                    var turned = Quaternion.AngleAxis(i * 10f, along) * side;
                    Limits(vertices, turned, out float from, out float to);
                    if (to - from <= width) continue;
                    width = to - from;
                    best = turned;
                }
                return best;
            }
        }

        // The butt lies in the fist like a hilt and the barrel looks away from the forearm.
        static LancelotHeld.Hold HoldGun(List<Vector3> vertices, Vector3 root)
        {
            var barrel = Length(vertices, root, out float low, out float high);
            Vector3 near = Vector3.zero, far = Vector3.zero;
            int nears = 0, fars = 0;
            foreach (var v in vertices)
            {
                float share = (Vector3.Dot(v, barrel) - low) / (high - low);
                if (share < 0.25f) { near += v; nears++; }
                else if (share > 0.7f) { far += v; fars++; }
            }
            var down = near / Mathf.Max(1, nears) - far / Mathf.Max(1, fars);
            down = (down - barrel * Vector3.Dot(down, barrel)).normalized;
            Limits(vertices, down, out _, out float bottom);
            var butt = Vector3.zero;
            int count = 0;
            foreach (var v in vertices)
                if (Vector3.Dot(v, down) > bottom * 0.45f) { butt += v; count++; }
            Limits(vertices, -down, out low, out high);
            return Hold(vertices, butt / Mathf.Max(1, count), -down, barrel, low, high);
        }

        static LancelotHeld.Hold Hold(List<Vector3> vertices, Vector3 grip, Vector3 along, Vector3 edge, float low, float high)
        {
            float place = Vector3.Dot(grip, along);
            Limits(vertices, edge, out float back, out float front);
            return new LancelotHeld.Hold
            {
                Grip = grip,
                ToHand = LancelotHeld.Frame(along, edge),
                Fore = Mathf.Max(0.05f, high - place),
                Aft = Mathf.Max(0.02f, place - low),
                Clearance = 0.03f,
                Radius = (front - back) * 0.5f,
            };
        }
    }
}
