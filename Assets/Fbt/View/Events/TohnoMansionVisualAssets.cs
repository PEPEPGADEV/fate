using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Shared procedural GPU assets (meshes, textures, materials, audio clips) for the Round 10
    /// Tohno Mansion Event (<see cref="TohnoMansionEventView"/>). Every asset uses
    /// <see cref="HideFlags.HideAndDontSave"/> and is explicitly released in <see cref="DisposeSharedAssets"/>.
    /// </summary>
    internal static class TohnoMansionVisualAssets
    {
        internal const int FireSegments = 96;
        internal const float FireRingInnerWidthM = 0.42f;
        internal const float FireRingOuterWidthM = 0.78f;

        internal static readonly Color MistNightLit = new Color(0.14f, 0.20f, 0.32f, 1f);
        internal static readonly Color MistNightRibbon = new Color(0.28f, 0.38f, 0.54f, 1f);
        internal static readonly Color MistNightShroud = new Color(0.055f, 0.082f, 0.145f, 1f);
        internal static readonly Color MistNightShroudRibbon = new Color(0.185f, 0.255f, 0.395f, 1f);
        internal static readonly Color MistFireLit = new Color(0.18f, 0.055f, 0.025f, 1f);
        internal static readonly Color MistFireRibbon = new Color(0.36f, 0.11f, 0.038f, 1f);
        internal static readonly Color MistFireShroud = new Color(0.048f, 0.014f, 0.008f, 1f);
        internal static readonly Color MistFireShroudRibbon = new Color(0.165f, 0.042f, 0.014f, 1f);

        internal static readonly Vector2 MistWindDir = new Vector2(-0.78f, 0.62f).normalized;
        internal static readonly Vector2 MistWindPerp = new Vector2(-MistWindDir.y, MistWindDir.x);

        internal static readonly int IdColor = Shader.PropertyToID("_Color");
        internal static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        internal static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        internal static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        internal static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        internal static readonly int IdLitColor = Shader.PropertyToID("_LitColor");
        internal static readonly int IdLitRibbonColor = Shader.PropertyToID("_LitRibbonColor");
        internal static readonly int IdShroudColor = Shader.PropertyToID("_ShroudColor");
        internal static readonly int IdShroudRibbonColor = Shader.PropertyToID("_ShroudRibbonColor");
        internal static readonly int IdOpacity = Shader.PropertyToID("_Opacity");
        internal static readonly int IdShroudOpacityScale = Shader.PropertyToID("_ShroudOpacityScale");
        internal static readonly int IdWindDir = Shader.PropertyToID("_WindDir");
        internal static readonly int IdWindScroll = Shader.PropertyToID("_WindScroll");
        internal static readonly int IdGustIntensity = Shader.PropertyToID("_GustIntensity");
        internal static readonly int IdFlowParams = Shader.PropertyToID("_FlowParams");
        internal static readonly int IdEdgeFade = Shader.PropertyToID("_EdgeFade");
        internal static readonly int IdSharpness = Shader.PropertyToID("_Sharpness");
        internal static readonly int IdGrazingFade = Shader.PropertyToID("_GrazingFade");

        // Procedural textures.
        internal static Texture2D MistNoiseTex;
        internal static Texture2D SoftPuffTex;
        internal static Texture2D RadialRingTex;
        internal static Texture2D RuneRingTex;
        internal static Texture2D VerticalBeamTex;
        internal static Texture2D AntiqueMirrorTex;

        // Procedural meshes.
        internal static Mesh MistSheetMesh;
        internal static Mesh FireGroundRingMesh;
        internal static Mesh SafeArrowMesh;
        internal static Mesh SafeArrowCoreMesh;
        internal static Mesh BeaconIronMesh;
        internal static Mesh BeaconCandleMesh;
        internal static Mesh BeaconMirrorMesh;
        internal static Mesh CandleFlameMesh;
        internal static Mesh SpectralWispMesh;
        internal static Mesh VerticalBeamMesh;

        // Shared materials.
        internal static Material MistSheetMat1F;
        internal static Material MistSheetMat2F;
        internal static Material MistSheetMatHighA;
        internal static Material MistSheetMatHighB;
        internal static Material FireGroundRingMat;
        internal static Material SafeArrowMat;
        internal static Material SafeArrowCoreMat;
        internal static Material BeaconIronMat;
        internal static Material BeaconCandleMat;
        internal static Material BeaconMirrorMat;
        internal static Material CandleFlameMat;
        internal static Material AdditiveGlowMat;
        internal static Material VerticalBeamMat;
        internal static Material AlphaRingMat;
        internal static Material RuneRingMat;

        // Synthesized audio clips.
        internal static AudioClip DroneClip;
        internal static AudioClip WindClip;
        internal static AudioClip FireRoarClip;
        internal static AudioClip DoorCreakClip;
        internal static AudioClip DoorSlamClip;
        internal static AudioClip BeaconChimeClip;
        internal static AudioClip ClockBellClip;

        internal static bool MistUsesBlizzardVeil;

        static Vector3[] fireRingVerts;
        static float lastFireRingRadiusM = -1f;

        internal static void EnsureLoaded()
        {
            if (MistNoiseTex == null) MistNoiseTex = BuildMistNoiseTexture(256);
            if (SoftPuffTex == null) SoftPuffTex = BuildSoftRadialTexture(64, power: 2.2f);
            if (RadialRingTex == null) RadialRingTex = BuildRingTexture(128);
            if (RuneRingTex == null) RuneRingTex = BuildRuneRingTexture(128);
            if (VerticalBeamTex == null) VerticalBeamTex = BuildVerticalBeamTexture(128);
            if (AntiqueMirrorTex == null) AntiqueMirrorTex = BuildAntiqueMirrorTexture(128);

            float s = WorldScale.MetersPerUnit;
            if (MistSheetMesh == null)
                MistSheetMesh = BuildMansionMistSheetMesh((Fbt.Core.MapNavGrid.MansionHalfWidth + 600f) * s, (Fbt.Core.MapNavGrid.MansionHalfDepth + 600f) * s);
            if (FireGroundRingMesh == null)
                FireGroundRingMesh = BuildDynamicRingMesh("MansionFireGroundRing", FireSegments);
            if (SafeArrowMesh == null)
                SafeArrowMesh = BuildGothicArrowMesh("MansionSafeArrowOuter", scale: 1.0f, thickness: 0.075f);
            if (SafeArrowCoreMesh == null)
                SafeArrowCoreMesh = BuildGothicArrowMesh("MansionSafeArrowCore", scale: 0.58f, thickness: 0.042f);
            if (BeaconIronMesh == null) BeaconIronMesh = BuildCandelabraIronMesh();
            if (BeaconCandleMesh == null) BeaconCandleMesh = BuildCandelabraCandlesMesh();
            if (BeaconMirrorMesh == null) BeaconMirrorMesh = BuildGothicMirrorArchMesh();
            if (CandleFlameMesh == null) CandleFlameMesh = BuildCandleFlameMesh("MansionCandleFlame");
            if (SpectralWispMesh == null) SpectralWispMesh = BuildSpectralWispMesh("MansionSpectralWisp");
            if (VerticalBeamMesh == null) VerticalBeamMesh = BuildVolumetricBeamMesh("MansionVerticalBeam");

            var veilShader = Resources.Load<Shader>("LenBlizzardVeil") ?? Shader.Find("Fbt/LenBlizzardVeil");
            MistUsesBlizzardVeil = veilShader != null;
            var fallbackAlphaShader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");
            var particleShader = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            var litShader = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Lit", "Standard");

            if (MistSheetMat1F == null)
                MistSheetMat1F = CreateMistSheetMaterial(veilShader ?? fallbackAlphaShader, "MansionMist1FMat", seed: 0.15f, queueOffset: 7, layerTier: 0);
            if (MistSheetMat2F == null)
                MistSheetMat2F = CreateMistSheetMaterial(veilShader ?? fallbackAlphaShader, "MansionMist2FMat", seed: 2.35f, queueOffset: 8, layerTier: 1);
            if (MistSheetMatHighA == null)
                MistSheetMatHighA = CreateMistSheetMaterial(veilShader ?? fallbackAlphaShader, "MansionMistHighAMat", seed: 4.90f, queueOffset: 9, layerTier: 2);
            if (MistSheetMatHighB == null)
                MistSheetMatHighB = CreateMistSheetMaterial(veilShader ?? fallbackAlphaShader, "MansionMistHighBMat", seed: 7.45f, queueOffset: 10, layerTier: 3);

            if (FireGroundRingMat == null)
                FireGroundRingMat = CreateParticleMat(particleShader, MistNoiseTex, "MansionFireRingMat", additive: true, queue: 3013);

            if (SafeArrowMat == null)
                SafeArrowMat = CreateParticleMat(particleShader, null, "MansionSafeArrowMat", additive: false, queue: 3032);
            if (SafeArrowCoreMat == null)
                SafeArrowCoreMat = CreateParticleMat(particleShader, null, "MansionSafeArrowCoreMat", additive: true, queue: 3033);

            if (BeaconIronMat == null)
                BeaconIronMat = CreateOpaqueLitMat(litShader, "MansionBeaconIronMat", new Color(0.38f, 0.30f, 0.22f, 1f), metallic: 0.42f, smooth: 0.44f);
            if (BeaconCandleMat == null)
                BeaconCandleMat = CreateOpaqueLitMat(litShader, "MansionBeaconCandleMat", new Color(0.90f, 0.84f, 0.72f, 1f), metallic: 0.0f, smooth: 0.24f);
            if (BeaconMirrorMat == null)
            {
                BeaconMirrorMat = CreateOpaqueLitMat(litShader, "MansionBeaconMirrorMat", new Color(0.84f, 0.90f, 0.96f, 1f), metallic: 0.22f, smooth: 0.76f);
                if (BeaconMirrorMat.HasProperty(IdBaseMap)) BeaconMirrorMat.SetTexture(IdBaseMap, AntiqueMirrorTex);
                if (BeaconMirrorMat.HasProperty(IdMainTex)) BeaconMirrorMat.SetTexture(IdMainTex, AntiqueMirrorTex);
                BeaconMirrorMat.EnableKeyword("_EMISSION");
                if (BeaconMirrorMat.HasProperty("_EmissionColor"))
                    BeaconMirrorMat.SetColor("_EmissionColor", new Color(0.28f, 0.35f, 0.46f, 1f));
            }
            if (CandleFlameMat == null)
                CandleFlameMat = CreateParticleMat(particleShader, null, "MansionCandleFlameMat", additive: true, queue: 3026);
            if (AdditiveGlowMat == null)
                AdditiveGlowMat = CreateParticleMat(particleShader, SoftPuffTex, "MansionAdditiveGlowMat", additive: true, queue: 3027);
            if (VerticalBeamMat == null)
                VerticalBeamMat = CreateParticleMat(particleShader, VerticalBeamTex, "MansionVerticalBeamMat", additive: true, queue: 3028);
            if (AlphaRingMat == null)
                AlphaRingMat = CreateParticleMat(particleShader, RadialRingTex, "MansionAlphaRingMat", additive: true, queue: 3020);
            if (RuneRingMat == null)
                RuneRingMat = CreateParticleMat(particleShader, RuneRingTex, "MansionRuneRingMat", additive: true, queue: 3019);

            if (DroneClip == null) DroneClip = TohnoVoidAudioSynth.BuildAmbientDroneClip();
            if (WindClip == null) WindClip = TohnoVoidAudioSynth.BuildMidnightWindRainClip();
            if (FireRoarClip == null) FireRoarClip = BuildFireRoarLoopClip();
            if (DoorCreakClip == null) DoorCreakClip = TohnoVoidAudioSynth.BuildDoorCreakClip();
            if (DoorSlamClip == null) DoorSlamClip = TohnoVoidAudioSynth.BuildDoorSlamClip();
            if (BeaconChimeClip == null) BeaconChimeClip = TohnoVoidAudioSynth.BuildSanctuaryChimeClip();
            if (ClockBellClip == null) ClockBellClip = TohnoVoidAudioSynth.BuildClockBellClip();
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref MistNoiseTex);
            ViewRuntimeUtils.DestroySafe(ref SoftPuffTex);
            ViewRuntimeUtils.DestroySafe(ref RadialRingTex);
            ViewRuntimeUtils.DestroySafe(ref RuneRingTex);
            ViewRuntimeUtils.DestroySafe(ref VerticalBeamTex);
            ViewRuntimeUtils.DestroySafe(ref AntiqueMirrorTex);

            ViewRuntimeUtils.DestroySafe(ref MistSheetMesh);
            ViewRuntimeUtils.DestroySafe(ref FireGroundRingMesh);
            ViewRuntimeUtils.DestroySafe(ref SafeArrowMesh);
            ViewRuntimeUtils.DestroySafe(ref SafeArrowCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref BeaconIronMesh);
            ViewRuntimeUtils.DestroySafe(ref BeaconCandleMesh);
            ViewRuntimeUtils.DestroySafe(ref BeaconMirrorMesh);
            ViewRuntimeUtils.DestroySafe(ref CandleFlameMesh);
            ViewRuntimeUtils.DestroySafe(ref SpectralWispMesh);
            ViewRuntimeUtils.DestroySafe(ref VerticalBeamMesh);

            ViewRuntimeUtils.DestroySafe(ref MistSheetMat1F);
            ViewRuntimeUtils.DestroySafe(ref MistSheetMat2F);
            ViewRuntimeUtils.DestroySafe(ref MistSheetMatHighA);
            ViewRuntimeUtils.DestroySafe(ref MistSheetMatHighB);
            ViewRuntimeUtils.DestroySafe(ref FireGroundRingMat);
            ViewRuntimeUtils.DestroySafe(ref SafeArrowMat);
            ViewRuntimeUtils.DestroySafe(ref SafeArrowCoreMat);
            ViewRuntimeUtils.DestroySafe(ref BeaconIronMat);
            ViewRuntimeUtils.DestroySafe(ref BeaconCandleMat);
            ViewRuntimeUtils.DestroySafe(ref BeaconMirrorMat);
            ViewRuntimeUtils.DestroySafe(ref CandleFlameMat);
            ViewRuntimeUtils.DestroySafe(ref AdditiveGlowMat);
            ViewRuntimeUtils.DestroySafe(ref VerticalBeamMat);
            ViewRuntimeUtils.DestroySafe(ref AlphaRingMat);
            ViewRuntimeUtils.DestroySafe(ref RuneRingMat);

            ViewRuntimeUtils.DestroySafe(ref DroneClip);
            ViewRuntimeUtils.DestroySafe(ref WindClip);
            ViewRuntimeUtils.DestroySafe(ref FireRoarClip);
            ViewRuntimeUtils.DestroySafe(ref DoorCreakClip);
            ViewRuntimeUtils.DestroySafe(ref DoorSlamClip);
            ViewRuntimeUtils.DestroySafe(ref BeaconChimeClip);
            ViewRuntimeUtils.DestroySafe(ref ClockBellClip);

            fireRingVerts = null;
            lastFireRingRadiusM = -1f;
            MistUsesBlizzardVeil = false;
        }

        internal static void UpdateFireGroundRingVerticesIfNeeded(float radiusM)
        {
            if (FireGroundRingMesh == null || fireRingVerts == null) return;
            if (Mathf.Abs(radiusM - lastFireRingRadiusM) <= 0.05f) return;
            lastFireRingRadiusM = radiusM;

            for (int i = 0; i <= FireSegments; i++)
            {
                float ang = (i / (float)FireSegments) * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);
                // Subtle organic ember-seam ripple without creating flat scalloped puddles.
                float warp = 0.22f * Mathf.Sin(ang * 7f) + 0.14f * Mathf.Cos(ang * 13f + 0.8f);
                float rMid = Mathf.Max(0.20f, radiusM + warp * 0.35f);
                float rIn = Mathf.Max(0.05f, rMid - FireRingInnerWidthM);
                float rOut = rMid + FireRingOuterWidthM;

                int b = i * 3;
                fireRingVerts[b] = new Vector3(ca * rIn, 0f, sa * rIn);
                fireRingVerts[b + 1] = new Vector3(ca * rMid, 0.02f, sa * rMid);
                fireRingVerts[b + 2] = new Vector3(ca * rOut, 0f, sa * rOut);
            }
            FireGroundRingMesh.vertices = fireRingVerts;
            FireGroundRingMesh.RecalculateBounds();
        }

        static Material CreateMistSheetMaterial(Shader shader, string name, float seed, int queueOffset, int layerTier)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (MistUsesBlizzardVeil)
            {
                bool isHigh = layerTier >= 2;
                m.SetTexture(IdNoiseTex, MistNoiseTex);
                m.SetColor(IdLitColor, MistNightLit);
                m.SetColor(IdLitRibbonColor, MistNightRibbon);
                m.SetColor(IdShroudColor, MistNightShroud);
                m.SetColor(IdShroudRibbonColor, MistNightShroudRibbon);
                // Tier 0/1 = 1F & 2F ground mist (ShroudOpacityScale = 0 so floor sheets NEVER reveal hidden wall silhouettes in true FoW!).
                // Tier 2/3 = twin parallax mist layers floating ABOVE all 9.18 m walls, rolling seamlessly over the opaque true FoW void!
                m.SetFloat(IdOpacity, layerTier == 3 ? 0.08f : (layerTier == 2 ? 0.10f : (layerTier == 1 ? 0.18f : 0.20f)));
                m.SetFloat(IdShroudOpacityScale, layerTier == 3 ? 3.80f : (layerTier == 2 ? 3.60f : 0.00f));
                m.SetVector(IdWindDir, new Vector4(MistWindDir.x, MistWindDir.y, MistWindPerp.x, MistWindPerp.y));
                m.SetFloat(IdWindScroll, 0f);
                m.SetFloat(IdGustIntensity, 1f);
                m.SetVector(IdFlowParams, layerTier == 3
                    ? new Vector4(0.032f, 0.054f, 0.34f, 0.62f)
                    : (layerTier == 2 ? new Vector4(0.044f, 0.074f, 0.50f, 0.86f)
                        : (layerTier == 1 ? new Vector4(0.052f, 0.086f, 0.62f, 1.00f) : new Vector4(0.058f, 0.094f, 0.72f, 1.15f))));
                m.SetVector(IdEdgeFade, new Vector4(0.86f, 1.00f, 0.92f, seed));
                // Sculpt distinct multi-billow rolling night-fog clouds with dark abyssal pockets over true FoW!
                m.SetVector(IdSharpness, isHigh
                    ? new Vector4(0.32f, 0.82f, 1.35f, 0.08f)
                    : new Vector4(0.30f, 0.80f, 1.15f, 0.09f));
                m.SetFloat(IdGrazingFade, layerTier == 3 ? 0.38f : (layerTier == 2 ? 0.24f : 0.08f));
                m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            }
            else
            {
                m.SetTexture(IdMainTex, MistNoiseTex);
                if (m.HasProperty(IdBaseMap)) m.SetTexture(IdBaseMap, MistNoiseTex);
                m.SetColor(IdColor, new Color(MistNightLit.r, MistNightLit.g, MistNightLit.b, layerTier >= 2 ? 0.14f : 0.18f));
                m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            }
            return m;
        }

        static Material CreateParticleMat(Shader shader, Texture2D tex, string name, bool additive, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            if (tex != null)
            {
                if (m.HasProperty(IdBaseMap)) m.SetTexture(IdBaseMap, tex);
                if (m.HasProperty(IdMainTex)) m.SetTexture(IdMainTex, tex);
            }
            if (m.HasProperty(IdBaseColor)) m.SetColor(IdBaseColor, Color.white);
            if (m.HasProperty(IdColor)) m.SetColor(IdColor, Color.white);
            m.renderQueue = queue;
            return m;
        }

        static Material CreateOpaqueLitMat(Shader shader, string name, Color color, float metallic, float smooth)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty(IdBaseColor)) m.SetColor(IdBaseColor, color);
            if (m.HasProperty(IdColor)) m.SetColor(IdColor, color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static Mesh BuildMansionMistSheetMesh(float halfW, float halfD)
        {
            const int gx = 10;
            const int gz = 8;
            int vw = gx + 1;
            int vh = gz + 1;
            var verts = new Vector3[vw * vh];
            var uvs = new Vector2[vw * vh];
            var norms = new Vector3[vw * vh];
            var tris = new int[gx * gz * 6];

            for (int iz = 0; iz <= gz; iz++)
            {
                float tz = iz / (float)gz;
                float nz = tz * 2f - 1f;
                for (int ix = 0; ix <= gx; ix++)
                {
                    float tx = ix / (float)gx;
                    float nx = tx * 2f - 1f;
                    int idx = iz * vw + ix;
                    verts[idx] = new Vector3(nx * halfW, 0f, nz * halfD);
                    float edgeDist = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(nz));
                    uvs[idx] = new Vector2(edgeDist, tx);
                    norms[idx] = Vector3.up;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < gz; iz++)
            {
                for (int ix = 0; ix < gx; ix++)
                {
                    int a = iz * vw + ix;
                    int b = a + 1;
                    int c = a + vw;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "MansionMistSheet", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildDynamicRingMesh(string name, int segs)
        {
            // 3-ring strip: inner feathered edge -> incandescent flame seam -> outer fading ember skirt.
            int vCount = (segs + 1) * 3;
            fireRingVerts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[segs * 12];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                int b = i * 3;
                uvs[b] = new Vector2(u * 16f, 0f);
                uvs[b + 1] = new Vector2(u * 16f, 0.5f);
                uvs[b + 2] = new Vector2(u * 16f, 1f);
                cols[b] = new Color(1.00f, 0.42f, 0.08f, 0.00f);
                cols[b + 1] = new Color(1.00f, 0.64f, 0.16f, 0.90f);
                cols[b + 2] = new Color(0.82f, 0.16f, 0.03f, 0.00f);
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a0 = i * 3;
                int a1 = a0 + 1;
                int a2 = a0 + 2;
                int b0 = a0 + 3;
                int b1 = a0 + 4;
                int b2 = a0 + 5;
                tris[ti++] = a0; tris[ti++] = a1; tris[ti++] = b0;
                tris[ti++] = b0; tris[ti++] = a1; tris[ti++] = b1;
                tris[ti++] = a1; tris[ti++] = a2; tris[ti++] = b1;
                tris[ti++] = b1; tris[ti++] = a2; tris[ti++] = b2;
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.vertices = fireRingVerts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            lastFireRingRadiusM = -1f;
            UpdateFireGroundRingVerticesIfNeeded(10f);
            return mesh;
        }

        /// <summary>
        /// Sleek Fate/Tsukihime gothic spear-chevron compass pointer (+Z forward) with swept wing barbs,
        /// faceted spine ridge, and recessed tail fuller notch for crisp contrast against fog and fire.
        /// </summary>
        static Mesh BuildGothicArrowMesh(string name, float scale, float thickness)
        {
            float s = scale;
            float h = thickness;
            var verts = new[]
            {
                new Vector3(0f, h * 0.72f, 0.78f * s),        // 0: razor spear nose
                new Vector3(0.42f * s, 0f, -0.34f * s),       // 1: right swept wing barb
                new Vector3(0.20f * s, h * 0.18f, -0.14f * s),// 2: right inner shoulder
                new Vector3(0.11f * s, 0f, -0.24f * s),       // 3: right gothic notch barb
                new Vector3(0f, h * 0.62f, 0.04f * s),        // 4: central recessed fuller apex
                new Vector3(-0.11f * s, 0f, -0.24f * s),      // 5: left gothic notch barb
                new Vector3(-0.20f * s, h * 0.18f, -0.14f * s),// 6: left inner shoulder
                new Vector3(-0.42f * s, 0f, -0.34f * s),      // 7: left swept wing barb
                new Vector3(0f, h * 1.28f, 0.24f * s),        // 8: high faceted center ridge
            };
            var tris = new[]
            {
                // Right sculpted wing & barb.
                0, 1, 8,
                1, 2, 8,
                2, 3, 8,
                3, 4, 8,
                // Left sculpted wing & barb.
                0, 8, 7,
                8, 6, 7,
                8, 5, 6,
                8, 4, 5,
            };
            var uvs = new[]
            {
                new Vector2(0.50f, 1.00f),
                new Vector2(1.00f, 0.00f),
                new Vector2(0.72f, 0.22f),
                new Vector2(0.60f, 0.10f),
                new Vector2(0.50f, 0.36f),
                new Vector2(0.40f, 0.10f),
                new Vector2(0.28f, 0.22f),
                new Vector2(0.00f, 0.00f),
                new Vector2(0.50f, 0.56f),
            };
            var cols = new[]
            {
                new Color(1.00f, 1.00f, 1.00f, 1f),
                new Color(0.76f, 0.72f, 0.68f, 1f),
                new Color(0.86f, 0.84f, 0.82f, 1f),
                new Color(0.70f, 0.68f, 0.66f, 1f),
                new Color(0.92f, 0.90f, 0.88f, 1f),
                new Color(0.70f, 0.68f, 0.66f, 1f),
                new Color(0.86f, 0.84f, 0.82f, 1f),
                new Color(0.76f, 0.72f, 0.68f, 1f),
                new Color(1.00f, 1.00f, 1.00f, 1f),
            };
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
        /// Ornate antique gothic candelabrum stand + curved scroll candle arms + pointed lancet-arch mirror frame.
        /// </summary>
        static Mesh BuildCandelabraIronMesh()
        {
            var verts = new List<Vector3>(420);
            var tris = new List<int>(920);

            // Stepped octagonal pedestal + decorative collar + slender fluted central stem.
            AddCylinder(verts, tris, Vector3.zero, 0.36f, 0.26f, 0.11f, 8);
            AddCylinder(verts, tris, new Vector3(0f, 0.11f, 0f), 0.22f, 0.11f, 0.18f, 8);
            AddCylinder(verts, tris, new Vector3(0f, 0.29f, 0f), 0.085f, 0.055f, 0.12f, 8);
            AddCylinder(verts, tris, new Vector3(0f, 0.41f, 0f), 0.052f, 0.042f, 1.12f, 8);
            // Mid-stem gothic knop ornament.
            AddCylinder(verts, tris, new Vector3(0f, 0.92f, 0f), 0.088f, 0.088f, 0.09f, 8);

            // Curved swept side candle arms (segmented diagonal brackets instead of a rigid flat T-bar).
            AddSlantedStrut(verts, tris, new Vector3(0f, 1.32f, 0f), new Vector3(-0.20f, 1.38f, 0f), 0.030f);
            AddSlantedStrut(verts, tris, new Vector3(-0.20f, 1.38f, 0f), new Vector3(-0.34f, 1.50f, 0f), 0.026f);
            AddSlantedStrut(verts, tris, new Vector3(0f, 1.32f, 0f), new Vector3(0.20f, 1.38f, 0f), 0.030f);
            AddSlantedStrut(verts, tris, new Vector3(0.20f, 1.38f, 0f), new Vector3(0.34f, 1.50f, 0f), 0.026f);

            // 3 flared iron candle drip saucers (left, elevated center, right).
            AddCylinder(verts, tris, new Vector3(-0.34f, 1.49f, 0f), 0.070f, 0.105f, 0.055f, 8);
            AddCylinder(verts, tris, new Vector3(0f, 1.55f, 0f), 0.080f, 0.118f, 0.060f, 8);
            AddCylinder(verts, tris, new Vector3(0.34f, 1.49f, 0f), 0.070f, 0.105f, 0.055f, 8);

            // Pointed Gothic Lancet-Arch Mirror Frame standing cleanly BEHIND the 3 candles (+Z) so the
            // player's top-down south-to-north camera looks past the 3 dancing candles straight into the gleaming silver glass!
            const float mz = 0.22f;
            const float mBaseY = 1.06f;
            const float mSpringY = 1.56f;
            const float mPeakY = 1.94f;
            const float halfW = 0.27f;

            // Support bracket tying stem to mirror sill.
            AddBox(verts, tris, new Vector3(0f, 1.06f, 0.11f), new Vector3(0.08f, 0.06f, 0.24f));
            // Mirror bottom sill + left & right vertical pilasters.
            AddBox(verts, tris, new Vector3(0f, mBaseY, mz), new Vector3(halfW * 2f + 0.10f, 0.065f, 0.065f));
            AddBox(verts, tris, new Vector3(-halfW, (mBaseY + mSpringY) * 0.5f, mz), new Vector3(0.060f, mSpringY - mBaseY, 0.060f));
            AddBox(verts, tris, new Vector3(halfW, (mBaseY + mSpringY) * 0.5f, mz), new Vector3(0.060f, mSpringY - mBaseY, 0.060f));
            // Recessed slender backplate strictly behind the silver glass (at z = mz + 0.026).
            AddBox(verts, tris, new Vector3(0f, (mBaseY + mSpringY) * 0.5f, mz + 0.026f), new Vector3(halfW * 2f - 0.02f, mSpringY - mBaseY, 0.022f));

            // Pointed gothic arch ribs curving smoothly from springline to top finial peak.
            Vector3 prevL = new Vector3(-halfW, mSpringY, mz);
            Vector3 prevR = new Vector3(halfW, mSpringY, mz);
            const int archSteps = 4;
            for (int k = 1; k <= archSteps; k++)
            {
                float t = k / (float)archSteps;
                float x = halfW * Mathf.Cos(t * Mathf.PI * 0.5f);
                float y = mSpringY + (mPeakY - mSpringY) * Mathf.Sin(t * Mathf.PI * 0.5f);
                Vector3 nextL = new Vector3(-x, y, mz);
                Vector3 nextR = new Vector3(x, y, mz);
                AddSlantedStrut(verts, tris, prevL, nextL, 0.032f);
                AddSlantedStrut(verts, tris, prevR, nextR, 0.032f);
                prevL = nextL;
                prevR = nextR;
            }
            // Top gothic crown finial spire.
            AddCylinder(verts, tris, new Vector3(0f, mPeakY - 0.02f, mz), 0.032f, 0.005f, 0.16f, 6);

            var mesh = new Mesh { name = "MansionCandelabraIron", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildCandelabraCandlesMesh()
        {
            var verts = new List<Vector3>(112);
            var tris = new List<int>(210);
            AddCylinder(verts, tris, new Vector3(-0.34f, 1.545f, 0f), 0.046f, 0.040f, 0.245f, 8);
            AddCylinder(verts, tris, new Vector3(0f, 1.610f, 0f), 0.052f, 0.044f, 0.285f, 8);
            AddCylinder(verts, tris, new Vector3(0.34f, 1.545f, 0f), 0.046f, 0.040f, 0.245f, 8);

            var mesh = new Mesh { name = "MansionCandelabraCandles", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Pointed lancet-arch silver mirror plate fitting snugly inside the gothic mirror frame.
        /// Uses separate front (-Z) and back (+Z) vertex sets with explicit unit normals so double-sided
        /// triangles never cancel out to zero normals in URP Lit (which produces NaN -> full-screen Bloom blowout).
        /// Local origin is at the bottom-center of the mirror sill so it aligns cleanly with the frame.
        /// </summary>
        static Mesh BuildGothicMirrorArchMesh()
        {
            const float halfW = 0.245f;
            const float straightH = 0.48f;
            const float archH = 0.36f;
            const float totalH = straightH + archH;
            const int archSteps = 6;

            var rim = new List<Vector3>(20);
            rim.Add(new Vector3(-halfW, 0f, 0f));
            rim.Add(new Vector3(halfW, 0f, 0f));
            rim.Add(new Vector3(halfW, straightH, 0f));
            for (int k = 1; k <= archSteps; k++)
            {
                float t = k / (float)archSteps;
                float x = halfW * Mathf.Cos(t * Mathf.PI * 0.5f);
                float y = straightH + archH * Mathf.Sin(t * Mathf.PI * 0.5f);
                rim.Add(new Vector3(x, y, 0f));
            }
            for (int k = archSteps - 1; k >= 0; k--)
            {
                float t = k / (float)archSteps;
                float x = -halfW * Mathf.Cos(t * Mathf.PI * 0.5f);
                float y = straightH + archH * Mathf.Sin(t * Mathf.PI * 0.5f);
                rim.Add(new Vector3(x, y, 0f));
            }

            int count = rim.Count;
            int faceVertCount = 1 + count;
            var verts = new List<Vector3>(faceVertCount * 2);
            var norms = new List<Vector3>(faceVertCount * 2);
            var uvs = new List<Vector2>(faceVertCount * 2);
            var tris = new List<int>(count * 6);

            Vector3 centerPos = new Vector3(0f, straightH * 0.55f, 0f);
            Vector2 centerUv = new Vector2(0.5f, (straightH * 0.55f) / totalH);

            // Front face (-Z, facing the candles & top-down camera).
            verts.Add(centerPos);
            norms.Add(Vector3.back);
            uvs.Add(centerUv);
            for (int i = 0; i < count; i++)
            {
                var p = rim[i];
                verts.Add(p);
                norms.Add(Vector3.back);
                uvs.Add(new Vector2(0.5f + p.x / (halfW * 2f), Mathf.Clamp01(p.y / totalH)));
            }

            // Separate back face (+Z) with opposite unit normal so lighting never encounters zero-length normals.
            int backBase = faceVertCount;
            Vector3 backOffset = new Vector3(0f, 0f, 0.002f);
            verts.Add(centerPos + backOffset);
            norms.Add(Vector3.forward);
            uvs.Add(centerUv);
            for (int i = 0; i < count; i++)
            {
                var p = rim[i];
                verts.Add(p + backOffset);
                norms.Add(Vector3.forward);
                uvs.Add(new Vector2(0.5f - p.x / (halfW * 2f), Mathf.Clamp01(p.y / totalH)));
            }

            for (int i = 0; i < count; i++)
            {
                int cur = 1 + i;
                int nxt = 1 + (i + 1) % count;
                // Front (-Z, clockwise from -Z): (0, nxt, cur).
                tris.Add(0); tris.Add(nxt); tris.Add(cur);
                // Back (+Z, clockwise from +Z): (backBase, backBase + cur, backBase + nxt).
                tris.Add(backBase); tris.Add(backBase + cur); tris.Add(backBase + nxt);
            }

            var mesh = new Mesh { name = "MansionGothicMirrorArch", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tapered 3D teardrop candle flame tongue (bottom wick at y = 0, sharp licking tip at y = 0.24 m),
        /// with proper per-vertex UVs and incandescent ivory-gold-to-amber vertex gradient.
        /// </summary>
        static Mesh BuildCandleFlameMesh(string name)
        {
            const int rings = 6;
            const int segs = 8;
            const float height = 0.25f;
            float[] ringY = { 0.00f, 0.04f, 0.09f, 0.15f, 0.20f, 0.25f };
            float[] ringR = { 0.004f, 0.034f, 0.044f, 0.032f, 0.015f, 0.001f };
            Color[] ringC =
            {
                new Color(1.00f, 0.98f, 0.86f, 0.95f),
                new Color(1.00f, 0.96f, 0.72f, 1.00f),
                new Color(1.00f, 0.82f, 0.34f, 0.96f),
                new Color(1.00f, 0.56f, 0.14f, 0.84f),
                new Color(0.96f, 0.30f, 0.06f, 0.52f),
                new Color(0.82f, 0.16f, 0.03f, 0.08f),
            };

            int stride = segs + 1;
            var verts = new Vector3[rings * stride];
            var uvs = new Vector2[rings * stride];
            var cols = new Color[rings * stride];
            var tris = new int[(rings - 1) * segs * 6];

            for (int r = 0; r < rings; r++)
            {
                float v = ringY[r] / height;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * stride + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * ringR[r], ringY[r], Mathf.Sin(ang) * ringR[r]);
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = ringC[r];
                }
            }

            int ti = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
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
        /// Ethereal misty human-proportioned ghostly apparition for Beacon ally-reveal:
        /// 3 star-crossed feathered vertical planes so the spirit silhouette dissolves softly with zero solid polygon edges.
        /// </summary>
        static Mesh BuildSpectralWispMesh(string name)
        {
            const int planes = 3;
            var verts = new Vector3[planes * 4];
            var uvs = new Vector2[planes * 4];
            var cols = new Color[planes * 4];
            var tris = new int[planes * 6];
            const float halfW = 0.52f;
            const float height = 2.15f;

            for (int p = 0; p < planes; p++)
            {
                float ang = (p / (float)planes) * Mathf.PI;
                float cx = Mathf.Cos(ang) * halfW;
                float cz = Mathf.Sin(ang) * halfW;
                int v0 = p * 4;
                verts[v0] = new Vector3(-cx, 0.08f, -cz);
                verts[v0 + 1] = new Vector3(cx, 0.08f, cz);
                verts[v0 + 2] = new Vector3(cx * 0.55f, height, cz * 0.55f);
                verts[v0 + 3] = new Vector3(-cx * 0.55f, height, -cz * 0.55f);

                uvs[v0] = new Vector2(0f, 0f);
                uvs[v0 + 1] = new Vector2(1f, 0f);
                uvs[v0 + 2] = new Vector2(1f, 1f);
                uvs[v0 + 3] = new Vector2(0f, 1f);

                cols[v0] = new Color(1f, 1f, 1f, 0.72f);
                cols[v0 + 1] = new Color(1f, 1f, 1f, 0.72f);
                cols[v0 + 2] = new Color(1f, 1f, 1f, 0.24f);
                cols[v0 + 3] = new Color(1f, 1f, 1f, 0.24f);

                int t0 = p * 6;
                tris[t0] = v0; tris[t0 + 1] = v0 + 2; tris[t0 + 2] = v0 + 1;
                tris[t0 + 3] = v0; tris[t0 + 4] = v0 + 3; tris[t0 + 5] = v0 + 2;
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Three star-crossed feathered vertical glow planes (0°, 60°, 120°) with U = 0..1 clamping to 0 alpha
        /// at both left &amp; right edges — silky atmospheric volumetric beam with ZERO sharp geometric cylinder walls.
        /// </summary>
        static Mesh BuildVolumetricBeamMesh(string name)
        {
            const int planes = 3;
            var verts = new Vector3[planes * 4];
            var uvs = new Vector2[planes * 4];
            var cols = new Color[planes * 4];
            var tris = new int[planes * 6];
            const float halfW = 0.58f;

            for (int p = 0; p < planes; p++)
            {
                float ang = (p / (float)planes) * Mathf.PI;
                float cx = Mathf.Cos(ang) * halfW;
                float cz = Mathf.Sin(ang) * halfW;
                int v0 = p * 4;
                verts[v0] = new Vector3(-cx, 0f, -cz);
                verts[v0 + 1] = new Vector3(cx, 0f, cz);
                verts[v0 + 2] = new Vector3(cx * 0.78f, 1f, cz * 0.78f);
                verts[v0 + 3] = new Vector3(-cx * 0.78f, 1f, -cz * 0.78f);

                uvs[v0] = new Vector2(0f, 0f);
                uvs[v0 + 1] = new Vector2(1f, 0f);
                uvs[v0 + 2] = new Vector2(1f, 1f);
                uvs[v0 + 3] = new Vector2(0f, 1f);

                cols[v0] = new Color(1f, 1f, 1f, 0.90f);
                cols[v0 + 1] = new Color(1f, 1f, 1f, 0.90f);
                cols[v0 + 2] = new Color(1f, 1f, 1f, 0.00f);
                cols[v0 + 3] = new Color(1f, 1f, 1f, 0.00f);

                int t0 = p * 6;
                tris[t0] = v0; tris[t0 + 1] = v0 + 2; tris[t0 + 2] = v0 + 1;
                tris[t0 + 3] = v0; tris[t0 + 4] = v0 + 3; tris[t0 + 5] = v0 + 2;
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddCylinder(List<Vector3> verts, List<int> tris,
            Vector3 bottomCenter, float rBot, float rTop, float height, int segs)
        {
            int bStart = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts.Add(bottomCenter + new Vector3(Mathf.Cos(a) * rBot, 0f, Mathf.Sin(a) * rBot));
            }
            int tStart = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts.Add(bottomCenter + new Vector3(Mathf.Cos(a) * rTop, height, Mathf.Sin(a) * rTop));
            }
            int topCenter = verts.Count;
            verts.Add(bottomCenter + Vector3.up * height);

            for (int i = 0; i < segs; i++)
            {
                int n = (i + 1) % segs;
                tris.Add(bStart + i); tris.Add(tStart + n); tris.Add(bStart + n);
                tris.Add(bStart + i); tris.Add(tStart + i); tris.Add(tStart + n);
                tris.Add(topCenter); tris.Add(tStart + i); tris.Add(tStart + n);
            }
        }

        static void AddSlantedStrut(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, float halfThick)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 1e-4f) return;
            dir /= len;
            Vector3 side = Vector3.Cross(dir, Vector3.forward);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, Vector3.right);
            side.Normalize();
            Vector3 depth = Vector3.Cross(side, dir).normalized;

            int v0 = verts.Count;
            Vector3 s = side * halfThick;
            Vector3 d = depth * halfThick;
            verts.Add(a - s - d);
            verts.Add(a + s - d);
            verts.Add(a + s + d);
            verts.Add(a - s + d);
            verts.Add(b - s - d);
            verts.Add(b + s - d);
            verts.Add(b + s + d);
            verts.Add(b - s + d);

            int[] faces =
            {
                0, 1, 5, 0, 5, 4,
                1, 2, 6, 1, 6, 5,
                2, 3, 7, 2, 7, 6,
                3, 0, 4, 3, 4, 7,
                0, 3, 2, 0, 2, 1,
                4, 5, 6, 4, 6, 7,
            };
            for (int i = 0; i < faces.Length; i++) tris.Add(v0 + faces[i]);
        }

        static void AddBox(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            int b = verts.Count;
            verts.Add(center + new Vector3(-h.x, -h.y, -h.z));
            verts.Add(center + new Vector3( h.x, -h.y, -h.z));
            verts.Add(center + new Vector3( h.x,  h.y, -h.z));
            verts.Add(center + new Vector3(-h.x,  h.y, -h.z));
            verts.Add(center + new Vector3(-h.x, -h.y,  h.z));
            verts.Add(center + new Vector3( h.x, -h.y,  h.z));
            verts.Add(center + new Vector3( h.x,  h.y,  h.z));
            verts.Add(center + new Vector3(-h.x,  h.y,  h.z));

            int[] idx =
            {
                0, 2, 1, 0, 3, 2,
                5, 7, 4, 5, 6, 7,
                4, 3, 0, 4, 7, 3,
                1, 6, 5, 1, 2, 6,
                3, 6, 2, 3, 7, 6,
                4, 1, 5, 4, 0, 1,
            };
            for (int i = 0; i < idx.Length; i++) tris.Add(b + idx[i]);
        }

        static float TileNoise(float x, float y, int periodX, int periodY, uint seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float u = fx * fx * (3f - 2f * fx);
            float v = fy * fy * (3f - 2f * fy);

            int x0 = ((ix % periodX) + periodX) % periodX;
            int y0 = ((iy % periodY) + periodY) % periodY;
            int x1 = (x0 + 1) % periodX;
            int y1 = (y0 + 1) % periodY;

            float n00 = Hash01(x0, y0, seed);
            float n10 = Hash01(x1, y0, seed);
            float n01 = Hash01(x0, y1, seed);
            float n11 = Hash01(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
        }

        static float Hash01(int x, int y, uint seed)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
        }

        static Texture2D CreateProceduralTex(string name, int size, bool mipChain, TextureWrapMode wrap, Func<float, float, Color32> eval, bool linear = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain, linear)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            float inv = wrap == TextureWrapMode.Repeat ? 1f / size : 1f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                for (int x = 0; x < size; x++)
                    px[y * size + x] = eval(x * inv, v);
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: mipChain, makeNoLongerReadable: true);
            return tex;
        }

        static Texture2D BuildMistNoiseTexture(int size) =>
            CreateProceduralTex("MansionMistNoiseTex", size, mipChain: true, TextureWrapMode.Repeat, (u, v) =>
            {
                // Linear noise texture (MUST be linear: true so LenBlizzardVeil doesn't sRGB-crush 0.5 -> 0.217 and discard every cloud!).
                float r = 0.60f * TileNoise(u * 3f, v * 3f, 3, 3, 19u) + 0.40f * TileNoise(u * 6f, v * 6f, 6, 6, 73u);
                float warp = (TileNoise(u * 4f, v * 4f, 4, 4, 137u) - 0.5f) * 0.16f;
                float g = 0.55f * TileNoise(u * 4f, (v + warp) * 10f, 4, 10, 211u) + 0.45f * TileNoise(u * 8f, (v + warp) * 20f, 8, 20, 353u);
                float b = 0.55f * TileNoise(u * 10f, v * 14f, 10, 14, 461u) + 0.45f * TileNoise(u * 20f, v * 28f, 20, 28, 607u);
                // Stretch contrast gently around 0.5 so rolling fog clouds carve lush billowing silhouettes & dark gaps.
                r = Mathf.Clamp01((r - 0.5f) * 1.48f + 0.5f);
                g = Mathf.Clamp01((g - 0.5f) * 1.42f + 0.5f);
                b = Mathf.Clamp01((b - 0.5f) * 1.38f + 0.5f);
                return new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    255);
            }, linear: true);

        static Texture2D BuildSoftRadialTexture(int size, float power) =>
            CreateProceduralTex("MansionSoftPuffTex", size, mipChain: false, TextureWrapMode.Clamp, (u, v) =>
            {
                float dx = u * 2f - 1f;
                float dy = v * 2f - 1f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), power);
                return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            });

        static Texture2D BuildRingTexture(int size) =>
            CreateProceduralTex("MansionRadialRingTex", size, mipChain: false, TextureWrapMode.Clamp, (u, v) =>
            {
                float dx = u * 2f - 1f;
                float dy = v * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float outer = Mathf.Exp(-Mathf.Pow((r - 0.88f) / 0.055f, 2f));
                float inner = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.035f, 2f)) * 0.42f;
                float softGlow = Mathf.Clamp01(1f - r) * 0.10f;
                float a = Mathf.Clamp01((outer + inner + softGlow) * ViewRuntimeUtils.SmoothRange01(1.0f, 0.94f, r));
                return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            });

        /// <summary>
        /// Delicate antique brass floor rune ring + gentle warm candlelight bounce pool for unlit candelabra beacons.
        /// </summary>
        static Texture2D BuildRuneRingTexture(int size) =>
            CreateProceduralTex("MansionRuneRingTex", size, mipChain: false, TextureWrapMode.Clamp, (u, v) =>
            {
                float dx = u * 2f - 1f;
                float dy = v * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);

                float thinOuter = Mathf.Exp(-Mathf.Pow((r - 0.90f) / 0.022f, 2f)) * 0.78f;
                float thinInner = Mathf.Exp(-Mathf.Pow((r - 0.81f) / 0.016f, 2f)) * 0.48f;
                // Subtle 8-fold gothic compass ticks between the inner & outer hairline rings.
                float tickBand = ViewRuntimeUtils.SmoothRange01(0.79f, 0.82f, r) * (1f - ViewRuntimeUtils.SmoothRange01(0.89f, 0.92f, r));
                float ticks = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4f)), 18f) * tickBand * 0.65f;
                float warmPool = Mathf.Pow(Mathf.Clamp01(1f - r * 1.05f), 2.4f) * 0.34f;
                float a = Mathf.Clamp01((thinOuter + thinInner + ticks + warmPool) * ViewRuntimeUtils.SmoothRange01(1.0f, 0.94f, r));
                return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            });

        static Texture2D BuildVerticalBeamTexture(int size) =>
            CreateProceduralTex("MansionVerticalBeamTex", size, mipChain: true, TextureWrapMode.Clamp, (u, v) =>
            {
                float vert = Mathf.Pow(1f - v, 1.55f) * ViewRuntimeUtils.SmoothRange01(0f, 0.14f, v);
                // Strictly feathered horizontal Gaussian-sine falloff to 0.0 at both left/right edges!
                float horiz = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI)), 2.8f);
                float streak = 0.74f + 0.26f * TileNoise(u * 6f, v * 3f, 6, 3, 419u);
                float a = Mathf.Clamp01(vert * horiz * streak);
                return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            });

        /// <summary>
        /// Tarnished antique mercury-silver mirror glass with vertical moonlight sheen, oxidized edge patina,
        /// and delicate hairline crack glint.
        /// </summary>
        static Texture2D BuildAntiqueMirrorTexture(int size) =>
            CreateProceduralTex("MansionAntiqueMirrorTex", size, mipChain: true, TextureWrapMode.Clamp, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float edge = Mathf.Clamp01(Mathf.Sqrt(dx * dx * 0.95f + dy * dy * 0.85f));
                float tarnish = ViewRuntimeUtils.SmoothRange01(0.55f, 1.02f, edge);
                float sheen = Mathf.Exp(-Mathf.Pow((u - 0.36f + v * 0.22f) / 0.18f, 2f)) * 0.36f;
                float mottle = TileNoise(u * 5f, v * 5f, 5, 5, 881u) * 0.16f;
                // Subtle diagonal hairline antique crack.
                float crackDist = Mathf.Abs((v - 0.64f) - (u - 0.52f) * 0.72f - Mathf.Sin(u * 14f) * 0.025f);
                float crack = (1f - ViewRuntimeUtils.SmoothRange01(0.006f, 0.022f, crackDist)) * ViewRuntimeUtils.SmoothRange01(0.28f, 0.45f, u) * (1f - ViewRuntimeUtils.SmoothRange01(0.76f, 0.88f, u));

                float baseVal = Mathf.Lerp(0.76f, 0.26f, tarnish) + sheen - mottle;
                baseVal = Mathf.Clamp01(baseVal * (1f - crack * 0.52f));
                float r = Mathf.Clamp01(baseVal * 0.88f + sheen * 0.12f);
                float g = Mathf.Clamp01(baseVal * 0.94f + sheen * 0.14f);
                float b = Mathf.Clamp01(baseVal * 1.04f + sheen * 0.18f);
                return new Color32(
                    (byte)Mathf.RoundToInt(r * 255f),
                    (byte)Mathf.RoundToInt(g * 255f),
                    (byte)Mathf.RoundToInt(b * 255f),
                    255);
            });

        static AudioClip BuildFireRoarLoopClip()
        {
            const int sr = TohnoVoidAudioSynth.SampleRate;
            const float dur = 4.0f;
            int len = (int)(sr * dur);
            var buf = new float[len];
            uint rng = 6199u;
            float lp1 = 0f, lp2 = 0f, bp1 = 0f, bp2 = 0f;
            float crackleEnv = 0f;
            float crackleFreq = 1900f;
            float cracklePhase = 0f;

            for (int w = 0; w < 512; w++)
            {
                rng = rng * 1664525u + 1013904223u;
                float n = ((rng >> 9) / 4194304f) - 1f;
                lp1 += (n - lp1) * 0.045f;
                lp2 += (lp1 - lp2) * 0.018f;
                bp1 += (n - bp1) * 0.24f;
                bp2 += (bp1 - bp2) * 0.08f;
            }

            const int fadeLen = 512;
            for (int i = 0; i < len + fadeLen; i++)
            {
                float t = (i % len) / (float)sr;
                float cyc = 2f * Mathf.PI * (1f / dur) * t;
                rng = rng * 1664525u + 1013904223u;
                float n = ((rng >> 9) / 4194304f) - 1f;

                lp1 += (n - lp1) * 0.045f;
                lp2 += (lp1 - lp2) * 0.018f;
                bp1 += (n - bp1) * 0.24f;
                bp2 += (bp1 - bp2) * 0.08f;

                float billow = 0.72f + 0.18f * Mathf.Sin(cyc) + 0.10f * Mathf.Sin(cyc * 3f + 0.8f);
                float roar = lp2 * 2.4f * billow + (bp1 - bp2) * 0.42f;

                if ((rng & 0x3FFu) == 0u)
                {
                    crackleEnv = 0.42f + ((rng >> 12) & 0xFFu) / 512f;
                    crackleFreq = 1500f + ((rng >> 20) & 0xFFu) * 11f;
                }
                cracklePhase += 2f * Mathf.PI * crackleFreq / sr;
                float crackle = (Mathf.Sin(cracklePhase) * 0.45f + n * 0.55f) * crackleEnv;
                crackleEnv *= 0.965f;

                float sample = Mathf.Clamp((roar + crackle * 0.55f) * 0.74f, -0.90f, 0.90f);
                if (i < len)
                {
                    buf[i] = sample;
                }
                else
                {
                    int headIdx = i - len;
                    float w = headIdx / (float)fadeLen;
                    buf[headIdx] = buf[headIdx] * w + sample * (1f - w);
                }
            }

            var clip = AudioClip.Create("MansionFireRoarLoop", buf.Length, 1, sr, stream: false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(buf, 0);
            return clip;
        }
    }
}
