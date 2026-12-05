using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Procedural architectural meshes and lightweight celebration particle geometry for
    /// <see cref="MatchPodiumStage"/>: chamfered octagonal Olympic dais &amp; pedestals,
    /// rotating laurel/arcane top rings, sculpted light-pylons, volumetric spotlight shafts,
    /// and rising celebration embers (all <see cref="HideFlags.HideAndDontSave"/>).
    /// </summary>
    internal static class MatchPodiumMeshes
    {
        public struct EmberSpec
        {
            public Vector3 BasePos;
            public float RiseHeight;
            public float Speed;
            public float Phase;
            public float SwayAmp;
            public float SwayFreq;
            public float Size;
            public Color Color;
        }

        /// <summary>
        /// Builds a flat-shaded chamfered octagonal prism (beveled box with 8 crisp vertical faces
        /// and distinct face normals so metallic/marble highlights read sharply under stage lighting).
        /// Pivot sits at bottom center (y = 0..height).
        /// </summary>
        public static Mesh BuildChamferPrism(string name, float width, float depth, float height, float cut, float topInset = 0f)
        {
            float hx = width * 0.5f;
            float hz = depth * 0.5f;
            float c = Mathf.Min(cut, Mathf.Min(hx, hz) * 0.65f);
            float tx = Mathf.Max(0.05f, hx - topInset);
            float tz = Mathf.Max(0.05f, hz - topInset);
            float tc = Mathf.Min(Mathf.Max(0.02f, c - topInset * 0.5f), Mathf.Min(tx, tz) * 0.65f);

            var bot = BuildOctagonRing(hx, hz, c, 0f);
            var top = BuildOctagonRing(tx, tz, tc, height);

            var verts = new List<Vector3>(8 * 4 + 18);
            var norms = new List<Vector3>(8 * 4 + 18);
            var uvs = new List<Vector2>(8 * 4 + 18);
            var tris = new List<int>(8 * 6 + 48);

            // 8 vertical/beveled side quads (each with crisp flat normal)
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) & 7;
                Vector3 b0 = bot[i], b1 = bot[next], t1 = top[next], t0 = top[i];
                Vector3 n = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.forward;

                int start = verts.Count;
                verts.Add(b0); verts.Add(b1); verts.Add(t1); verts.Add(t0);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));

                tris.Add(start + 0); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start + 0); tris.Add(start + 3); tris.Add(start + 2);
            }

            // Top cap (normal +Y)
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 8; i++)
            {
                verts.Add(top[i]);
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + top[i].x / Mathf.Max(0.1f, width), 0.5f + top[i].z / Mathf.Max(0.1f, depth)));
            }
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) & 7;
                tris.Add(topCenter);
                tris.Add(topCenter + 1 + next);
                tris.Add(topCenter + 1 + i);
            }

            // Bottom cap (normal -Y)
            int botCenter = verts.Count;
            verts.Add(Vector3.zero);
            norms.Add(Vector3.down);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 8; i++)
            {
                verts.Add(bot[i]);
                norms.Add(Vector3.down);
                uvs.Add(new Vector2(0.5f, 0.5f));
            }
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) & 7;
                tris.Add(botCenter);
                tris.Add(botCenter + 1 + i);
                tris.Add(botCenter + 1 + next);
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3[] BuildOctagonRing(float hx, float hz, float c, float y) => new[]
        {
            new Vector3(-hx + c, y, -hz),
            new Vector3( hx - c, y, -hz),
            new Vector3( hx,     y, -hz + c),
            new Vector3( hx,     y,  hz - c),
            new Vector3( hx - c, y,  hz),
            new Vector3(-hx + c, y,  hz),
            new Vector3(-hx,     y,  hz - c),
            new Vector3(-hx,     y, -hz + c),
        };

        /// <summary>Builds a crisp glowing faceted diamond crystal for pylon beacons.</summary>
        public static Mesh BuildCrystalOctahedron(string name, float radius, float halfHeight)
        {
            var top = new Vector3(0f, halfHeight, 0f);
            var bot = new Vector3(0f, -halfHeight, 0f);
            var ring = new[]
            {
                new Vector3(radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, -radius),
            };

            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var tris = new List<int>(24);

            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) & 3;
                AddFace(verts, norms, tris, ring[i], top, ring[next]);
                AddFace(verts, norms, tris, ring[next], bot, ring[i]);
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddFace(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        /// <summary>Builds a rotating arcane/laurel ring with radial ceremonial ticks for pedestal tops.</summary>
        public static Mesh BuildCeremonyRing(string name, float outerRadius, float innerRadius, int spokes, Color color)
        {
            const int segs = 64;
            int ringVerts = (segs + 1) * 2;
            int spokeVerts = spokes * 4;
            var verts = new Vector3[ringVerts + spokeVerts];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[segs * 6 + spokes * 6];

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cs = Mathf.Cos(a);
                float sn = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cs * innerRadius, 0f, sn * innerRadius);
                verts[i * 2 + 1] = new Vector3(cs * outerRadius, 0f, sn * outerRadius);
                uvs[i * 2] = uvs[i * 2 + 1] = new Vector2(0.5f, 0.5f);
                cols[i * 2] = color;
                cols[i * 2 + 1] = color;
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int v0 = i * 2;
                tris[ti++] = v0; tris[ti++] = v0 + 1; tris[ti++] = v0 + 3;
                tris[ti++] = v0; tris[ti++] = v0 + 3; tris[ti++] = v0 + 2;
            }

            float spokeHalfW = 0.018f;
            float r0 = innerRadius * 0.70f;
            float r1 = outerRadius * 1.10f;
            for (int s = 0; s < spokes; s++)
            {
                float a = (s / (float)spokes) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x) * spokeHalfW;
                int bv = ringVerts + s * 4;
                verts[bv + 0] = dir * r0 - perp;
                verts[bv + 1] = dir * r0 + perp;
                verts[bv + 2] = dir * r1 + perp;
                verts[bv + 3] = dir * r1 - perp;
                for (int k = 0; k < 4; k++)
                {
                    uvs[bv + k] = new Vector2(0.5f, 0.5f);
                    cols[bv + k] = color;
                }
                tris[ti++] = bv + 0; tris[ti++] = bv + 1; tris[ti++] = bv + 2;
                tris[ti++] = bv + 0; tris[ti++] = bv + 2; tris[ti++] = bv + 3;
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a soft-faded volumetric spotlight cone (vertex alpha peaks near lower-middle and fades smoothly to 0
        /// at both top and base so stadium shafts look atmospheric without harsh geometric clipping).
        /// </summary>
        public static Mesh BuildLightShaftCone(string name, float bottomRadius, float topRadius, float height, Color tint)
        {
            const int segs = 28;
            const int rings = 4; // y = 0, 0.16, 0.72, 1.0
            float[] ringY = { 0f, 0.14f, 0.68f, 1f };
            float[] ringA = { 0f, 1.0f, 0.34f, 0f };

            int rowVerts = segs + 1;
            var verts = new Vector3[rings * rowVerts];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[(rings - 1) * segs * 6];

            for (int r = 0; r < rings; r++)
            {
                float t = ringY[r];
                float rad = Mathf.Lerp(bottomRadius, topRadius, t);
                float y = t * height;
                Color c = new Color(tint.r, tint.g, tint.b, tint.a * ringA[r]);
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    int idx = r * rowVerts + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    uvs[idx] = new Vector2(s / (float)segs, t);
                    cols[idx] = c;
                }
            }

            int ti = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int v0 = r * rowVerts + s;
                    int v1 = v0 + 1;
                    int v2 = v0 + rowVerts;
                    int v3 = v2 + 1;
                    // Outward-facing (and visible from front)
                    tris[ti++] = v0; tris[ti++] = v2; tris[ti++] = v1;
                    tris[ti++] = v1; tris[ti++] = v2; tris[ti++] = v3;
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Creates a Lit URP material with smooth obsidian/gold/emissive tuning.</summary>
        public static Material CreateLitMaterial(Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && emission.Value.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        /// <summary>Creates a soft unlit vertex-colored alpha-blended material for ceremony rings, shafts, and embers.</summary>
        public static Material CreateUnlitTintMaterial(Color tint, Texture2D tex = null)
        {
            var shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.mainTexture = tex != null ? tex : Texture2D.whiteTexture;
            mat.color = tint;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            return mat;
        }

        /// <summary>Deterministic seeded ember distribution across the ceremonial stage.</summary>
        public static EmberSpec[] CreateEmbers(int count)
        {
            var list = new EmberSpec[count];
            var rng = new System.Random(20261203);
            Color gold = new Color(1f, 0.85f, 0.36f, 0.92f);
            Color crimson = new Color(1f, 0.34f, 0.44f, 0.85f);
            Color cyan = new Color(0.32f, 0.88f, 1f, 0.85f);
            Color ivory = new Color(1f, 0.96f, 0.82f, 0.90f);

            for (int i = 0; i < count; i++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * 4.2f;
                float z = ((float)rng.NextDouble() * 2f - 1f) * 2.0f;
                float y = 0.25f + (float)rng.NextDouble() * 0.45f;
                Color c = x < -1.1f ? Color.Lerp(crimson, gold, (float)rng.NextDouble() * 0.45f)
                    : x > 1.1f ? Color.Lerp(cyan, ivory, (float)rng.NextDouble() * 0.45f)
                    : Color.Lerp(gold, ivory, (float)rng.NextDouble() * 0.5f);

                list[i] = new EmberSpec
                {
                    BasePos = new Vector3(x, y, z),
                    RiseHeight = 2.8f + (float)rng.NextDouble() * 2.4f,
                    Speed = 0.12f + (float)rng.NextDouble() * 0.18f,
                    Phase = (float)rng.NextDouble(),
                    SwayAmp = 0.08f + (float)rng.NextDouble() * 0.18f,
                    SwayFreq = 1.0f + (float)rng.NextDouble() * 1.8f,
                    Size = 0.022f + (float)rng.NextDouble() * 0.032f,
                    Color = c,
                };
            }
            return list;
        }

        /// <summary>Builds a soft radial diamond glow texture for rising ceremony embers.</summary>
        public static Texture2D BuildEmberSpriteTexture(int size = 32)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PodiumEmberTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Clamp01(1f - d);
                    float alpha = core * core * core;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }
    }
}
