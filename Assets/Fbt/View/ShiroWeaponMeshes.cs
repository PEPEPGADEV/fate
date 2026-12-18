using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>Procedural 3D mesh and URP material builders for Shirou's metal pipe, projected swords, and shader-driven Fate Trace On VFX.</summary>
    internal static class ShiroWeaponMeshes
    {
        public static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int IdGuardColor = Shader.PropertyToID("_GuardColor");
        public static readonly int IdColor = Shader.PropertyToID("_Color");
        public static readonly int IdProgress = Shader.PropertyToID("_Progress");
        public static readonly int IdTraceColor = Shader.PropertyToID("_TraceColor");
        public static readonly int IdMode = Shader.PropertyToID("_Mode");
        public static readonly int IdSeed = Shader.PropertyToID("_Seed");
        static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");

        public const float FxModeTraceSeal = 0f;
        public const float FxModeLaunchRing = 1f;
        public const float FxModeSpeedWake = 2f;
        public const float FxModeTraceMotes = 3f;
        public const float FxModeClashFlare = 4f;
        public const float FxModeImpactBurst = 5f;
        public const float FxModePierceSlash = 6f;
        public const float FxModeCaliburnWave = 7f;
        public const float FxModeAvalonDome = 8f;
        public const float FxModeNineLivesArc = 9f;
        public const float FxModeAzothPierce = 10f;
        public const float FxModeAzothDispelShatter = 11f;
        public const float FxModeAzothBladeGlint = 12f;

        public const float DarkModeSlashArc = 0f;
        public const float DarkModeSpatialRift = 1f;
        public const float DarkModeDispelFracture = 2f;

        public static Material CreateWeaponMaterial(string name, Color baseColor, Color guardColor, Color emission, Color traceColor)
        {
            var shader = Resources.Load<Shader>("ShiroProjectWeapon")
                ?? Shader.Find("Fbt/ShiroProjectWeapon")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (mat.HasProperty(IdBaseColor)) mat.SetColor(IdBaseColor, baseColor);
            if (mat.HasProperty(IdGuardColor)) mat.SetColor(IdGuardColor, guardColor);
            if (mat.HasProperty(IdColor)) mat.SetColor(IdColor, baseColor);
            if (mat.HasProperty(IdEmission))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(IdEmission, emission);
            }
            if (mat.HasProperty(IdTraceColor)) mat.SetColor(IdTraceColor, traceColor);
            if (mat.HasProperty(IdProgress)) mat.SetFloat(IdProgress, 1f);
            return mat;
        }

        public static Material CreateTraceFxMaterial()
        {
            var shader = Resources.Load<Shader>("ShiroTraceFx")
                ?? Shader.Find("Fbt/ShiroTraceFx")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "ShiroTraceFxMat", hideFlags = HideFlags.DontSave };
            if (mat.HasProperty(IdColor)) mat.SetColor(IdColor, new Color(0.18f, 0.96f, 0.90f, 1f));
            if (mat.HasProperty(IdMode)) mat.SetFloat(IdMode, FxModeTraceSeal);
            if (mat.HasProperty(IdProgress)) mat.SetFloat(IdProgress, 0.5f);
            return mat;
        }

        public static Material CreateDarkFxMaterial()
        {
            var shader = Resources.Load<Shader>("ShiroDarkFx")
                ?? Shader.Find("Fbt/ShiroDarkFx")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "ShiroDarkFxMat", hideFlags = HideFlags.DontSave };
            if (mat.HasProperty(IdColor)) mat.SetColor(IdColor, new Color(0.08f, 0.01f, 0.02f, 0.88f));
            if (mat.HasProperty(IdMode)) mat.SetFloat(IdMode, DarkModeSlashArc);
            if (mat.HasProperty(IdProgress)) mat.SetFloat(IdProgress, 0.5f);
            return mat;
        }

        public static Mesh BuildPipeMesh()
        {
            var verts = new List<Vector3>(112);
            var tris = new List<int>(224);
            var cols = new List<Color>(112);
            var shaftCol = new Color(0.88f, 0f, 0f, 1f);
            var collarCol = new Color(0.48f, 0f, 0f, 1f);
            AddCylinder(verts, tris, cols, 12, -0.60f, 0.60f, 0.056f, 0.056f, capStart: true, capEnd: true, shaftCol);
            AddCylinder(verts, tris, cols, 12, -0.54f, -0.45f, 0.078f, 0.078f, capStart: true, capEnd: true, collarCol);
            AddCylinder(verts, tris, cols, 12, 0.45f, 0.54f, 0.078f, 0.078f, capStart: true, capEnd: true, collarCol);
            return FinishMesh("ShiroMetalPipe", verts, tris, cols, null);
        }

        /// <summary>
        /// Proportioned Fate-style projected longsword (z: -0.64..+1.08).
        /// Vertex color R encodes part material (1.0 steel blade, 0.52 sculpted guard/pommel, 0.12 dark wrapped grip).
        /// </summary>
        public static Mesh BuildSwordMesh()
        {
            var verts = new List<Vector3>(160);
            var tris = new List<int>(320);
            var cols = new List<Color>(160);

            var bladeCol = new Color(1.0f, 1.0f, 0f, 1f);
            var guardCol = new Color(0.52f, 0.4f, 0f, 1f);
            var gripCol = new Color(0.12f, 0f, 0f, 1f);

            // Slender tapered diamond blade + long needle tip.
            AddDiamondSection(verts, tris, cols, -0.18f, 0.12f, 0.074f, 0.022f, 0.068f, 0.020f, bladeCol);
            AddDiamondSection(verts, tris, cols, 0.12f, 0.74f, 0.068f, 0.020f, 0.048f, 0.015f, bladeCol);
            AddDiamondTip(verts, tris, cols, 0.74f, 1.08f, 0.048f, 0.015f, bladeCol);

            // Sculpted Fate crossguard: central collar + forward-swept tapered wings.
            AddBox(verts, tris, cols, new Vector3(0f, 0f, -0.21f), new Vector3(0.14f, 0.052f, 0.065f), guardCol);
            for (int side = -1; side <= 1; side += 2)
            {
                AddGuardWing(verts, tris, cols, side, guardCol);
            }

            // Dark wrapped grip + faceted pommel.
            AddCylinder(verts, tris, cols, 8, -0.55f, -0.24f, 0.025f, 0.030f, capStart: false, capEnd: false, gripCol);
            AddDiamondSection(verts, tris, cols, -0.60f, -0.55f, 0.042f, 0.034f, 0.030f, 0.026f, guardCol);
            AddDiamondTip(verts, tris, cols, -0.60f, -0.65f, 0.042f, 0.034f, guardCol);

            return FinishMesh("ShiroProjectedSword", verts, tris, cols, null);
        }

        /// <summary>Unit UV quad in XY plane (-halfSize..+halfSize), used for shader-driven Trace seals, launch rings, and clash flares.</summary>
        public static Mesh BuildUnitQuadXY(float halfSize)
        {
            var verts = new List<Vector3>(4)
            {
                new Vector3(-halfSize, -halfSize, 0f),
                new Vector3( halfSize, -halfSize, 0f),
                new Vector3( halfSize,  halfSize, 0f),
                new Vector3(-halfSize,  halfSize, 0f),
            };
            var uvs = new List<Vector2>(4)
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            var tris = new List<int>(6) { 0, 2, 1, 0, 3, 2 };
            return FinishMesh("ShiroFxQuadXY", verts, tris, null, uvs);
        }

        /// <summary>Crossed horizontal + vertical UV quads along +Z (uv.y = 0 at zBack, 1 at zFront) for silky SpeedWake & TraceMotes.</summary>
        public static Mesh BuildCrossedBladeQuad(string name, float halfWidth, float zBack, float zFront)
        {
            var verts = new List<Vector3>(8)
            {
                // Horizontal XZ quad (reads clearly from MOBA top-down camera)
                new Vector3(-halfWidth, 0f, zBack),
                new Vector3( halfWidth, 0f, zBack),
                new Vector3( halfWidth, 0f, zFront),
                new Vector3(-halfWidth, 0f, zFront),
                // Vertical YZ quad (reads clearly from side/oblique angles)
                new Vector3(0f, -halfWidth, zBack),
                new Vector3(0f,  halfWidth, zBack),
                new Vector3(0f,  halfWidth, zFront),
                new Vector3(0f, -halfWidth, zFront),
            };
            var uvs = new List<Vector2>(8)
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            var tris = new List<int>(12)
            {
                0, 2, 1, 0, 3, 2,
                4, 6, 5, 4, 7, 6,
            };
            return FinishMesh(name, verts, tris, null, uvs);
        }

        /// <summary>Broad horizontal + arched light-sheet + vertical blade crest for Caliburn's radiant golden wave.</summary>
        public static Mesh BuildCaliburnWaveQuad()
        {
            const float hw = 1.38f, hh = 0.86f, zBack = -2.20f, zFront = 0.82f;
            var verts = new List<Vector3>(12)
            {
                // Broad ground-parallel crescent (matches WaveHalfWidth = 95u cleanly from top-down camera)
                new Vector3(-hw, 0.04f, zBack), new Vector3( hw, 0.04f, zBack),
                new Vector3( hw, 0.04f, zFront), new Vector3(-hw, 0.04f, zFront),
                // Slightly raised upper light wing for 3D depth
                new Vector3(-hw * 0.82f, 0.34f, zBack * 0.88f), new Vector3( hw * 0.82f, 0.34f, zBack * 0.88f),
                new Vector3( hw * 0.82f, 0.44f, zFront), new Vector3(-hw * 0.82f, 0.44f, zFront),
                // Central vertical blade crest
                new Vector3(0f, -0.32f, zBack), new Vector3(0f, hh, zBack),
                new Vector3(0f, hh, zFront), new Vector3(0f, -0.32f, zFront),
            };
            var uvs = new List<Vector2>(12)
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            var tris = new List<int>(18)
            {
                0, 2, 1, 0, 3, 2,
                4, 6, 5, 4, 7, 6,
                8, 10, 9, 8, 11, 10,
            };
            return FinishMesh("ShiroCaliburnWaveQuad", verts, tris, null, uvs);
        }

        /// <summary>Smooth 3D hemispherical sanctuary dome mesh (radius 1.0, height 1.44 — balanced silhouette, never tall egg) for Avalon &amp; shatter bursts.</summary>
        public static Mesh BuildAvalonDomeMesh()
        {
            const int lonSegs = 28;
            const int latSegs = 14;
            const float radius = 1.0f;
            const float height = 1.44f;
            var verts = new List<Vector3>((lonSegs + 1) * (latSegs + 1));
            var norms = new List<Vector3>((lonSegs + 1) * (latSegs + 1));
            var uvs = new List<Vector2>((lonSegs + 1) * (latSegs + 1));
            var tris = new List<int>(lonSegs * latSegs * 6);

            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = (float)lat / latSegs;
                // Graceful hemispherical sanctuary dome (from -0.06 rad at base skirt to +PI/2 pole)
                float phi = Mathf.Lerp(-0.06f, Mathf.PI * 0.5f, v);
                float ringR = Mathf.Cos(phi) * radius;
                float y = (Mathf.Sin(phi) + 0.06f) / 1.06f * height;
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = (float)lon / lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(theta), sz = Mathf.Sin(theta);
                    verts.Add(new Vector3(cx * ringR, y, sz * ringR));
                    var n = new Vector3(cx * Mathf.Cos(phi), Mathf.Sin(phi), sz * Mathf.Cos(phi)).normalized;
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * stride + lon;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "ShiroAvalonDome", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Heavy curved 3D anime cleave blade ribbon sweeping 152° across +Z (broad inner trail to razor edge).</summary>
        public static Mesh BuildSlashArcMesh()
        {
            const int segs = 22;
            const float innerR = 0.34f;
            const float outerR = 1.48f;
            const float halfArcRad = 76f * Mathf.Deg2Rad;
            var verts = new List<Vector3>((segs + 1) * 2);
            var uvs = new List<Vector2>((segs + 1) * 2);
            var tris = new List<int>(segs * 6);

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                // Sweep aggressively across +Z forward axis from -76° to +76° (true cleaving crescent, not a hollow hoop)
                float ang = Mathf.Lerp(-halfArcRad, halfArcRad, u);
                float sx = Mathf.Sin(ang), cz = Mathf.Cos(ang);
                float yLift = (0.5f - u) * 0.24f;
                verts.Add(new Vector3(sx * innerR, yLift * 0.45f, cz * innerR + 0.10f));
                uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(sx * outerR, yLift, cz * outerR + 0.10f));
                uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 3);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }
            return FinishMesh("ShiroSlashArc", verts, tris, null, uvs);
        }

        static Mesh FinishMesh(string name, List<Vector3> verts, List<int> tris, List<Color> cols, List<Vector2> uvs)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            if (cols != null && cols.Count == verts.Count) mesh.SetColors(cols);
            if (uvs != null && uvs.Count == verts.Count) mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddGuardWing(List<Vector3> verts, List<int> tris, List<Color> cols, int side, Color col)
        {
            int b = verts.Count;
            float s = side;
            // Root ring at x = s * 0.06 -> tapered forward-swept wing tip at x = s * 0.21, z = -0.15
            verts.Add(new Vector3(s * 0.06f,  0.024f, -0.18f));
            verts.Add(new Vector3(s * 0.06f,  0.024f, -0.24f));
            verts.Add(new Vector3(s * 0.06f, -0.024f, -0.24f));
            verts.Add(new Vector3(s * 0.06f, -0.024f, -0.18f));
            verts.Add(new Vector3(s * 0.21f,  0.010f, -0.14f));
            verts.Add(new Vector3(s * 0.21f,  0.010f, -0.18f));
            verts.Add(new Vector3(s * 0.21f, -0.010f, -0.18f));
            verts.Add(new Vector3(s * 0.21f, -0.010f, -0.14f));
            for (int i = 0; i < 8; i++) cols.Add(col);
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                if (side > 0)
                {
                    tris.Add(b + i); tris.Add(b + n); tris.Add(b + 4 + n);
                    tris.Add(b + i); tris.Add(b + 4 + n); tris.Add(b + 4 + i);
                }
                else
                {
                    tris.Add(b + i); tris.Add(b + 4 + n); tris.Add(b + n);
                    tris.Add(b + i); tris.Add(b + 4 + i); tris.Add(b + 4 + n);
                }
            }
            // Wing tip cap
            if (side > 0)
            {
                tris.Add(b + 4); tris.Add(b + 5); tris.Add(b + 6);
                tris.Add(b + 4); tris.Add(b + 6); tris.Add(b + 7);
            }
            else
            {
                tris.Add(b + 4); tris.Add(b + 6); tris.Add(b + 5);
                tris.Add(b + 4); tris.Add(b + 7); tris.Add(b + 6);
            }
        }

        static void AddCylinder(List<Vector3> verts, List<int> tris, List<Color> cols, int segs, float z0, float z1, float r0, float r1, bool capStart, bool capEnd, Color col)
        {
            int b = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * r0, s * r0, z0)); cols.Add(col);
                verts.Add(new Vector3(c * r1, s * r1, z1)); cols.Add(col);
            }
            for (int i = 0; i < segs; i++)
            {
                int n = (i + 1) % segs;
                int i0 = b + i * 2, i1 = i0 + 1;
                int n0 = b + n * 2, n1 = n0 + 1;
                tris.Add(i0); tris.Add(n0); tris.Add(n1);
                tris.Add(i0); tris.Add(n1); tris.Add(i1);
            }
            if (capStart)
            {
                int c0 = verts.Count;
                verts.Add(new Vector3(0f, 0f, z0)); cols.Add(col);
                for (int i = 0; i < segs; i++)
                {
                    int n = (i + 1) % segs;
                    tris.Add(c0); tris.Add(b + n * 2); tris.Add(b + i * 2);
                }
            }
            if (capEnd)
            {
                int c1 = verts.Count;
                verts.Add(new Vector3(0f, 0f, z1)); cols.Add(col);
                for (int i = 0; i < segs; i++)
                {
                    int n = (i + 1) % segs;
                    tris.Add(c1); tris.Add(b + i * 2 + 1); tris.Add(b + n * 2 + 1);
                }
            }
        }

        static void AddDiamondSection(List<Vector3> verts, List<int> tris, List<Color> cols, float z0, float z1, float w0, float h0, float w1, float h1, Color col)
        {
            int b = verts.Count;
            verts.Add(new Vector3( w0,  0f, z0)); verts.Add(new Vector3( 0f,  h0, z0));
            verts.Add(new Vector3(-w0,  0f, z0)); verts.Add(new Vector3( 0f, -h0, z0));
            verts.Add(new Vector3( w1,  0f, z1)); verts.Add(new Vector3( 0f,  h1, z1));
            verts.Add(new Vector3(-w1,  0f, z1)); verts.Add(new Vector3( 0f, -h1, z1));
            for (int i = 0; i < 8; i++) cols.Add(col);
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                tris.Add(b + i); tris.Add(b + n); tris.Add(b + 4 + n);
                tris.Add(b + i); tris.Add(b + 4 + n); tris.Add(b + 4 + i);
            }
        }

        static void AddDiamondTip(List<Vector3> verts, List<int> tris, List<Color> cols, float z0, float zTip, float w0, float h0, Color col)
        {
            int b = verts.Count;
            verts.Add(new Vector3( w0,  0f, z0)); verts.Add(new Vector3( 0f,  h0, z0));
            verts.Add(new Vector3(-w0,  0f, z0)); verts.Add(new Vector3( 0f, -h0, z0));
            int tip = verts.Count;
            verts.Add(new Vector3(0f, 0f, zTip));
            for (int i = 0; i < 5; i++) cols.Add(col);
            bool forward = zTip >= z0;
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                if (forward) { tris.Add(b + i); tris.Add(b + n); tris.Add(tip); }
                else { tris.Add(b + i); tris.Add(tip); tris.Add(b + n); }
            }
        }

        static void AddBox(List<Vector3> verts, List<int> tris, List<Color> cols, Vector3 center, Vector3 size, Color col)
        {
            var h = size * 0.5f;
            int b = verts.Count;
            verts.Add(center + new Vector3(-h.x, -h.y, -h.z));
            verts.Add(center + new Vector3( h.x, -h.y, -h.z));
            verts.Add(center + new Vector3( h.x,  h.y, -h.z));
            verts.Add(center + new Vector3(-h.x,  h.y, -h.z));
            verts.Add(center + new Vector3(-h.x, -h.y,  h.z));
            verts.Add(center + new Vector3( h.x, -h.y,  h.z));
            verts.Add(center + new Vector3( h.x,  h.y,  h.z));
            verts.Add(center + new Vector3(-h.x,  h.y,  h.z));
            for (int i = 0; i < 8; i++) cols.Add(col);
            int[] idx =
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5,
                3, 7, 6, 3, 6, 2,
                0, 1, 5, 0, 5, 4,
            };
            for (int i = 0; i < idx.Length; i++) tris.Add(b + idx[i]);
        }
    }
}
