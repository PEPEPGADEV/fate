using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    internal sealed partial class MapPropViews
    {
        sealed class PropMeshTemplate
        {
            public Mesh Mesh;
            public Material[] Materials;
            public float HalfHeightMeters;
        }

        readonly Dictionary<int, PropMeshTemplate> proceduralTemplates = new Dictionary<int, PropMeshTemplate>(16);
        readonly List<Material> ownedMaterials = new List<Material>(48);
        Mesh shieldHaloMesh;
        Material shieldHaloLvl1Mat;
        Material shieldHaloLvl2Mat;

        PropMeshTemplate GetProceduralTemplate(MapPropKind kind, bool snowThemed = false)
        {
            int key = (int)kind | (snowThemed ? 0x100 : 0);
            if (proceduralTemplates.TryGetValue(key, out var existing) && existing.Mesh != null)
                return existing;

            var tmpl = kind switch
            {
                MapPropKind.Tree => BuildPineTreeTemplate(snowThemed),
                MapPropKind.StreetLamp => BuildStreetLampTemplate(snowThemed),
                MapPropKind.Bench => BuildBenchTemplate(snowThemed),
                MapPropKind.Tire => BuildTireTemplate(),
                MapPropKind.Crate => BuildCrateTemplate(snowThemed),
                MapPropKind.Hydrant => BuildHydrantTemplate(snowThemed),
                MapPropKind.Cone => BuildConeTemplate(),
                MapPropKind.VendingMachine => BuildVendingMachineTemplate(),
                MapPropKind.Manhole => BuildManholeTemplate(),
                _ => BuildTrashBinTemplate(),
            };
            proceduralTemplates[key] = tmpl;
            if (tmpl.Mesh != null) ownedMeshes.Add(tmpl.Mesh);
            return tmpl;
        }

        void EnsureShieldHaloAssets()
        {
            if (shieldHaloMesh == null)
            {
                shieldHaloMesh = BuildShieldHaloMesh();
                ownedMeshes.Add(shieldHaloMesh);
            }
            if (shieldHaloLvl1Mat == null)
                shieldHaloLvl1Mat = CreateShieldHaloMaterial("PropShieldHalo_L1", new Color(0.76f, 0.88f, 1.00f, 0.56f), new Color(0.85f, 0.94f, 1.00f, 1f) * 1.45f);
            if (shieldHaloLvl2Mat == null)
                shieldHaloLvl2Mat = CreateShieldHaloMaterial("PropShieldHalo_L2", new Color(0.92f, 0.96f, 1.00f, 0.72f), new Color(1.00f, 0.96f, 0.86f, 1f) * 1.90f);
        }

        void DisposeProceduralTemplates()
        {
            proceduralTemplates.Clear();
            for (int i = 0; i < ownedMaterials.Count; i++)
                SafeDestroy(ownedMaterials[i]);
            ownedMaterials.Clear();
            shieldHaloMesh = null;
            shieldHaloLvl1Mat = null;
            shieldHaloLvl2Mat = null;
        }

        Material CreateLitMat(string name, Color color, float metallic = 0.25f, float smoothness = 0.45f, Color? emission = null, bool useMapShader = false)
        {
            var shader = useMapShader
                ? (Shader.Find("Fbt/Map/FuyukiBuilding") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var mat = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
            };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            ownedMaterials.Add(mat);
            return mat;
        }

        Material CreateShieldHaloMaterial(string name, Color baseCol, Color emissionCol)
        {
            var shader = UnitViews.ResolveShinParticleShader();
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = (int)RenderQueue.Transparent + 25,
            };
            var c = new Color(emissionCol.r, emissionCol.g, emissionCol.b, baseCol.a);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", Texture2D.whiteTexture);
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", c);
            else if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            ownedMaterials.Add(mat);
            return mat;
        }

        sealed class SubMeshBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>(128);
            readonly List<Vector3> norms = new List<Vector3>(128);
            readonly List<Vector2> uvs = new List<Vector2>(128);
            readonly List<List<int>> subTris = new List<List<int>>(4);

            List<int> Sub(int submesh)
            {
                while (subTris.Count <= submesh) subTris.Add(new List<int>(64));
                return subTris[submesh];
            }

            public void AddBox(int submesh, Vector3 center, Vector3 size)
            {
                var tris = Sub(submesh);
                Vector3 h = size * 0.5f;
                AddQuad(tris, center + new Vector3(-h.x, -h.y, h.z), center + new Vector3(h.x, -h.y, h.z), center + new Vector3(h.x, h.y, h.z), center + new Vector3(-h.x, h.y, h.z), Vector3.forward);
                AddQuad(tris, center + new Vector3(h.x, -h.y, -h.z), center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3(-h.x, h.y, -h.z), center + new Vector3(h.x, h.y, -h.z), Vector3.back);
                AddQuad(tris, center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3(-h.x, -h.y, h.z), center + new Vector3(-h.x, h.y, h.z), center + new Vector3(-h.x, h.y, -h.z), Vector3.left);
                AddQuad(tris, center + new Vector3(h.x, -h.y, h.z), center + new Vector3(h.x, -h.y, -h.z), center + new Vector3(h.x, h.y, -h.z), center + new Vector3(h.x, h.y, h.z), Vector3.right);
                AddQuad(tris, center + new Vector3(-h.x, h.y, h.z), center + new Vector3(h.x, h.y, h.z), center + new Vector3(h.x, h.y, -h.z), center + new Vector3(-h.x, h.y, -h.z), Vector3.up);
                AddQuad(tris, center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3(h.x, -h.y, -h.z), center + new Vector3(h.x, -h.y, h.z), center + new Vector3(-h.x, -h.y, h.z), Vector3.down);
            }

            public void AddCylinder(int submesh, float yBottom, float yTop, float rBottom, float rTop, int segs, bool capBottom = true, bool capTop = true)
            {
                var tris = Sub(submesh);
                float dy = yTop - yBottom;
                float dr = rBottom - rTop;
                float slopeLen = Mathf.Sqrt(dy * dy + dr * dr);
                float ny = slopeLen > 1e-5f ? dr / slopeLen : 0f;
                float nr = slopeLen > 1e-5f ? dy / slopeLen : 1f;

                int start = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);
                    var n = new Vector3(ca * nr, ny, sa * nr).normalized;
                    verts.Add(new Vector3(ca * rBottom, yBottom, sa * rBottom));
                    norms.Add(n);
                    uvs.Add(new Vector2(i / (float)segs, 0f));
                    verts.Add(new Vector3(ca * rTop, yTop, sa * rTop));
                    norms.Add(n);
                    uvs.Add(new Vector2(i / (float)segs, 1f));
                }
                for (int i = 0; i < segs; i++)
                {
                    int b0 = start + i * 2;
                    int t0 = b0 + 1;
                    int b1 = b0 + 2;
                    int t1 = b0 + 3;
                    tris.Add(b0); tris.Add(t0); tris.Add(b1);
                    tris.Add(b1); tris.Add(t0); tris.Add(t1);
                }

                if (capTop && rTop > 1e-4f) AddDisk(tris, yTop, rTop, segs, up: true);
                if (capBottom && rBottom > 1e-4f) AddDisk(tris, yBottom, rBottom, segs, up: false);
            }

            public void AddHorizontalCylinder(int submesh, Vector3 center, float halfLenX, float radius, int segs)
            {
                var tris = Sub(submesh);
                int start = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);
                    var n = new Vector3(0f, ca, sa);
                    verts.Add(center + new Vector3(-halfLenX, ca * radius, sa * radius));
                    norms.Add(n);
                    uvs.Add(new Vector2(0f, i / (float)segs));
                    verts.Add(center + new Vector3(halfLenX, ca * radius, sa * radius));
                    norms.Add(n);
                    uvs.Add(new Vector2(1f, i / (float)segs));
                }
                for (int i = 0; i < segs; i++)
                {
                    int l0 = start + i * 2;
                    int r0 = l0 + 1;
                    int l1 = l0 + 2;
                    int r1 = l0 + 3;
                    tris.Add(l0); tris.Add(r0); tris.Add(l1);
                    tris.Add(l1); tris.Add(r0); tris.Add(r1);
                }
                // End caps
                int lc = verts.Count;
                verts.Add(center + new Vector3(-halfLenX, 0f, 0f)); norms.Add(Vector3.left); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    verts.Add(center + new Vector3(-halfLenX, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius));
                    norms.Add(Vector3.left); uvs.Add(Vector2.zero);
                }
                for (int i = 0; i < segs; i++) { tris.Add(lc); tris.Add(lc + 1 + i); tris.Add(lc + 2 + i); }

                int rc = verts.Count;
                verts.Add(center + new Vector3(halfLenX, 0f, 0f)); norms.Add(Vector3.right); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    verts.Add(center + new Vector3(halfLenX, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius));
                    norms.Add(Vector3.right); uvs.Add(Vector2.zero);
                }
                for (int i = 0; i < segs; i++) { tris.Add(rc); tris.Add(rc + 2 + i); tris.Add(rc + 1 + i); }
            }

            public void AddTorus(int submesh, float yCenter, float majorR, float tubeR, float heightScale, int radialSegs, int tubeSegs)
            {
                var tris = Sub(submesh);
                int start = verts.Count;
                int stride = tubeSegs + 1;
                for (int i = 0; i <= radialSegs; i++)
                {
                    float u = i / (float)radialSegs;
                    float phi = u * Mathf.PI * 2f;
                    float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                    for (int j = 0; j <= tubeSegs; j++)
                    {
                        float v = j / (float)tubeSegs;
                        float theta = v * Mathf.PI * 2f;
                        // Slightly squaring off the tire cross-section so tread shoulder looks like a real car tire!
                        float ct = Mathf.Cos(theta);
                        float st = Mathf.Sin(theta);
                        float sqCt = Mathf.Sign(ct) * Mathf.Pow(Mathf.Abs(ct), 0.72f);
                        float sqSt = Mathf.Sign(st) * Mathf.Pow(Mathf.Abs(st), 0.72f);
                        float r = majorR + tubeR * sqCt;
                        float y = yCenter + tubeR * heightScale * sqSt;
                        verts.Add(new Vector3(cp * r, y, sp * r));
                        norms.Add(new Vector3(cp * ct, st / Mathf.Max(0.25f, heightScale), sp * ct).normalized);
                        uvs.Add(new Vector2(u, v));
                    }
                }
                for (int i = 0; i < radialSegs; i++)
                {
                    for (int j = 0; j < tubeSegs; j++)
                    {
                        int a = start + i * stride + j;
                        int b = start + (i + 1) * stride + j;
                        int c = b + 1;
                        int d = a + 1;
                        tris.Add(a); tris.Add(d); tris.Add(b);
                        tris.Add(b); tris.Add(d); tris.Add(c);
                    }
                }
            }

            void AddDisk(List<int> tris, float y, float r, int segs, bool up)
            {
                int centerIdx = verts.Count;
                var n = up ? Vector3.up : Vector3.down;
                verts.Add(new Vector3(0f, y, 0f));
                norms.Add(n);
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                    norms.Add(n);
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < segs; i++)
                {
                    if (up) { tris.Add(centerIdx); tris.Add(centerIdx + 2 + i); tris.Add(centerIdx + 1 + i); }
                    else { tris.Add(centerIdx); tris.Add(centerIdx + 1 + i); tris.Add(centerIdx + 2 + i); }
                }
            }

            void AddQuad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }

            public Mesh BuildCentered(string name, out float halfHeight, float uniformScale = 1f)
            {
                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < verts.Count; i++)
                {
                    if (verts[i].y < minY) minY = verts[i].y;
                    if (verts[i].y > maxY) maxY = verts[i].y;
                }
                float midY = (minY + maxY) * 0.5f;
                halfHeight = (maxY - minY) * 0.5f * uniformScale;
                for (int i = 0; i < verts.Count; i++)
                    verts[i] = new Vector3(verts[i].x * uniformScale, (verts[i].y - midY) * uniformScale, verts[i].z * uniformScale);

                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.subMeshCount = subTris.Count;
                for (int s = 0; s < subTris.Count; s++)
                    m.SetTriangles(subTris[s], s);
                m.RecalculateBounds();
                return m;
            }
        }

        // 1. Japanese street steel trash bin (0.94 m tall): brushed galvanized drum + chrome rim + hooded dome lid + dark slot.
        PropMeshTemplate BuildTrashBinTemplate()
        {
            var b = new SubMeshBuilder();
            b.AddCylinder(0, 0.00f, 0.05f, 0.27f, 0.25f, 14);             // heavy base foot
            b.AddCylinder(0, 0.05f, 0.66f, 0.24f, 0.27f, 14);             // tapered ribbed steel drum
            b.AddCylinder(1, 0.22f, 0.26f, 0.262f, 0.264f, 14, false, false); // rib 1
            b.AddCylinder(1, 0.44f, 0.48f, 0.272f, 0.274f, 14, false, false); // rib 2
            b.AddCylinder(1, 0.65f, 0.72f, 0.295f, 0.295f, 14);           // wide chrome collar
            b.AddCylinder(0, 0.72f, 0.87f, 0.275f, 0.22f, 14);            // domed lid
            b.AddCylinder(1, 0.87f, 0.94f, 0.20f, 0.08f, 14);             // top cap
            b.AddBox(2, new Vector3(0f, 0.78f, 0.245f), new Vector3(0.24f, 0.11f, 0.06f)); // recessed throw slot

            var mesh = b.BuildCentered("Procedural_TrashBin", out float hh, uniformScale: 1.20f);
            var mats = new[]
            {
                CreateLitMat("Prop_TrashBin_Steel", new Color(0.36f, 0.41f, 0.47f, 1f), metallic: 0.62f, smoothness: 0.56f),
                CreateLitMat("Prop_TrashBin_Chrome", new Color(0.76f, 0.81f, 0.88f, 1f), metallic: 0.82f, smoothness: 0.78f),
                CreateLitMat("Prop_TrashBin_Slot", new Color(0.10f, 0.12f, 0.15f, 1f), metallic: 0.20f, smoothness: 0.25f),
            };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 2. Heavy black rubber car tire (0.94 m outer diameter, 0.31 m thick): matte vulcanized rubber body + watertight tread ribs + inner bead rims.
        PropMeshTemplate BuildTireTemplate()
        {
            var b = new SubMeshBuilder();
            // Main squared-shoulder car tire rubber torus (lies flat on street: outer R = 0.405 m, hole R = 0.195 m, height = 0.26 m)
            b.AddTorus(0, yCenter: 0.135f, majorR: 0.300f, tubeR: 0.105f, heightScale: 1.24f, radialSegs: 22, tubeSegs: 14);
            // Watertight road-worn grey tread ribs embedded along the flat outer circumference (no blade overhangs)
            b.AddTorus(1, yCenter: 0.086f, majorR: 0.397f, tubeR: 0.013f, heightScale: 1.20f, radialSegs: 22, tubeSegs: 8);
            b.AddTorus(1, yCenter: 0.135f, majorR: 0.399f, tubeR: 0.014f, heightScale: 1.20f, radialSegs: 22, tubeSegs: 8);
            b.AddTorus(1, yCenter: 0.184f, majorR: 0.397f, tubeR: 0.013f, heightScale: 1.20f, radialSegs: 22, tubeSegs: 8);
            // Subtle inner steel wheel bead rings hugging the inner lip
            b.AddTorus(2, yCenter: 0.068f, majorR: 0.205f, tubeR: 0.012f, heightScale: 0.90f, radialSegs: 18, tubeSegs: 8);
            b.AddTorus(2, yCenter: 0.202f, majorR: 0.205f, tubeR: 0.012f, heightScale: 0.90f, radialSegs: 18, tubeSegs: 8);

            var mesh = b.BuildCentered("Procedural_Tire", out float hh, uniformScale: 1.18f);
            var mats = new[]
            {
                CreateLitMat("Prop_Tire_Rubber", new Color(0.10f, 0.11f, 0.13f, 1f), metallic: 0.05f, smoothness: 0.18f),
                CreateLitMat("Prop_Tire_Tread", new Color(0.21f, 0.22f, 0.25f, 1f), metallic: 0.08f, smoothness: 0.24f),
                CreateLitMat("Prop_Tire_Bead", new Color(0.36f, 0.40f, 0.46f, 1f), metallic: 0.65f, smoothness: 0.45f),
            };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 3. Urban street cargo crate (0.78 m cube): warm cedar planks + gunmetal reinforced corner frame (+ snow cap in winter arena).
        PropMeshTemplate BuildCrateTemplate(bool snowThemed = false)
        {
            var b = new SubMeshBuilder();
            b.AddBox(0, new Vector3(0f, 0.39f, 0f), new Vector3(0.70f, 0.70f, 0.70f)); // inner wooden body
            // Top & bottom iron frame rails
            b.AddBox(1, new Vector3(0f, 0.05f, 0f), new Vector3(0.78f, 0.10f, 0.78f));
            b.AddBox(1, new Vector3(0f, 0.73f, 0f), new Vector3(0.78f, 0.10f, 0.78f));
            // 4 reinforced vertical corner posts
            float c = 0.34f;
            b.AddBox(1, new Vector3(-c, 0.39f, -c), new Vector3(0.10f, 0.74f, 0.10f));
            b.AddBox(1, new Vector3(c, 0.39f, -c), new Vector3(0.10f, 0.74f, 0.10f));
            b.AddBox(1, new Vector3(-c, 0.39f, c), new Vector3(0.10f, 0.74f, 0.10f));
            b.AddBox(1, new Vector3(c, 0.39f, c), new Vector3(0.10f, 0.74f, 0.10f));
            // Center plank ribs
            b.AddBox(0, new Vector3(0f, 0.39f, 0f), new Vector3(0.74f, 0.11f, 0.74f));
            if (snowThemed)
                b.AddBox(2, new Vector3(0f, 0.82f, 0f), new Vector3(0.76f, 0.09f, 0.76f)); // drifted snow cap

            var mesh = b.BuildCentered(snowThemed ? "Procedural_SnowCrate" : "Procedural_Crate", out float hh, uniformScale: 1.22f);
            var mats = snowThemed
                ? new[]
                {
                    CreateLitMat("Prop_SnowCrate_Wood", new Color(0.45f, 0.38f, 0.32f, 1f), metallic: 0.04f, smoothness: 0.22f, emission: new Color(0.06f, 0.08f, 0.11f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowCrate_Iron", new Color(0.32f, 0.38f, 0.46f, 1f), metallic: 0.62f, smoothness: 0.48f, emission: new Color(0.06f, 0.09f, 0.13f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowCrate_Snow", new Color(0.88f, 0.93f, 0.98f, 1f), metallic: 0.0f, smoothness: 0.18f, emission: new Color(0.20f, 0.27f, 0.36f, 1f), useMapShader: true),
                }
                : new[]
                {
                    CreateLitMat("Prop_Crate_Wood", new Color(0.56f, 0.42f, 0.28f, 1f), metallic: 0.04f, smoothness: 0.22f),
                    CreateLitMat("Prop_Crate_Iron", new Color(0.28f, 0.32f, 0.38f, 1f), metallic: 0.72f, smoothness: 0.52f),
                };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 4. Fire hydrant (0.88 m tall): classic bold crimson-red body + steel side hose nozzles + bolted bonnet cap (+ snow cap in winter arena).
        PropMeshTemplate BuildHydrantTemplate(bool snowThemed = false)
        {
            var b = new SubMeshBuilder();
            b.AddCylinder(1, 0.00f, 0.09f, 0.24f, 0.22f, 12);             // bolted iron base flange
            b.AddCylinder(0, 0.09f, 0.68f, 0.17f, 0.16f, 12);             // main barrel
            b.AddCylinder(0, 0.66f, 0.73f, 0.21f, 0.21f, 12);             // top lip rim
            b.AddCylinder(0, 0.73f, 0.83f, 0.18f, 0.09f, 12);             // domed bonnet
            b.AddCylinder(1, 0.83f, 0.89f, 0.06f, 0.055f, 8);             // pentagon top nut
            b.AddHorizontalCylinder(1, new Vector3(0f, 0.48f, 0f), 0.24f, 0.068f, 10); // side hose nozzles
            b.AddBox(1, new Vector3(0f, 0.44f, 0.16f), new Vector3(0.13f, 0.13f, 0.10f)); // front steamer nozzle
            if (snowThemed)
                b.AddCylinder(2, 0.74f, 0.90f, 0.20f, 0.07f, 12);         // frosted snow bonnet cap

            var mesh = b.BuildCentered(snowThemed ? "Procedural_SnowHydrant" : "Procedural_Hydrant", out float hh, uniformScale: 1.22f);
            var mats = snowThemed
                ? new[]
                {
                    CreateLitMat("Prop_SnowHydrant_Red", new Color(0.68f, 0.20f, 0.22f, 1f), metallic: 0.24f, smoothness: 0.52f, emission: new Color(0.10f, 0.05f, 0.08f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowHydrant_Steel", new Color(0.72f, 0.80f, 0.89f, 1f), metallic: 0.72f, smoothness: 0.65f, emission: new Color(0.10f, 0.14f, 0.19f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowHydrant_Snow", new Color(0.89f, 0.94f, 0.99f, 1f), metallic: 0.0f, smoothness: 0.18f, emission: new Color(0.21f, 0.28f, 0.37f, 1f), useMapShader: true),
                }
                : new[]
                {
                    CreateLitMat("Prop_Hydrant_Red", new Color(0.76f, 0.16f, 0.14f, 1f), metallic: 0.28f, smoothness: 0.62f),
                    CreateLitMat("Prop_Hydrant_Steel", new Color(0.74f, 0.79f, 0.86f, 1f), metallic: 0.80f, smoothness: 0.70f),
                };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 5. Urban traffic cone (0.76 m tall): heavy black rubber base + vibrant safety-orange cone + reflective silver collar.
        PropMeshTemplate BuildConeTemplate()
        {
            var b = new SubMeshBuilder();
            b.AddBox(2, new Vector3(0f, 0.035f, 0f), new Vector3(0.46f, 0.07f, 0.46f)); // heavy square base
            b.AddCylinder(0, 0.07f, 0.34f, 0.18f, 0.125f, 12);            // lower orange cone
            b.AddCylinder(1, 0.34f, 0.50f, 0.126f, 0.095f, 12);           // reflective white-silver band
            b.AddCylinder(0, 0.50f, 0.76f, 0.094f, 0.042f, 12);           // upper orange tip

            var mesh = b.BuildCentered("Procedural_Cone", out float hh, uniformScale: 1.24f);
            var mats = new[]
            {
                CreateLitMat("Prop_Cone_Orange", new Color(0.92f, 0.36f, 0.08f, 1f), metallic: 0.05f, smoothness: 0.48f),
                CreateLitMat("Prop_Cone_Reflect", new Color(0.94f, 0.96f, 1.00f, 1f), metallic: 0.35f, smoothness: 0.82f, emission: new Color(0.14f, 0.16f, 0.20f, 1f)),
                CreateLitMat("Prop_Cone_Base", new Color(0.15f, 0.16f, 0.19f, 1f), metallic: 0.10f, smoothness: 0.25f),
            };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 6. Standalone Japanese vending machine (1.84 m tall): silver-steel cabinet + illuminated drink display + dark pickup slot.
        PropMeshTemplate BuildVendingMachineTemplate()
        {
            var b = new SubMeshBuilder();
            b.AddBox(0, new Vector3(0f, 0.92f, 0f), new Vector3(0.96f, 1.84f, 0.68f));     // main chassis
            b.AddBox(1, new Vector3(0f, 1.24f, 0.35f), new Vector3(0.78f, 0.78f, 0.04f));  // lit drink showcase glass
            b.AddBox(2, new Vector3(0f, 0.34f, 0.35f), new Vector3(0.72f, 0.28f, 0.05f));  // pickup dispenser slot
            b.AddBox(3, new Vector3(0f, 1.74f, 0.35f), new Vector3(0.86f, 0.14f, 0.04f));  // top header fascia
            b.AddBox(2, new Vector3(0.28f, 0.74f, 0.35f), new Vector3(0.16f, 0.18f, 0.04f)); // coin panel

            var mesh = b.BuildCentered("Procedural_VendingMachine", out float hh);
            var mats = new[]
            {
                CreateLitMat("Prop_Vending_Body", new Color(0.82f, 0.85f, 0.90f, 1f), metallic: 0.45f, smoothness: 0.62f),
                CreateLitMat("Prop_Vending_Display", new Color(0.86f, 0.94f, 1.00f, 1f), metallic: 0.10f, smoothness: 0.85f, emission: new Color(0.42f, 0.56f, 0.70f, 1f)),
                CreateLitMat("Prop_Vending_Slot", new Color(0.12f, 0.14f, 0.18f, 1f), metallic: 0.35f, smoothness: 0.30f),
                CreateLitMat("Prop_Vending_Header", new Color(0.16f, 0.36f, 0.66f, 1f), metallic: 0.30f, smoothness: 0.65f, emission: new Color(0.08f, 0.22f, 0.45f, 1f)),
            };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 7. Heavy cast-iron Japanese road manhole cover (0.94 m diameter disc, ribbed rings, cross grid & twin pry slots).
        PropMeshTemplate BuildManholeTemplate()
        {
            var b = new SubMeshBuilder();
            // Main cast-iron disc body + stepped outer collar rim
            b.AddCylinder(0, 0.00f, 0.09f, 0.47f, 0.46f, 20);
            b.AddCylinder(1, 0.085f, 0.125f, 0.465f, 0.445f, 20);
            // Recessed inner face + concentric raised iron grip rings & center emblem boss
            b.AddCylinder(0, 0.09f, 0.115f, 0.36f, 0.36f, 18);
            b.AddCylinder(1, 0.105f, 0.132f, 0.25f, 0.24f, 16);
            b.AddCylinder(0, 0.110f, 0.136f, 0.17f, 0.17f, 14);
            b.AddCylinder(1, 0.115f, 0.145f, 0.085f, 0.075f, 12);
            // Cross tread ribs & twin recessed dark key/pry slots
            b.AddBox(1, new Vector3(0f, 0.122f, 0f), new Vector3(0.80f, 0.024f, 0.055f));
            b.AddBox(1, new Vector3(0f, 0.122f, 0f), new Vector3(0.055f, 0.024f, 0.80f));
            b.AddBox(2, new Vector3(0.32f, 0.126f, 0f), new Vector3(0.06f, 0.026f, 0.10f));
            b.AddBox(2, new Vector3(-0.32f, 0.126f, 0f), new Vector3(0.06f, 0.026f, 0.10f));

            var mesh = b.BuildCentered("Procedural_Manhole", out float hh, uniformScale: 1.24f);
            var mats = new[]
            {
                CreateLitMat("Prop_Manhole_Iron", new Color(0.26f, 0.28f, 0.31f, 1f), metallic: 0.72f, smoothness: 0.42f),
                CreateLitMat("Prop_Manhole_Rim", new Color(0.46f, 0.50f, 0.56f, 1f), metallic: 0.82f, smoothness: 0.58f),
                CreateLitMat("Prop_Manhole_Slot", new Color(0.09f, 0.10f, 0.12f, 1f), metallic: 0.30f, smoothness: 0.20f),
            };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 8. Tall snow-laden winter pine tree (5.20 m tall, matching MapPropDef.DefaultHeight(Tree) = 520 u).
        PropMeshTemplate BuildPineTreeTemplate(bool snowThemed)
        {
            var b = new SubMeshBuilder();
            // Sturdy tapered trunk + optional snow-drift root collar
            b.AddCylinder(0, 0.00f, 1.85f, 0.26f, 0.14f, 10);
            if (snowThemed)
                b.AddCylinder(2, 0.00f, 0.26f, 0.48f, 0.24f, 10);

            // 4 tiered conifer boughs rising to 5.20 m with thick snow mantles on the upper slopes when snowThemed.
            float[] baseY = { 1.15f, 2.15f, 3.10f, 3.95f };
            float[] topY  = { 2.65f, 3.60f, 4.45f, 5.20f };
            float[] rad   = { 1.48f, 1.20f, 0.90f, 0.56f };
            for (int k = 0; k < baseY.Length; k++)
            {
                b.AddCylinder(1, baseY[k], topY[k], rad[k], 0.04f, 9, capBottom: true, capTop: false);
                if (snowThemed)
                {
                    float snowBase = Mathf.Lerp(baseY[k], topY[k], 0.34f);
                    float snowRad = rad[k] * 0.74f;
                    b.AddCylinder(2, snowBase, topY[k] + 0.03f, snowRad, 0.04f, 9, capBottom: false, capTop: false);
                }
            }

            var mesh = b.BuildCentered(snowThemed ? "Procedural_SnowPine" : "Procedural_Pine", out float hh);
            var mats = snowThemed
                ? new[]
                {
                    CreateLitMat("Prop_SnowPine_Bark", new Color(0.28f, 0.22f, 0.20f, 1f), metallic: 0.0f, smoothness: 0.12f, emission: new Color(0.05f, 0.06f, 0.08f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowPine_Needles", new Color(0.18f, 0.32f, 0.30f, 1f), metallic: 0.0f, smoothness: 0.14f, emission: new Color(0.06f, 0.11f, 0.14f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowPine_Snow", new Color(0.88f, 0.93f, 0.98f, 1f), metallic: 0.0f, smoothness: 0.18f, emission: new Color(0.20f, 0.27f, 0.36f, 1f), useMapShader: true),
                }
                : new[]
                {
                    CreateLitMat("Prop_Pine_Bark", new Color(0.32f, 0.23f, 0.16f, 1f), metallic: 0.0f, smoothness: 0.14f),
                    CreateLitMat("Prop_Pine_Needles", new Color(0.16f, 0.36f, 0.20f, 1f), metallic: 0.0f, smoothness: 0.16f),
                };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 9. Tall frosted iron winter lamp pillar (3.95 m tall, matching MapPropDef.DefaultHeight(StreetLamp) = 390 u).
        PropMeshTemplate BuildStreetLampTemplate(bool snowThemed)
        {
            var b = new SubMeshBuilder();
            // Stepped cast-iron plinth & pole
            b.AddCylinder(0, 0.00f, 0.20f, 0.32f, 0.28f, 8);
            b.AddCylinder(0, 0.20f, 0.62f, 0.24f, 0.16f, 8);
            b.AddCylinder(0, 0.62f, 3.22f, 0.115f, 0.085f, 10);
            // Mid decorative collar & lantern neck
            b.AddCylinder(1, 1.85f, 1.98f, 0.145f, 0.145f, 10);
            b.AddCylinder(1, 3.16f, 3.30f, 0.22f, 0.26f, 8);
            // Glowing frosted-glass lantern chamber + 4 corner struts
            b.AddCylinder(2, 3.30f, 3.74f, 0.21f, 0.25f, 8);
            // Overhanging roof hood & spire finial
            b.AddCylinder(0, 3.74f, 3.88f, 0.36f, 0.14f, 8);
            b.AddCylinder(1, 3.88f, 4.02f, 0.06f, 0.015f, 8);
            if (snowThemed)
            {
                b.AddCylinder(3, 0.00f, 0.16f, 0.44f, 0.30f, 8);          // snow drift around base
                b.AddCylinder(3, 3.78f, 3.92f, 0.37f, 0.12f, 8);          // thick snow cap on lantern hood
            }

            var mesh = b.BuildCentered(snowThemed ? "Procedural_SnowLampPillar" : "Procedural_StreetLamp", out float hh);
            var mats = snowThemed
                ? new[]
                {
                    CreateLitMat("Prop_SnowLamp_Iron", new Color(0.22f, 0.28f, 0.36f, 1f), metallic: 0.68f, smoothness: 0.46f, emission: new Color(0.06f, 0.09f, 0.13f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowLamp_Trim", new Color(0.52f, 0.62f, 0.74f, 1f), metallic: 0.75f, smoothness: 0.62f, emission: new Color(0.09f, 0.13f, 0.19f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowLamp_Glow", new Color(0.84f, 0.95f, 1.00f, 1f), metallic: 0.05f, smoothness: 0.85f, emission: new Color(0.62f, 0.84f, 1.00f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowLamp_Snow", new Color(0.89f, 0.94f, 0.99f, 1f), metallic: 0.0f, smoothness: 0.18f, emission: new Color(0.22f, 0.29f, 0.38f, 1f), useMapShader: true),
                }
                : new[]
                {
                    CreateLitMat("Prop_Lamp_Iron", new Color(0.20f, 0.22f, 0.26f, 1f), metallic: 0.72f, smoothness: 0.48f),
                    CreateLitMat("Prop_Lamp_Trim", new Color(0.45f, 0.48f, 0.54f, 1f), metallic: 0.78f, smoothness: 0.60f),
                    CreateLitMat("Prop_Lamp_Glow", new Color(1.00f, 0.92f, 0.74f, 1f), metallic: 0.05f, smoothness: 0.85f, emission: new Color(0.90f, 0.74f, 0.42f, 1f)),
                };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // 10. Snow-dusted winter park bench (0.86 m tall, 1.72 m wide): dark timber planks + wrought-iron frame.
        PropMeshTemplate BuildBenchTemplate(bool snowThemed)
        {
            var b = new SubMeshBuilder();
            // Wrought-iron end frames & legs
            b.AddBox(1, new Vector3(-0.74f, 0.24f, 0.00f), new Vector3(0.08f, 0.48f, 0.54f));
            b.AddBox(1, new Vector3( 0.74f, 0.24f, 0.00f), new Vector3(0.08f, 0.48f, 0.54f));
            b.AddBox(1, new Vector3(-0.74f, 0.62f, -0.22f), new Vector3(0.07f, 0.46f, 0.08f));
            b.AddBox(1, new Vector3( 0.74f, 0.62f, -0.22f), new Vector3(0.07f, 0.46f, 0.08f));
            // Timber seat & backrest planks
            b.AddBox(0, new Vector3(0f, 0.44f,  0.04f), new Vector3(1.72f, 0.08f, 0.48f));
            b.AddBox(0, new Vector3(0f, 0.74f, -0.21f), new Vector3(1.72f, 0.28f, 0.07f));
            if (snowThemed)
            {
                b.AddBox(2, new Vector3(0f, 0.50f,  0.05f), new Vector3(1.66f, 0.06f, 0.44f)); // snow cushion on seat
                b.AddBox(2, new Vector3(0f, 0.89f, -0.21f), new Vector3(1.66f, 0.06f, 0.09f)); // snow ridge on backrest
            }

            var mesh = b.BuildCentered(snowThemed ? "Procedural_SnowBench" : "Procedural_Bench", out float hh);
            var mats = snowThemed
                ? new[]
                {
                    CreateLitMat("Prop_SnowBench_Wood", new Color(0.40f, 0.32f, 0.28f, 1f), metallic: 0.04f, smoothness: 0.20f, emission: new Color(0.06f, 0.08f, 0.10f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowBench_Iron", new Color(0.22f, 0.27f, 0.34f, 1f), metallic: 0.68f, smoothness: 0.46f, emission: new Color(0.05f, 0.08f, 0.11f, 1f), useMapShader: true),
                    CreateLitMat("Prop_SnowBench_Snow", new Color(0.89f, 0.94f, 0.99f, 1f), metallic: 0.0f, smoothness: 0.18f, emission: new Color(0.21f, 0.28f, 0.37f, 1f), useMapShader: true),
                }
                : new[]
                {
                    CreateLitMat("Prop_Bench_Wood", new Color(0.52f, 0.36f, 0.22f, 1f), metallic: 0.04f, smoothness: 0.22f),
                    CreateLitMat("Prop_Bench_Iron", new Color(0.20f, 0.22f, 0.26f, 1f), metallic: 0.72f, smoothness: 0.48f),
                };
            return new PropMeshTemplate { Mesh = mesh, Materials = mats, HalfHeightMeters = hh };
        }

        // Sleek floating double-bevel chrome energy ring around airborne W / R shield objects.
        static Mesh BuildShieldHaloMesh()
        {
            const int segs = 32;
            const float rInner = 0.62f;
            const float rOuter = 0.76f;
            const float bandHalfH = 0.08f;

            var verts = new List<Vector3>(segs * 6);
            var uvs = new List<Vector2>(segs * 6);
            var colors = new List<Color>(segs * 6);
            var tris = new List<int>(segs * 18);

            // Horizontal crisp ring
            int ringStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * rInner, 0f, s * rInner));
                verts.Add(new Vector3(c * rOuter, 0f, s * rOuter));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                colors.Add(Color.white);
                colors.Add(Color.white);
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = ringStart + i * 2;
                tris.Add(b0); tris.Add(b0 + 1); tris.Add(b0 + 2);
                tris.Add(b0 + 2); tris.Add(b0 + 1); tris.Add(b0 + 3);
            }

            // Vertical outer shield band
            int bandStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * rOuter, -bandHalfH, s * rOuter));
                verts.Add(new Vector3(c * rOuter, bandHalfH, s * rOuter));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                colors.Add(Color.white);
                colors.Add(Color.white);
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = bandStart + i * 2;
                tris.Add(b0); tris.Add(b0 + 1); tris.Add(b0 + 2);
                tris.Add(b0 + 2); tris.Add(b0 + 1); tris.Add(b0 + 3);
            }

            var mesh = new Mesh { name = "PropShieldHalo", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
