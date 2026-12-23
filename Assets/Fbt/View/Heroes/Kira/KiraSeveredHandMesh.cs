using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Procedural 3D articulated crawling severed left hand for Yoshikage Kira's Yellow 8 talent
    /// (<see cref="Core.KiraTalents.SeveredHand"/> — "Отрезать руку!").
    /// Renders an arched palm, Kira's violet suit sleeve cuff + white shirt edge + pulsing crimson severed wrist,
    /// opposable left-hand thumb on the right (+X), and four 2-segment fingers with manicured nails scuttling forward
    /// in an alternating spider-gait cycle.
    /// </summary>
    internal static class KiraSeveredHandMesh
    {
        static readonly int IdEmissionColor = Shader.PropertyToID("_EmissionColor");

        static Mesh palmMesh;
        static Mesh phalanxMesh;
        static Mesh cuffMesh;
        static Mesh nailMesh;

        static Material skinMat;
        static Material nailMat;
        static Material suitMat;
        static Material shirtMat;
        static Material goldBtnMat;
        static Material stumpMat;

        static MaterialPropertyBlock stumpMpb;

        struct FingerSpec
        {
            public Vector3 Knuckle;
            public float YawDeg;
            public float ProxLen;
            public float ProxRad;
            public float DistLen;
            public float DistRad;
            public float Phase;
            public bool IsThumb;
        }

        // Left hand palm-down facing +Z: thumb sits on the right (+X), index -> pinky run +X -> -X.
        static readonly FingerSpec[] LeftHandDigits =
        {
            new FingerSpec { Knuckle = new Vector3( 0.112f, -0.012f, -0.012f), YawDeg =  46f, ProxLen = 0.118f, ProxRad = 0.030f, DistLen = 0.106f, DistRad = 0.025f, Phase = 0.00f, IsThumb = true },
            new FingerSpec { Knuckle = new Vector3( 0.086f,  0.003f,  0.122f), YawDeg =  11f, ProxLen = 0.142f, ProxRad = 0.025f, DistLen = 0.128f, DistRad = 0.021f, Phase = 2.15f, IsThumb = false },
            new FingerSpec { Knuckle = new Vector3( 0.024f,  0.007f,  0.134f), YawDeg =   2f, ProxLen = 0.158f, ProxRad = 0.026f, DistLen = 0.140f, DistRad = 0.022f, Phase = 4.25f, IsThumb = false },
            new FingerSpec { Knuckle = new Vector3(-0.036f,  0.004f,  0.126f), YawDeg =  -7f, ProxLen = 0.146f, ProxRad = 0.025f, DistLen = 0.128f, DistRad = 0.021f, Phase = 1.10f, IsThumb = false },
            new FingerSpec { Knuckle = new Vector3(-0.090f, -0.004f,  0.106f), YawDeg = -18f, ProxLen = 0.118f, ProxRad = 0.021f, DistLen = 0.104f, DistRad = 0.018f, Phase = 3.25f, IsThumb = false },
        };

        public static void PrewarmAssets()
        {
            EnsureAssets();
            if (skinMat != null) VfxPlayer.EnqueueMaterialWarmup(skinMat);
            if (suitMat != null) VfxPlayer.EnqueueMaterialWarmup(suitMat);
            if (stumpMat != null) VfxPlayer.EnqueueMaterialWarmup(stumpMat);
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref palmMesh);
            ViewRuntimeUtils.DestroySafe(ref phalanxMesh);
            ViewRuntimeUtils.DestroySafe(ref cuffMesh);
            ViewRuntimeUtils.DestroySafe(ref nailMesh);

            ViewRuntimeUtils.DestroySafe(ref skinMat);
            ViewRuntimeUtils.DestroySafe(ref nailMat);
            ViewRuntimeUtils.DestroySafe(ref suitMat);
            ViewRuntimeUtils.DestroySafe(ref shirtMat);
            ViewRuntimeUtils.DestroySafe(ref goldBtnMat);
            ViewRuntimeUtils.DestroySafe(ref stumpMat);
            stumpMpb = null;
        }

        public static void DrawCrawlingHand(
            Vector3 groundPos,
            Vector3 forward,
            bool isMoving,
            float clock,
            float pulse,
            float endFade,
            float triggerRadiusMeters)
        {
            EnsureAssets();
            if (palmMesh == null || skinMat == null) return;

            var cam = KiraWorldVfx.PreviewCamera;
            float fade = Mathf.Clamp01(endFade);
            if (fade <= 0.01f) return;

            Vector3 flatFwd = new Vector3(forward.x, 0f, forward.z);
            if (flatFwd.sqrMagnitude < 1e-4f)
                flatFwd = Vector3.forward;
            else
                flatFwd.Normalize();

            // Ground shadow + crimson proximity trigger ring so detonation radius reads cleanly.
            KiraWorldVfx.DrawGroundShadow(groundPos, 0.36f * fade, 0.52f * fade);
            KiraWorldVfx.DrawGroundRing(
                groundPos + Vector3.up * 0.035f,
                triggerRadiusMeters,
                0.88f,
                0f,
                0f,
                new Color(1.0f, 0.24f, 0.36f, (0.30f + 0.22f * pulse) * fade),
                KiraWorldVfx.InkCrimson);

            float gait = clock * (isMoving ? 15.5f : 4.2f);
            float bodyBob = isMoving
                ? 0.030f * Mathf.Sin(gait * 2.0f)
                : 0.008f * Mathf.Sin(gait);
            float bodyRollDeg = isMoving
                ? Mathf.Sin(gait) * 10.0f
                : Mathf.Sin(gait * 0.5f) * 2.2f;
            float bodyPitchDeg = isMoving
                ? 15.5f + Mathf.Cos(gait * 2.0f) * 4.5f
                : 13.5f;

            float scale = 1.32f * fade;
            Quaternion yawRot = Quaternion.LookRotation(flatFwd, Vector3.up);
            Quaternion rootRot = yawRot * Quaternion.Euler(bodyPitchDeg, 0f, bodyRollDeg);
            Vector3 rootPos = groundPos + Vector3.up * (0.21f * scale + bodyBob * scale);
            Matrix4x4 handM = Matrix4x4.TRS(rootPos, rootRot, Vector3.one * scale);

            // 1. Arched palm + wrist bridge.
            DrawPart(palmMesh, handM * Matrix4x4.TRS(new Vector3(0f, 0.006f, 0.015f), Quaternion.identity, new Vector3(0.245f, 0.084f, 0.255f)), skinMat, cam);
            DrawPart(phalanxMesh, handM * Matrix4x4.TRS(new Vector3(0f, 0.004f, -0.070f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.088f, 0.062f, 0.088f)), skinMat, cam);

            // 2. White dress-shirt cuff + Kira's signature royal-violet suit sleeve + gold cuff button.
            DrawPart(cuffMesh, handM * Matrix4x4.TRS(new Vector3(0f, 0.005f, -0.132f), Quaternion.identity, new Vector3(0.094f, 0.068f, 0.046f)), shirtMat, cam);
            DrawPart(cuffMesh, handM * Matrix4x4.TRS(new Vector3(0f, 0.007f, -0.168f), Quaternion.identity, new Vector3(0.112f, 0.082f, 0.098f)), suitMat, cam);
            if (KiraWorldVfx.SphereMesh != null && goldBtnMat != null)
            {
                DrawPart(KiraWorldVfx.SphereMesh, handM * Matrix4x4.TRS(new Vector3(-0.106f, 0.018f, -0.195f), Quaternion.identity, new Vector3(0.024f, 0.024f, 0.024f)), goldBtnMat, cam);
                DrawPart(KiraWorldVfx.SphereMesh, handM * Matrix4x4.TRS(new Vector3(-0.108f, 0.014f, -0.228f), Quaternion.identity, new Vector3(0.024f, 0.024f, 0.024f)), goldBtnMat, cam);
            }

            // 3. Pulsing crimson severed wrist cross-section (glows brighter as bomb pulses).
            if (stumpMpb == null) stumpMpb = new MaterialPropertyBlock();
            stumpMpb.SetColor(IdEmissionColor, Color.Lerp(new Color(0.85f, 0.08f, 0.22f, 1f), new Color(2.10f, 0.24f, 0.56f, 1f), pulse));
            Graphics.DrawMesh(
                cuffMesh,
                handM * Matrix4x4.TRS(new Vector3(0f, 0.007f, -0.258f), Quaternion.identity, new Vector3(0.090f, 0.066f, 0.020f)),
                stumpMat,
                0,
                cam,
                0,
                stumpMpb,
                ShadowCastingMode.Off,
                receiveShadows: false);

            Vector3 wristWorld = handM.MultiplyPoint3x4(new Vector3(0f, 0.01f, -0.28f));
            KiraWorldVfx.DrawGlint(
                wristWorld,
                Mathf.Lerp(0.16f, 0.28f, pulse) * fade,
                new Color(1.55f, 0.20f, 0.42f, (0.48f + 0.34f * pulse) * fade),
                roll: clock * 70f,
                cover: 0.45f,
                contrast: KiraWorldVfx.InkCrimson);

            // 4. Articulated left-hand thumb + 4 scuttling fingers + manicured nails.
            var jointMesh = KiraWorldVfx.SphereMesh;
            for (int i = 0; i < LeftHandDigits.Length; i++)
            {
                var f = LeftHandDigits[i];
                float wave = Mathf.Sin(gait + f.Phase);
                float lift = Mathf.Max(0f, wave);
                float stride = Mathf.Cos(gait + f.Phase);

                float proxPitch = isMoving
                    ? (f.IsThumb ? -10f - lift * 26f : -16f - lift * 30f)
                    : (f.IsThumb ? -6f - lift * 10f : -12f - lift * 14f);
                float yawSwing = isMoving ? stride * (f.IsThumb ? 14f : 7f) : 0f;
                float distBend = isMoving
                    ? (f.IsThumb ? 48f - lift * 16f : 66f - lift * 22f)
                    : (f.IsThumb ? 44f - lift * 8f : 62f - lift * 10f);

                Quaternion proxRot = Quaternion.Euler(proxPitch, f.YawDeg + yawSwing, 0f);
                Matrix4x4 proxBase = handM * Matrix4x4.TRS(f.Knuckle, proxRot, Vector3.one);

                // Knuckle joint cap + proximal phalanx.
                if (jointMesh != null)
                    DrawPart(jointMesh, proxBase * Matrix4x4.Scale(Vector3.one * (f.ProxRad * 2.08f)), skinMat, cam);
                DrawPart(phalanxMesh, proxBase * Matrix4x4.Scale(new Vector3(f.ProxRad, f.ProxRad * 0.92f, f.ProxLen)), skinMat, cam);

                // PIP joint + distal phalanx curling down to claw the ground.
                Matrix4x4 distBase = proxBase * Matrix4x4.TRS(new Vector3(0f, 0f, f.ProxLen), Quaternion.Euler(distBend, 0f, 0f), Vector3.one);
                if (jointMesh != null)
                    DrawPart(jointMesh, distBase * Matrix4x4.Scale(Vector3.one * (f.DistRad * 2.04f)), skinMat, cam);
                DrawPart(phalanxMesh, distBase * Matrix4x4.Scale(new Vector3(f.DistRad, f.DistRad * 0.90f, f.DistLen)), skinMat, cam);

                // Fingertip pad + manicured fingernail on dorsal tip.
                Matrix4x4 tipBase = distBase * Matrix4x4.TRS(new Vector3(0f, 0f, f.DistLen), Quaternion.identity, Vector3.one);
                if (jointMesh != null)
                    DrawPart(jointMesh, tipBase * Matrix4x4.Scale(Vector3.one * (f.DistRad * 1.65f)), skinMat, cam);
                if (nailMesh != null && nailMat != null)
                {
                    DrawPart(
                        nailMesh,
                        distBase * Matrix4x4.TRS(new Vector3(0f, f.DistRad * 0.72f, f.DistLen * 0.80f), Quaternion.Euler(8f, 0f, 0f), new Vector3(f.DistRad * 1.35f, f.DistRad * 0.42f, f.DistLen * 0.36f)),
                        nailMat,
                        cam);
                }
            }
        }

        static void DrawPart(Mesh mesh, Matrix4x4 matrix, Material mat, Camera cam)
        {
            if (mesh == null || mat == null) return;
            Graphics.DrawMesh(mesh, matrix, mat, 0, cam, 0, null, ShadowCastingMode.On, receiveShadows: true);
        }

        static void EnsureAssets()
        {
            if (palmMesh == null) palmMesh = BuildArchedPalmMesh();
            if (phalanxMesh == null) phalanxMesh = BuildTaperedCylinderZ("FbtKiraHandPhalanx", 10, 1.0f, 0.80f, forwardSign: 1f);
            if (cuffMesh == null) cuffMesh = BuildTaperedCylinderZ("FbtKiraHandCuff", 14, 1.0f, 1.04f, forwardSign: -1f);
            if (nailMesh == null) nailMesh = BuildNailMesh();

            if (skinMat == null) skinMat = CreateLitMaterial("FbtKiraHandSkinMat", new Color(0.92f, 0.80f, 0.72f, 1f), smoothness: 0.32f, metallic: 0.0f);
            if (nailMat == null) nailMat = CreateLitMaterial("FbtKiraHandNailMat", new Color(0.98f, 0.94f, 0.91f, 1f), smoothness: 0.70f, metallic: 0.0f);
            if (suitMat == null) suitMat = CreateLitMaterial("FbtKiraHandSuitMat", new Color(0.32f, 0.17f, 0.46f, 1f), smoothness: 0.18f, metallic: 0.06f);
            if (shirtMat == null) shirtMat = CreateLitMaterial("FbtKiraHandShirtMat", new Color(0.94f, 0.92f, 0.96f, 1f), smoothness: 0.24f, metallic: 0.0f);
            if (goldBtnMat == null) goldBtnMat = CreateLitMaterial("FbtKiraHandGoldBtnMat", new Color(0.92f, 0.74f, 0.24f, 1f), smoothness: 0.78f, metallic: 0.75f);
            if (stumpMat == null)
            {
                stumpMat = CreateLitMaterial("FbtKiraHandStumpMat", new Color(0.68f, 0.07f, 0.20f, 1f), smoothness: 0.56f, metallic: 0.05f);
                if (stumpMat != null)
                {
                    stumpMat.EnableKeyword("_EMISSION");
                    stumpMat.SetColor(IdEmissionColor, new Color(1.35f, 0.14f, 0.36f, 1f));
                }
            }
        }

        static Material CreateLitMaterial(string name, Color color, float smoothness, float metallic)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            if (shader == null) return null;

            var mat = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        /// <summary>Sculpted arched palm unit mesh (width ~1, height ~1, length ~1 centered near origin, slightly wider at knuckles).</summary>
        static Mesh BuildArchedPalmMesh()
        {
            const int lon = 18;
            const int lat = 12;
            var verts = new List<Vector3>((lon + 1) * (lat + 1));
            var norms = new List<Vector3>((lon + 1) * (lat + 1));
            var uvs = new List<Vector2>((lon + 1) * (lat + 1));
            var tris = new List<int>(lon * lat * 6);

            for (int y = 0; y <= lat; y++)
            {
                float v = (float)y / lat;
                float phi = (v - 0.5f) * Mathf.PI;
                float cPhi = Mathf.Cos(phi);
                float sPhi = Mathf.Sin(phi);
                for (int x = 0; x <= lon; x++)
                {
                    float u = (float)x / lon;
                    float theta = u * Mathf.PI * 2f;
                    float sx = Mathf.Cos(theta) * cPhi;
                    float sy = sPhi;
                    float sz = Mathf.Sin(theta) * cPhi;

                    // Superellipsoid squaring + knuckle-wider taper + subtle dorsal arch.
                    float px = Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), 0.72f) * 0.5f;
                    float pz = Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), 0.74f) * 0.5f;
                    float taper = Mathf.Lerp(0.76f, 1.08f, pz + 0.5f);
                    px *= taper;

                    float py = Mathf.Sign(sy) * Mathf.Pow(Mathf.Abs(sy), 0.78f) * 0.5f;
                    // Flatten palm underside slightly and raise dorsal center ridge.
                    if (py < 0f) py *= 0.72f;
                    else py += (1f - 4f * px * px) * 0.14f;

                    verts.Add(new Vector3(px, py, pz));
                    norms.Add(new Vector3(sx, sy, sz).normalized);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = lon + 1;
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int i0 = y * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "FbtKiraHandPalm", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Capped tapered cylinder extending from z = 0 to z = forwardSign (unit radius at z=0).</summary>
        static Mesh BuildTaperedCylinderZ(string name, int sides, float r0, float r1, float forwardSign)
        {
            var verts = new List<Vector3>((sides + 1) * 4 + 2);
            var tris = new List<int>(sides * 12);

            float z0 = 0f;
            float z1 = forwardSign;

            // Side ring vertices.
            for (int i = 0; i <= sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts.Add(new Vector3(c * r0, s * r0, z0));
                verts.Add(new Vector3(c * r1, s * r1, z1));
            }

            for (int i = 0; i < sides; i++)
            {
                int b = i * 2;
                if (forwardSign >= 0f)
                {
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                }
                else
                {
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
                }
            }

            // Caps at z0 and z1.
            int c0 = verts.Count;
            verts.Add(new Vector3(0f, 0f, z0));
            int ring0Start = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0, z0));
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                if (forwardSign >= 0f)
                {
                    tris.Add(c0); tris.Add(ring0Start + n); tris.Add(ring0Start + i);
                }
                else
                {
                    tris.Add(c0); tris.Add(ring0Start + i); tris.Add(ring0Start + n);
                }
            }

            int c1 = verts.Count;
            verts.Add(new Vector3(0f, 0f, z1));
            int ring1Start = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, z1));
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                if (forwardSign >= 0f)
                {
                    tris.Add(c1); tris.Add(ring1Start + i); tris.Add(ring1Start + n);
                }
                else
                {
                    tris.Add(c1); tris.Add(ring1Start + n); tris.Add(ring1Start + i);
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildNailMesh()
        {
            const int segs = 10;
            var verts = new List<Vector3>(segs + 2) { new Vector3(0f, 0.35f, 0f) };
            var tris = new List<int>(segs * 3);
            for (int i = 0; i < segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segs; i++)
            {
                int next = 1 + ((i + 1) % segs);
                tris.Add(0); tris.Add(next); tris.Add(1 + i);
            }
            var mesh = new Mesh { name = "FbtKiraHandNail", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
