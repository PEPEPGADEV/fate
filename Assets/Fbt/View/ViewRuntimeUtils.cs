using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Shared View-layer runtime utilities: Play/Edit-safe object disposal, easing/math micro-helpers,
    /// shader lookup fallbacks, and cached procedural primitive meshes with automatic domain-reload disposal.
    /// </summary>
    internal static class ViewRuntimeUtils
    {
        static Mesh sharedQuadXY;
        static Mesh sharedQuadXZ;
        static bool reloadHooked;

        public static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public static void DestroySafe<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null) return;
            DestroySafe(obj);
            obj = null;
        }

        public static float SmoothStep01(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }

        public static float SmoothRange01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) <= 1e-6f) return x >= edge1 ? 1f : 0f;
            return SmoothStep01((x - edge0) / denom);
        }

        public static float EaseOutQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        public static float Frac(float x) => x - Mathf.Floor(x);

        public static Shader ResolveShader(string refMaterialResourcePath, string shaderName, string fallbackShaderName = "Universal Render Pipeline/Unlit")
        {
            if (!string.IsNullOrEmpty(refMaterialResourcePath))
            {
                var refMat = Resources.Load<Material>(refMaterialResourcePath);
                if (refMat != null && refMat.shader != null)
                    return refMat.shader;
                var refShader = Resources.Load<Shader>(refMaterialResourcePath);
                if (refShader != null)
                    return refShader;
            }
            if (!string.IsNullOrEmpty(shaderName))
            {
                var found = Shader.Find(shaderName);
                if (found != null) return found;
            }
            return !string.IsNullOrEmpty(fallbackShaderName) ? Shader.Find(fallbackShaderName) : null;
        }

        public static Mesh GetUnitQuadXY()
        {
            if (sharedQuadXY == null)
            {
                sharedQuadXY = BuildUnitQuadMesh("FbtSharedQuadXY", xzGround: false);
                HookReload();
            }
            return sharedQuadXY;
        }

        public static Mesh GetUnitQuadXZ()
        {
            if (sharedQuadXZ == null)
            {
                sharedQuadXZ = BuildUnitQuadMesh("FbtSharedQuadXZ", xzGround: true);
                HookReload();
            }
            return sharedQuadXZ;
        }

        public static Mesh BuildUnitQuadMesh(string name, bool xzGround)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (xzGround)
            {
                mesh.vertices = new[]
                {
                    new Vector3(-0.5f, 0f, -0.5f),
                    new Vector3(0.5f, 0f, -0.5f),
                    new Vector3(0.5f, 0f, 0.5f),
                    new Vector3(-0.5f, 0f, 0.5f),
                };
                mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            }
            else
            {
                mesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f),
                };
                mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            }
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildFlatRingMesh(string name, int segments, float innerRadius, float outerRadius)
        {
            int segs = Mathf.Max(8, segments);
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var norms = new Vector3[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                int vi = i * 2;
                verts[vi] = new Vector3(c * innerRadius, 0f, s * innerRadius);
                verts[vi + 1] = new Vector3(c * outerRadius, 0f, s * outerRadius);
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                if (i < segs)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 1;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 2;
                }
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void DisposeSharedAssets()
        {
            DestroySafe(ref sharedQuadXY);
            DestroySafe(ref sharedQuadXZ);
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }
    }
}
