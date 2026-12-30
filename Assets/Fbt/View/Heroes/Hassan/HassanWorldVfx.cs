using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Shared GPU meshes, materials, and per-instance 3D world rigs for Hassan of the Cursed Arm:
    /// Shaytan elongated demonic arm/tether (<c>T</c> / <c>R</c> / <c>G</c>), pulsing Ethereal Mirror-Heart orb
    /// above <c>attach_cursed_arm</c> (<c>wrist_r</c>), and dropped-cloak ring &amp; radial countdown timer (<c>D</c>).
    /// Disposes all <see cref="HideFlags.HideAndDontSave"/> assets on domain reload and <see cref="UnitViews.OnDestroy"/>.
    /// </summary>
    internal static class HassanWorldVfx
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int NoiseTexId = Shader.PropertyToID("_NoiseTex");
        static readonly int BeatId = Shader.PropertyToID("_Beat");
        static readonly int UrgencyId = Shader.PropertyToID("_Urgency");
        static readonly int SqueezeId = Shader.PropertyToID("_Squeeze");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        const string HeartShaderResource = "Vfx/Hassan/HassanHeart";
        const string HeartShaderName = "Fbt/HassanHeart";

        static Material sharedLineAlphaMat;
        static Material sharedLineAddMat;
        static Material sharedHeartMat;
        static Mesh sharedHeartMesh;
        static MaterialPropertyBlock sharedMpb;
        static bool reloadHooked;

        public static void PrewarmAssets() => EnsureAssets();

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload -= DisposeSharedAssets;
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static void EnsureAssets()
        {
            HookReload();
            if (sharedLineAlphaMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                sharedLineAlphaMat = CreateTransparentMaterial(sh, "HassanTendonAlphaMat", additive: false, queue: 3105);
                sharedLineAddMat = CreateTransparentMaterial(sh, "HassanTendonAddMat", additive: true, queue: 3112);
                if (sharedLineAlphaMat != null) VfxPlayer.EnqueueMaterialWarmup(sharedLineAlphaMat);
                if (sharedLineAddMat != null) VfxPlayer.EnqueueMaterialWarmup(sharedLineAddMat);
            }
            if (sharedHeartMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(HeartShaderResource, HeartShaderName, "Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    sharedHeartMat = new Material(sh) { name = "HassanAnatomicalHeartMat", hideFlags = HideFlags.HideAndDontSave };
                    var noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                    if (noise != null && sharedHeartMat.HasProperty(NoiseTexId))
                        sharedHeartMat.SetTexture(NoiseTexId, noise);
                    VfxPlayer.EnqueueMaterialWarmup(sharedHeartMat);
                }
            }
            if (sharedHeartMesh == null)
                sharedHeartMesh = BuildAnatomicalHeartMesh();
        }

        static Material CreateTransparentMaterial(Shader sh, string name, bool additive, int queue)
        {
            if (sh == null) return null;
            var mat = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
            SetMatColor(mat, Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.renderQueue = queue;
            return mat;
        }

        static void SetMatColor(Material mat, Color c)
        {
            if (mat == null) return;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedLineAlphaMat);
            ViewRuntimeUtils.DestroySafe(ref sharedLineAddMat);
            ViewRuntimeUtils.DestroySafe(ref sharedHeartMat);
            ViewRuntimeUtils.DestroySafe(ref sharedHeartMesh);
            sharedMpb = null;
        }

        /// <summary>
        /// Draws the realistic anatomical 3D human heart (asymmetric ventricles, tilted apex, aortic arch with
        /// 3 superior arterial trunks, pulmonary trunk, superior vena cava, and pulsing coronary grooves)
        /// hovering above Hassan's <c>wrist_r</c> palm or marking a Zabaniya victim.
        /// </summary>
        public static void DrawEtherealHeart(
            Vector3 worldPos,
            Quaternion baseRot,
            float clock,
            float urgency01,
            Camera cam = null,
            float squeeze01 = 0f,
            float scaleMult = 1f)
        {
            EnsureAssets();
            if (sharedHeartMesh == null || sharedHeartMat == null) return;

            sharedMpb ??= new MaterialPropertyBlock();

            // Accelerating double-beat systolic/diastolic cardiac pulse (frantic during crush squeeze)
            float freq = Mathf.Lerp(1.55f, 3.60f, Mathf.Clamp01(urgency01));
            if (squeeze01 > 0.01f) freq = Mathf.Lerp(freq, 6.4f, squeeze01);
            float phase = ViewRuntimeUtils.Frac(clock * freq);
            float systoleA = Mathf.Exp(-Mathf.Pow((phase - 0.12f) * 14f, 2f));
            float systoleB = 0.65f * Mathf.Exp(-Mathf.Pow((phase - 0.30f) * 16f, 2f));
            float beat = Mathf.Clamp01(systoleA + systoleB);

            float heartScale = 0.145f * Mathf.Max(0.25f, scaleMult) * Mathf.Lerp(1f, 1.08f, beat);
            // Tilt slightly backward (-14 deg X) so from the 55-deg top-down camera both the curved aortic arch
            // with 3 cut arterial branches AND the tapered apex + coronary arteries read unmistakably!
            Quaternion spin = baseRot * Quaternion.Euler(
                -14f + Mathf.Sin(clock * 2.1f) * 5f,
                clock * 36f,
                Mathf.Cos(clock * 1.7f) * 4f);

            sharedMpb.Clear();
            sharedMpb.SetFloat(BeatId, beat);
            sharedMpb.SetFloat(UrgencyId, Mathf.Clamp01(urgency01));
            sharedMpb.SetFloat(SqueezeId, Mathf.Clamp01(squeeze01));
            sharedMpb.SetFloat(ClockId, clock);
            sharedMpb.SetFloat(AlphaId, 1f);

            Graphics.DrawMesh(
                sharedHeartMesh,
                Matrix4x4.TRS(worldPos, spin, Vector3.one * heartScale),
                sharedHeartMat,
                0, cam, 0, sharedMpb, ShadowCastingMode.Off, false);
        }

        /// <summary>
        /// Builds a detailed anatomical human heart mesh: asymmetric muscular left/right ventricles tapering to a
        /// left-tilted apex, anterior interventricular sulcus, right/left atrial auricles, curved aortic arch with
        /// 3 superior branches (brachiocephalic, left common carotid, left subclavian), pulmonary trunk, and superior vena cava.
        /// Vertex colors encode: R=AO/crevice, G=vessel wall mask, B=coronary vein groove, A=atrial/upper mask.
        /// </summary>
        static Mesh BuildAnatomicalHeartMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>(1400);
            var uvs = new System.Collections.Generic.List<Vector2>(1400);
            var cols = new System.Collections.Generic.List<Color>(1400);
            var tris = new System.Collections.Generic.List<int>(6000);

            // 1. Asymmetric Muscular Ventricles + Base (tilted anatomical human organ, apex pointing left-down-forward)
            const int latSegs = 20;
            const int lonSegs = 28;
            int bodyStart = verts.Count;
            for (int iy = 0; iy <= latSegs; iy++)
            {
                float v = iy / (float)latSegs;       // 0 = top base, 1 = bottom apex
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int ix = 0; ix <= lonSegs; ix++)
                {
                    float u = ix / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    float cosT = Mathf.Cos(theta);
                    float sinT = Mathf.Sin(theta);

                    // Anatomical pear/conical ventricle profile: broad upper base, tapered apex
                    float yNorm = cosPhi; // +1 top .. -1 bottom
                    float lowerT = Mathf.Clamp01((-yNorm) * 0.92f);
                    float taper = Mathf.Lerp(1.0f, 0.34f, lowerT * lowerT);

                    float rx = 0.88f * taper;
                    float rz = 0.72f * taper;

                    // Left ventricle bulge (-X/+Z) & right ventricle anterior bulge (+X/+Z)
                    float leftVentricle = 0.14f * Mathf.Exp(-Mathf.Pow(cosT + 0.55f, 2f) * 2.2f) * sinPhi;
                    float rightVentricle = 0.10f * Mathf.Exp(-Mathf.Pow(cosT - 0.55f, 2f) * 2.5f) * sinPhi;

                    // Diagonal anterior interventricular sulcus (coronary groove running from upper-left to lower-right-front)
                    float sulcusLine = (cosT - 0.15f - yNorm * 0.32f);
                    float isFront = Mathf.Clamp01(sinT * 1.4f + 0.2f);
                    float sulcusDepth = Mathf.Exp(-sulcusLine * sulcusLine * 22f) * isFront * sinPhi;

                    // Coronary sulcus (horizontal groove between atria and ventricles near yNorm ~ 0.38)
                    float atrioGroove = Mathf.Exp(-Mathf.Pow((yNorm - 0.36f) * 6.5f, 2f)) * 0.08f;

                    float radialScale = 1.0f + leftVentricle + rightVentricle - sulcusDepth * 0.11f - atrioGroove;

                    // Characteristic anatomical lean: apex tilts to the left (-X) and slightly forward (+Z)
                    float apexShiftX = -0.34f * lowerT * lowerT;
                    float apexShiftZ = +0.16f * lowerT;

                    float x = sinPhi * cosT * rx * radialScale + apexShiftX;
                    float y = yNorm * 1.06f;
                    float z = sinPhi * sinT * rz * radialScale + apexShiftZ;

                    // Slight depression on top posterior base where vessels attach
                    if (yNorm > 0.55f)
                        y -= (yNorm - 0.55f) * 0.22f;

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));

                    float ao = Mathf.Clamp01(0.88f - sulcusDepth * 0.48f - atrioGroove * 2.5f - (yNorm < -0.5f ? 0.10f : 0f));
                    float grooveGlow = Mathf.Clamp01(sulcusDepth * 1.25f + atrioGroove * 5.0f);
                    float atriaMask = Mathf.SmoothStep(0.28f, 0.72f, yNorm);
                    cols.Add(new Color(ao, 0f, grooveGlow, atriaMask));
                }
            }
            AddGridTriangles(tris, bodyStart, latSegs, lonSegs);

            // 2. Right Atrial Auricle (meaty dark upper-right ear-like lobe)
            int rightAuricleStart = verts.Count;
            AddOrganicBulb(verts, uvs, cols, tris,
                center: new Vector3(0.58f, 0.50f, 0.22f),
                radii: new Vector3(0.34f, 0.30f, 0.27f),
                color: new Color(0.76f, 0.12f, 0.08f, 1.0f));

            // 3. Left Atrial Auricle (upper-left posterior-side lobe)
            int leftAuricleStart = verts.Count;
            AddOrganicBulb(verts, uvs, cols, tris,
                center: new Vector3(-0.56f, 0.54f, -0.04f),
                radii: new Vector3(0.30f, 0.26f, 0.25f),
                color: new Color(0.74f, 0.12f, 0.08f, 1.0f));

            // 4. Prominent Curved Aortic Arch (thick ruby-scarlet artery arching boldly up and back-left, G = 1.0)
            Vector3[] aortaPts =
            {
                new Vector3( 0.04f, 0.52f,  0.04f),
                new Vector3( 0.14f, 1.02f,  0.06f),
                new Vector3( 0.06f, 1.48f, -0.02f),
                new Vector3(-0.18f, 1.64f, -0.14f),
                new Vector3(-0.42f, 1.48f, -0.28f),
                new Vector3(-0.44f, 0.96f, -0.36f),
            };
            AddTubeVessel(verts, uvs, cols, tris, aortaPts, r0: 0.24f, r1: 0.18f, radialSegs: 14,
                color: new Color(0.92f, 1.0f, 0.05f, 0.5f), hollowOpenEnd: true);

            // 4b. Three iconic severed superior arterial branches rising from top of the Aortic Arch
            AddTubeVessel(verts, uvs, cols, tris,
                new[] { new Vector3(0.09f, 1.44f, 0.01f), new Vector3(0.19f, 1.84f, 0.05f), new Vector3(0.24f, 2.04f, 0.06f) },
                r0: 0.095f, r1: 0.078f, radialSegs: 10, color: new Color(0.95f, 1.0f, 0.04f, 0.3f), hollowOpenEnd: true);
            AddTubeVessel(verts, uvs, cols, tris,
                new[] { new Vector3(-0.08f, 1.58f, -0.08f), new Vector3(-0.10f, 1.94f, -0.10f), new Vector3(-0.11f, 2.12f, -0.11f) },
                r0: 0.082f, r1: 0.068f, radialSegs: 10, color: new Color(0.95f, 1.0f, 0.04f, 0.3f), hollowOpenEnd: true);
            AddTubeVessel(verts, uvs, cols, tris,
                new[] { new Vector3(-0.26f, 1.54f, -0.19f), new Vector3(-0.35f, 1.88f, -0.24f), new Vector3(-0.40f, 2.04f, -0.28f) },
                r0: 0.078f, r1: 0.064f, radialSegs: 10, color: new Color(0.95f, 1.0f, 0.04f, 0.3f), hollowOpenEnd: true);

            // 5. Pulmonary Trunk (dark bluish-plum venous trunk crossing in front of aorta root and splitting left, G = 0.50)
            AddTubeVessel(verts, uvs, cols, tris,
                new[]
                {
                    new Vector3( 0.16f, 0.44f, 0.36f),
                    new Vector3(-0.04f, 0.90f, 0.40f),
                    new Vector3(-0.32f, 1.18f, 0.26f),
                    new Vector3(-0.68f, 1.24f, 0.10f),
                },
                r0: 0.21f, r1: 0.15f, radialSegs: 12, color: new Color(0.86f, 0.50f, 0.06f, 0.6f), hollowOpenEnd: true);

            // 6. Superior Vena Cava (tall vertical dark bluish-plum venous trunk on upper-right, G = 0.50)
            AddTubeVessel(verts, uvs, cols, tris,
                new[]
                {
                    new Vector3(0.50f, 0.54f, -0.02f),
                    new Vector3(0.54f, 1.12f, -0.04f),
                    new Vector3(0.52f, 1.76f, -0.04f),
                },
                r0: 0.20f, r1: 0.18f, radialSegs: 12, color: new Color(0.82f, 0.50f, 0.06f, 0.8f), hollowOpenEnd: true);

            // 7. Surface Anterior Interventricular Coronary Artery + Diagonal Branch hugging the outer front wall cleanly
            AddTubeVessel(verts, uvs, cols, tris,
                new[]
                {
                    new Vector3( 0.08f,  0.50f, 0.62f),
                    new Vector3( 0.04f,  0.22f, 0.74f),
                    new Vector3(-0.04f, -0.14f, 0.72f),
                    new Vector3(-0.16f, -0.52f, 0.56f),
                    new Vector3(-0.26f, -0.84f, 0.32f),
                },
                r0: 0.046f, r1: 0.022f, radialSegs: 6, color: new Color(0.85f, 0.50f, 0.95f, 0.1f), hollowOpenEnd: false);
            AddTubeVessel(verts, uvs, cols, tris,
                new[]
                {
                    new Vector3( 0.02f,  0.16f, 0.74f),
                    new Vector3(-0.24f,  0.02f, 0.70f),
                    new Vector3(-0.48f, -0.20f, 0.54f),
                    new Vector3(-0.56f, -0.44f, 0.34f),
                },
                r0: 0.036f, r1: 0.016f, radialSegs: 6, color: new Color(0.85f, 0.50f, 0.90f, 0.1f), hollowOpenEnd: false);

            var mesh = new Mesh { name = "FbtHassanAnatomicalHeart", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            // Weld seam normals across ix==0 and ix==lonSegs on ventricles & auricles so there is ZERO vertical seam line!
            var normals = mesh.normals;
            WeldGridSeamNormals(normals, bodyStart, latSegs, lonSegs);
            WeldGridSeamNormals(normals, rightAuricleStart, 8, 12);
            WeldGridSeamNormals(normals, leftAuricleStart, 8, 12);
            mesh.SetNormals(normals);

            mesh.RecalculateBounds();
            return mesh;
        }

        static void WeldGridSeamNormals(Vector3[] normals, int baseIdx, int rows, int cols)
        {
            int stride = cols + 1;
            for (int r = 0; r <= rows; r++)
            {
                int i0 = baseIdx + r * stride;
                int i1 = i0 + cols;
                Vector3 avg = normals[i0] + normals[i1];
                if (avg.sqrMagnitude > 1e-6f)
                {
                    avg.Normalize();
                    normals[i0] = avg;
                    normals[i1] = avg;
                }
            }
        }

        static void AddGridTriangles(System.Collections.Generic.List<int> tris, int baseIdx, int rows, int cols)
        {
            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int a = baseIdx + r * stride + c;
                    int b = a + 1;
                    int d = a + stride;
                    int e = d + 1;
                    tris.Add(a); tris.Add(b); tris.Add(d);
                    tris.Add(b); tris.Add(e); tris.Add(d);
                }
            }
        }

        static void AddOrganicBulb(
            System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<Vector2> uvs,
            System.Collections.Generic.List<Color> cols,
            System.Collections.Generic.List<int> tris,
            Vector3 center,
            Vector3 radii,
            Color color)
        {
            const int lat = 8, lon = 12;
            int baseIdx = verts.Count;
            for (int iy = 0; iy <= lat; iy++)
            {
                float v = iy / (float)lat;
                float phi = v * Mathf.PI;
                for (int ix = 0; ix <= lon; ix++)
                {
                    float u = ix / (float)lon;
                    float th = u * Mathf.PI * 2f;
                    Vector3 d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    verts.Add(center + Vector3.Scale(d, radii));
                    uvs.Add(new Vector2(u, v));
                    cols.Add(color);
                }
            }
            AddGridTriangles(tris, baseIdx, lat, lon);
        }

        static void AddTubeVessel(
            System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<Vector2> uvs,
            System.Collections.Generic.List<Color> cols,
            System.Collections.Generic.List<int> tris,
            Vector3[] path,
            float r0,
            float r1,
            int radialSegs,
            Color color,
            bool hollowOpenEnd)
        {
            if (path == null || path.Length < 2) return;
            int baseIdx = verts.Count;
            int rings = path.Length;

            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)(rings - 1);
                float r = Mathf.Lerp(r0, r1, t);
                Vector3 tangent = i == 0
                    ? (path[1] - path[0]).normalized
                    : (i == rings - 1 ? (path[i] - path[i - 1]).normalized : (path[i + 1] - path[i - 1]).normalized);
                Vector3 refUp = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(refUp, tangent).normalized;
                Vector3 up = Vector3.Cross(tangent, right).normalized;

                // Slight flared wall lip at open severed arterial/venous ends
                if (hollowOpenEnd && i == rings - 1) r *= 1.07f;

                for (int j = 0; j <= radialSegs; j++)
                {
                    float u = j / (float)radialSegs;
                    float a = u * Mathf.PI * 2f;
                    Vector3 offset = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
                    verts.Add(path[i] + offset);
                    uvs.Add(new Vector2(u, t));
                    float tipDarken = (hollowOpenEnd && i == rings - 1) ? 0.85f : 1.0f;
                    cols.Add(new Color(color.r * tipDarken, color.g, color.b, color.a));
                }
            }
            AddGridTriangles(tris, baseIdx, rings - 1, radialSegs);

            if (hollowOpenEnd)
            {
                // Thick cut-vessel rim bevel + recessed black-crimson lumen cavity so severed ends look unmistakably hollow!
                int rimStart = baseIdx + (rings - 1) * (radialSegs + 1);
                Vector3 lastDir = (path[rings - 1] - path[rings - 2]).normalized;
                Vector3 refUp = Mathf.Abs(Vector3.Dot(lastDir, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(refUp, lastDir).normalized;
                Vector3 up = Vector3.Cross(lastDir, right).normalized;

                int innerRimStart = verts.Count;
                float innerR = r1 * 0.68f;
                for (int j = 0; j <= radialSegs; j++)
                {
                    float u = j / (float)radialSegs;
                    float a = u * Mathf.PI * 2f;
                    Vector3 offset = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * innerR;
                    verts.Add(path[rings - 1] + offset - lastDir * (r1 * 0.14f));
                    uvs.Add(new Vector2(u, 1f));
                    cols.Add(new Color(0.05f, color.g, 0f, color.a));
                }
                for (int j = 0; j < radialSegs; j++)
                {
                    int o0 = rimStart + j, o1 = o0 + 1;
                    int i0 = innerRimStart + j, i1 = i0 + 1;
                    tris.Add(o0); tris.Add(o1); tris.Add(i0);
                    tris.Add(o1); tris.Add(i1); tris.Add(i0);
                }

                int centerIdx = verts.Count;
                verts.Add(path[rings - 1] - lastDir * (r1 * 0.58f));
                uvs.Add(new Vector2(0.5f, 1f));
                cols.Add(new Color(0.02f, 0f, 0f, color.a));
                for (int j = 0; j < radialSegs; j++)
                {
                    tris.Add(innerRimStart + j);
                    tris.Add(innerRimStart + j + 1);
                    tris.Add(centerIdx);
                }
            }
        }

        /// <summary>
        /// Per-Hassan runtime rig holding pooled <see cref="LineRenderer"/>s for the elongated Shaytan arm/Zabaniya
        /// arterial tether and dropped-cloak radius/timer rings (<c>D</c>).
        /// </summary>
        internal sealed class InstanceRig
        {
            const int ArmSegments = 14;
            const int RingSegments = 36;
            const int SandRingSegments = 56;
            const int TimerArcMaxPoints = 37;
            const float TimerArcRadiusMeters = 1.04f;

            static readonly string[] TenthLabels = BuildTenthLabels();

            static string[] BuildTenthLabels()
            {
                var arr = new string[101];
                for (int i = 0; i < arr.Length; i++)
                    arr[i] = (i * 0.1f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                return arr;
            }

            GameObject hostGo;
            LineRenderer outerTendon;
            LineRenderer innerVein;
            LineRenderer cloakRing;
            LineRenderer sandCloudRing;
            LineRenderer cloakTimerTrack;
            LineRenderer cloakTimerArc;
            Transform cloakTimerLabelRoot;
            TextMesh cloakTimerText;
            TextMesh cloakTimerShadow;
            int lastTimerTenths = -1;

            void EnsureHost()
            {
                EnsureAssets();
                if (hostGo != null) return;
                hostGo = new GameObject("HassanWorldVfxRig") { hideFlags = HideFlags.HideAndDontSave };
                outerTendon = CreateLine("ShaytanTendonOuter", ArmSegments, sharedLineAlphaMat, loop: false);
                innerVein = CreateLine("ShaytanVeinInner", ArmSegments, sharedLineAddMat, loop: false);
                cloakRing = CreateLine("DroppedCloakRing", RingSegments, sharedLineAlphaMat, loop: true);
                sandCloudRing = CreateLine("SandCloudPerimeterRing", SandRingSegments, sharedLineAlphaMat, loop: true);
                cloakTimerTrack = CreateLine("DroppedCloakTimerTrack", RingSegments, sharedLineAlphaMat, loop: true);
                cloakTimerArc = CreateLine("DroppedCloakTimerArc", TimerArcMaxPoints, sharedLineAlphaMat, loop: false);
                CreateCloakTimerLabel();
                HideAll();
            }

            void CreateCloakTimerLabel()
            {
                var root = new GameObject("DroppedCloakTimerLabel") { hideFlags = HideFlags.HideAndDontSave };
                root.transform.SetParent(hostGo.transform, worldPositionStays: false);
                cloakTimerLabelRoot = root.transform;

                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                cloakTimerShadow = CreateTimerTextChild(root.transform, "Shadow", font, new Vector3(0.032f, -0.032f, 0.02f), new Color(0.03f, 0.04f, 0.07f, 0.92f), 4000);
                cloakTimerText = CreateTimerTextChild(root.transform, "Text", font, Vector3.zero, Color.white, 4001);
                root.SetActive(false);
            }

            static TextMesh CreateTimerTextChild(Transform parent, string name, Font font, Vector3 localOffset, Color color, int queue)
            {
                var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(parent, worldPositionStays: false);
                go.transform.localPosition = localOffset;
                var tm = go.AddComponent<TextMesh>();
                if (font != null) tm.font = font;
                tm.fontSize = 48;
                tm.fontStyle = FontStyle.Bold;
                tm.characterSize = 0.095f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = color;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    if (font != null && font.material != null)
                    {
                        mr.sharedMaterial = font.material;
                        mr.sortingOrder = queue - 4000;
                    }
                }
                return tm;
            }

            LineRenderer CreateLine(string name, int count, Material mat, bool loop)
            {
                var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(hostGo.transform, worldPositionStays: false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = loop;
                lr.positionCount = count;
                lr.sharedMaterial = mat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.lightProbeUsage = LightProbeUsage.Off;
                lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                lr.numCapVertices = 4;
                lr.numCornerVertices = 3;
                lr.textureMode = LineTextureMode.Stretch;
                lr.enabled = false;
                return lr;
            }

            public void UpdateArmOrTether(
                bool active,
                Vector3 fromPalm,
                Vector3 toTarget,
                bool isZabaniyaTether,
                float clock,
                float urgency01)
            {
                if (!active)
                {
                    if (outerTendon != null) outerTendon.enabled = false;
                    if (innerVein != null) innerVein.enabled = false;
                    return;
                }
                EnsureHost();
                if (outerTendon == null || innerVein == null) return;

                outerTendon.enabled = true;
                innerVein.enabled = true;

                Vector3 chord = toTarget - fromPalm;
                float dist = chord.magnitude;
                Vector3 dir = dist > 1e-4f ? chord / dist : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                else side.Normalize();

                if (isZabaniyaTether)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(clock * Mathf.Lerp(9f, 20f, urgency01));
                    outerTendon.startWidth = 0.085f;
                    outerTendon.endWidth = 0.055f;
                    outerTendon.startColor = new Color(0.16f, 0.02f, 0.05f, 0.90f);
                    outerTendon.endColor = new Color(0.24f, 0.03f, 0.08f, 0.78f);

                    innerVein.startWidth = Mathf.Lerp(0.032f, 0.058f, pulse);
                    innerVein.endWidth = Mathf.Lerp(0.022f, 0.044f, pulse);
                    Color veinBright = Color.Lerp(
                        new Color(0.92f, 0.10f, 0.24f, 0.85f),
                        new Color(1.00f, 0.36f, 0.44f, 0.98f),
                        pulse);
                    innerVein.startColor = veinBright;
                    innerVein.endColor = new Color(veinBright.r, veinBright.g, veinBright.b, 0.75f);

                    float sag = Mathf.Clamp(dist * 0.09f, 0.08f, 0.48f);
                    for (int i = 0; i < ArmSegments; i++)
                    {
                        float t = i / (float)(ArmSegments - 1);
                        float envelope = Mathf.Sin(t * Mathf.PI);
                        float wave = Mathf.Sin(t * 9.5f - clock * 14f) * 0.045f * envelope;
                        Vector3 p = Vector3.Lerp(fromPalm, toTarget, t)
                            + Vector3.down * (sag * envelope * 0.45f)
                            + side * wave;
                        outerTendon.SetPosition(i, p);
                        innerVein.SetPosition(i, p);
                    }
                }
                else
                {
                    // Elongated physical Shaytan demonic arm (HassanT): thick dark-flesh limb + glowing crimson tendon
                    outerTendon.startWidth = 0.145f;
                    outerTendon.endWidth = 0.195f;
                    outerTendon.startColor = new Color(0.18f, 0.04f, 0.07f, 0.96f);
                    outerTendon.endColor = new Color(0.32f, 0.05f, 0.10f, 0.98f);

                    innerVein.startWidth = 0.052f;
                    innerVein.endWidth = 0.078f;
                    innerVein.startColor = new Color(0.95f, 0.14f, 0.26f, 0.88f);
                    innerVein.endColor = new Color(1.00f, 0.28f, 0.38f, 0.96f);

                    float whip = Mathf.Clamp(dist * 0.06f, 0.04f, 0.28f);
                    for (int i = 0; i < ArmSegments; i++)
                    {
                        float t = i / (float)(ArmSegments - 1);
                        float arc = Mathf.Sin(t * Mathf.PI);
                        Vector3 p = Vector3.Lerp(fromPalm, toTarget, t)
                            + Vector3.up * (whip * arc * 0.55f)
                            + side * (Mathf.Sin(t * 6.2f - clock * 18f) * whip * 0.32f * arc);
                        outerTendon.SetPosition(i, p);
                        innerVein.SetPosition(i, p);
                    }
                }
            }

            public void UpdateSandCloudRing(bool active, Vector3 centerWorld, float radiusMeters, float remaining, float totalDuration, bool allyViewer, float clock)
            {
                if (!active || radiusMeters <= 0.1f || remaining <= 1e-3f)
                {
                    if (sandCloudRing != null) sandCloudRing.enabled = false;
                    return;
                }
                EnsureHost();
                if (sandCloudRing == null) return;

                sandCloudRing.enabled = true;
                float fadeIn = totalDuration > 0.1f ? Mathf.Clamp01((totalDuration - remaining) / 0.25f) : 1f;
                float fadeOut = Mathf.Clamp01(remaining / 0.70f);
                float alphaEnv = fadeIn * fadeOut;
                float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 2.6f);

                sandCloudRing.widthMultiplier = allyViewer ? 0.115f : 0.095f;
                Color baseCol = allyViewer
                    ? Color.Lerp(new Color(0.86f, 0.70f, 0.36f, 0.44f), new Color(0.96f, 0.82f, 0.48f, 0.62f), pulse)
                    : Color.Lerp(new Color(0.88f, 0.52f, 0.28f, 0.36f), new Color(0.96f, 0.62f, 0.34f, 0.52f), pulse);
                baseCol.a *= alphaEnv;
                sandCloudRing.startColor = baseCol;
                sandCloudRing.endColor = baseCol;

                for (int i = 0; i < SandRingSegments; i++)
                {
                    float a = (i / (float)SandRingSegments) * Mathf.PI * 2f;
                    float wx = centerWorld.x + Mathf.Cos(a) * radiusMeters;
                    float wz = centerWorld.z + Mathf.Sin(a) * radiusMeters;
                    float wy = WorldScale.GroundY(wx, wz) + 0.07f;
                    sandCloudRing.SetPosition(i, new Vector3(wx, wy, wz));
                }
            }

            public void UpdateCloakRing(bool active, Vector3 centerWorld, float radiusMeters, bool hiding, bool empowered, float clock)
            {
                if (!active || radiusMeters <= 0.05f)
                {
                    if (cloakRing != null) cloakRing.enabled = false;
                    return;
                }
                EnsureHost();
                if (cloakRing == null) return;

                cloakRing.enabled = true;
                float pulse = 0.5f + 0.5f * Mathf.Sin(clock * (hiding ? 5.5f : 3.2f));
                cloakRing.widthMultiplier = hiding ? 0.075f : (empowered ? 0.065f : 0.042f);
                Color c = hiding
                    ? Color.Lerp(new Color(0.32f, 0.82f, 0.96f, 0.55f), new Color(0.62f, 0.96f, 1.00f, 0.85f), pulse)
                    : (empowered
                        ? Color.Lerp(new Color(0.30f, 0.86f, 0.62f, 0.45f), new Color(0.54f, 0.98f, 0.78f, 0.78f), pulse)
                        : new Color(0.62f, 0.72f, 0.82f, 0.28f));
                cloakRing.startColor = c;
                cloakRing.endColor = c;

                for (int i = 0; i < RingSegments; i++)
                {
                    float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                    float wx = centerWorld.x + Mathf.Cos(a) * radiusMeters;
                    float wz = centerWorld.z + Mathf.Sin(a) * radiusMeters;
                    float wy = WorldScale.GroundY(wx, wz) + 0.055f;
                    cloakRing.SetPosition(i, new Vector3(wx, wy, wz));
                }
            }

            public void UpdateCloakTimer(bool active, Vector3 centerWorld, float remaining, float totalDuration, float clock, Camera cam = null)
            {
                if (!active || remaining <= 1e-3f || totalDuration <= 1e-3f)
                {
                    if (cloakTimerTrack != null) cloakTimerTrack.enabled = false;
                    if (cloakTimerArc != null) cloakTimerArc.enabled = false;
                    if (cloakTimerLabelRoot != null && cloakTimerLabelRoot.gameObject.activeSelf)
                        cloakTimerLabelRoot.gameObject.SetActive(false);
                    return;
                }
                EnsureHost();
                if (cloakTimerTrack == null || cloakTimerArc == null) return;

                float frac = Mathf.Clamp01(remaining / totalDuration);
                bool urgent = remaining <= 1.5f;
                float pulse = urgent ? (0.5f + 0.5f * Mathf.Sin(clock * 14f)) : 0f;

                // Color ramp: crisp bone-silver -> warm desert amber -> pulsing crimson under 1.5 s.
                Color arcCol = remaining <= 1.5f
                    ? Color.Lerp(new Color(0.95f, 0.28f, 0.34f, 0.96f), new Color(1.00f, 0.62f, 0.56f, 1.00f), pulse)
                    : (remaining <= 3.0f
                        ? Color.Lerp(new Color(0.96f, 0.66f, 0.22f, 0.94f), new Color(0.95f, 0.88f, 0.66f, 0.92f), (remaining - 1.5f) / 1.5f)
                        : new Color(0.88f, 0.93f, 0.98f, 0.90f));

                // 1. Dark subtle circular track directly around the cloak for day/night contrast.
                cloakTimerTrack.enabled = true;
                cloakTimerTrack.widthMultiplier = 0.080f;
                var trackCol = new Color(0.06f, 0.08f, 0.12f, 0.58f);
                cloakTimerTrack.startColor = trackCol;
                cloakTimerTrack.endColor = trackCol;
                for (int i = 0; i < RingSegments; i++)
                {
                    float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                    float wx = centerWorld.x + Mathf.Sin(a) * TimerArcRadiusMeters;
                    float wz = centerWorld.z + Mathf.Cos(a) * TimerArcRadiusMeters;
                    float wy = WorldScale.GroundY(wx, wz) + 0.052f;
                    cloakTimerTrack.SetPosition(i, new Vector3(wx, wy, wz));
                }

                // 2. Clockwise shrinking radial countdown arc (12 o'clock -> 0).
                int pts = Mathf.Clamp(Mathf.CeilToInt(frac * (TimerArcMaxPoints - 1)) + 1, 2, TimerArcMaxPoints);
                cloakTimerArc.enabled = true;
                cloakTimerArc.positionCount = pts;
                cloakTimerArc.widthMultiplier = urgent ? Mathf.Lerp(0.105f, 0.135f, pulse) : 0.100f;
                cloakTimerArc.startColor = arcCol;
                cloakTimerArc.endColor = arcCol;
                float sweepRad = frac * Mathf.PI * 2f;
                for (int i = 0; i < pts; i++)
                {
                    float t = i / (float)(pts - 1);
                    float a = t * sweepRad;
                    float wx = centerWorld.x + Mathf.Sin(a) * TimerArcRadiusMeters;
                    float wz = centerWorld.z + Mathf.Cos(a) * TimerArcRadiusMeters;
                    float wy = WorldScale.GroundY(wx, wz) + 0.068f;
                    cloakTimerArc.SetPosition(i, new Vector3(wx, wy, wz));
                }

                // 3. Billboard countdown number floating right above the cloak (0 GC string table).
                if (cloakTimerLabelRoot != null && cloakTimerText != null)
                {
                    if (!cloakTimerLabelRoot.gameObject.activeSelf)
                        cloakTimerLabelRoot.gameObject.SetActive(true);
                    int tenths = Mathf.Clamp(Mathf.CeilToInt(remaining * 10f), 0, TenthLabels.Length - 1);
                    if (tenths != lastTimerTenths)
                    {
                        lastTimerTenths = tenths;
                        string s = TenthLabels[tenths];
                        cloakTimerText.text = s;
                        if (cloakTimerShadow != null) cloakTimerShadow.text = s;
                    }
                    cloakTimerText.color = arcCol;
                    float scale = urgent ? Mathf.Lerp(1.04f, 1.18f, pulse) : 1.0f;
                    cloakTimerLabelRoot.localScale = Vector3.one * scale;
                    cloakTimerLabelRoot.position = centerWorld + Vector3.up * 0.96f;

                    var activeCam = cam != null ? cam : Camera.main;
                    if (activeCam != null)
                        cloakTimerLabelRoot.rotation = activeCam.transform.rotation;
                }
            }

            public void HideAll()
            {
                if (outerTendon != null) outerTendon.enabled = false;
                if (innerVein != null) innerVein.enabled = false;
                if (cloakRing != null) cloakRing.enabled = false;
                if (sandCloudRing != null) sandCloudRing.enabled = false;
                if (cloakTimerTrack != null) cloakTimerTrack.enabled = false;
                if (cloakTimerArc != null) cloakTimerArc.enabled = false;
                if (cloakTimerLabelRoot != null && cloakTimerLabelRoot.gameObject.activeSelf)
                    cloakTimerLabelRoot.gameObject.SetActive(false);
            }

            public void Dispose()
            {
                outerTendon = null;
                innerVein = null;
                cloakRing = null;
                sandCloudRing = null;
                cloakTimerTrack = null;
                cloakTimerArc = null;
                cloakTimerLabelRoot = null;
                cloakTimerText = null;
                cloakTimerShadow = null;
                lastTimerTenths = -1;
                ViewRuntimeUtils.DestroySafe(ref hostGo);
            }
        }
    }
}
