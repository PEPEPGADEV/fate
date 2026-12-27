using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Angra Mainyu Phase 3 («Пожирание Фуюки») citywide world-consumption spectacle:
    /// <list type="bullet">
    /// <item>Pushes global Fuyuki shader uniforms (<c>_FbtAngraDevourOrigin</c>, <c>_FbtAngraDevourParams</c>)
    /// so every building in Fuyuki shudders, turns pitch-black obsidian with a rising blazing crimson consumption
    /// front and pulsing arterial veins, and sinks into the boiling mud.</item>
    /// <item>Renders volumetric ZWrite-On 3D shadow tendrils (<c>Fbt/Vfx/AngraDevourTendril</c>) erupting around
    /// every Fuyuki building (<see cref="MapNavGrid.Buildings"/> + <see cref="MapWorld.TryGetBuildingBounds"/>),
    /// coiling tightly around all 4 facades, clawing over rooftops, and anchoring into the street — all in 1 draw call.</item>
    /// <item>Renders terrain-hugging boiling black-mud foundation collars around every engulfed building and
    /// billowing roof smoke plumes + 6 sky-arcing siphon streams feeding directly into the moving Greater Grail.</item>
    /// </list>
    /// </summary>
    internal static class AngraFuyukiDevourView
    {
        internal const float DevourWaveSpeedMeters = 7.4f;
        internal const float DevourWaveInitialRadiusMeters = 7.5f;
        internal const float DevourWaveMaxRadiusMeters = 155f;
        internal const float MaxBuildingSinkMeters = 2.4f;

        const float NearBuildingDistMeters = 64f;
        const float MudCollarMaxDistMeters = 92f;
        const float PlumeMaxDistMeters = 58f;
        const int MaxFeedingStreams = 6;

        static readonly int IdDevourOrigin = Shader.PropertyToID("_FbtAngraDevourOrigin");
        static readonly int IdDevourParams = Shader.PropertyToID("_FbtAngraDevourParams");
        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");
        static readonly int IdPulse = Shader.PropertyToID("_Pulse");

        static readonly Color TendrilCrimson = new Color(1.55f, 0.026f, 0.046f, 1f);
        static readonly Color MudCollarCrimson = new Color(1.45f, 0.026f, 0.042f, 1f);
        static readonly Color PlumeCrimson = new Color(2.25f, 0.055f, 0.085f, 1f);

        struct BuildingSlot
        {
            public float CenterX;
            public float CenterZ;
            public float HalfX;
            public float HalfZ;
            public float GroundY;
            public float RoofY;
            public float Height;
            public float Seed;
        }

        struct FeedCandidate
        {
            public int SlotIndex;
            public float DistSq;
            public float Prog;
            public float CurRoofY;
        }

        static readonly List<BuildingSlot> buildingSlots = new List<BuildingSlot>(96);
        static readonly FeedCandidate[] topFeeders = new FeedCandidate[MaxFeedingStreams];
        static MapNavGrid cachedNav;
        static MapWorld cachedMap;
        static bool globalsActive;
        static bool reloadHooked;
        static float animClock;

        static Material tendrilMat;
        static GameObject tendrilGo;
        static Mesh tendrilMesh;
        static MeshRenderer tendrilRenderer;
        static MaterialPropertyBlock tendrilProps;

        static GameObject mudCollarGo;
        static Mesh mudCollarMesh;
        static MeshRenderer mudCollarRenderer;
        static MaterialPropertyBlock mudCollarProps;

        static GameObject plumeGo;
        static Mesh plumeMesh;
        static MeshRenderer plumeRenderer;
        static MaterialPropertyBlock plumeProps;

        // Reusable zero-GC dynamic mesh scratch lists
        static readonly List<Vector3> tVerts = new List<Vector3>(16384);
        static readonly List<Vector3> tNormals = new List<Vector3>(16384);
        static readonly List<Vector2> tUvs = new List<Vector2>(16384);
        static readonly List<Color> tColors = new List<Color>(16384);
        static readonly List<int> tTris = new List<int>(65536);

        static readonly List<Vector3> mVerts = new List<Vector3>(4096);
        static readonly List<Vector2> mUvs = new List<Vector2>(4096);
        static readonly List<Color> mColors = new List<Color>(4096);
        static readonly List<int> mTris = new List<int>(8192);

        static readonly List<Vector3> pVerts = new List<Vector3>(4096);
        static readonly List<Vector2> pUvs = new List<Vector2>(4096);
        static readonly List<Color> pColors = new List<Color>(4096);
        static readonly List<int> pTris = new List<int>(8192);

        static readonly Vector3[] spinePts = new Vector3[24];
        static readonly float[] spineRad = new float[24];

        internal static Material GetTendrilMaterial()
        {
            if (tendrilMat != null) return tendrilMat;
            EnsureReloadHook();
            var shader = ViewRuntimeUtils.ResolveShader("Vfx/AngraDevourTendril", "Fbt/Vfx/AngraDevourTendril");
            if (shader == null) return null;
            tendrilMat = new Material(shader)
            {
                name = "AngraDevourTendrilMat",
                hideFlags = HideFlags.HideAndDontSave,
            };
            tendrilMat.SetColor(IdPrimaryColor, new Color(0.009f, 0.002f, 0.007f, 1f));
            tendrilMat.SetColor(IdAccentColor, TendrilCrimson);
            return tendrilMat;
        }

        internal static void Prewarm()
        {
            var mat = GetTendrilMaterial();
            if (mat != null) VfxPlayer.EnqueueMaterialWarmup(mat);
        }

        internal static void Update(
            Simulation world,
            Num.Vector2 bossPosSim,
            bool phase3Active,
            float phase3Elapsed,
            Num.Vector2 phase3OriginSim,
            Vector3 camPos,
            float dt,
            bool paused,
            bool suppressWorldVisuals)
        {
            if (!phase3Active || world == null || suppressWorldVisuals)
            {
                Hide();
                return;
            }

            if (!paused) animClock += dt;

            float intensity = ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01(phase3Elapsed / 1.15f));
            float waveRadiusM = Mathf.Min(DevourWaveMaxRadiusMeters, DevourWaveInitialRadiusMeters + phase3Elapsed * DevourWaveSpeedMeters);
            float ox = phase3OriginSim.X * WorldScale.MetersPerUnit;
            float oz = phase3OriginSim.Y * WorldScale.MetersPerUnit;
            float oy = DarkSakuraCorruptionView.SampleGroundY(world.Nav, ox, oz);
            float pulse = 0.85f + 0.15f * Mathf.Sin(animClock * 3.6f);

            Shader.SetGlobalVector(IdDevourOrigin, new Vector4(ox, oy, oz, waveRadiusM));
            Shader.SetGlobalVector(IdDevourParams, new Vector4(intensity, animClock, MaxBuildingSinkMeters, pulse));
            globalsActive = true;
            FuyukiWinterTheme.SetDevourMaterialSwapRequired(MapWorld.Current, true);

            var tMat = GetTendrilMaterial();
            var mudMat = DarkSakuraCorruptionView.GetAuraGroundMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (tMat == null || mudMat == null || aerialMat == null)
            {
                HideMeshesOnly();
                return;
            }

            EnsureBuildingSlots(world);
            if (buildingSlots.Count == 0)
            {
                HideMeshesOnly();
                return;
            }

            EnsureMeshObjects(tMat, mudMat, aerialMat);

            tVerts.Clear(); tNormals.Clear(); tUvs.Clear(); tColors.Clear(); tTris.Clear();
            mVerts.Clear(); mUvs.Clear(); mColors.Clear(); mTris.Clear();
            pVerts.Clear(); pUvs.Clear(); pColors.Clear(); pTris.Clear();

            int feedCount = 0;
            float bx = bossPosSim.X * WorldScale.MetersPerUnit;
            float bz = bossPosSim.Y * WorldScale.MetersPerUnit;
            float by = DarkSakuraCorruptionView.SampleGroundY(world.Nav, bx, bz);
            Vector3 bossCrownWorld = new Vector3(bx, by + 5.15f, bz);

            float nearDistSq = NearBuildingDistMeters * NearBuildingDistMeters;
            float mudDistSq = MudCollarMaxDistMeters * MudCollarMaxDistMeters;
            float plumeDistSq = PlumeMaxDistMeters * PlumeMaxDistMeters;

            for (int i = 0; i < buildingSlots.Count; i++)
            {
                var slot = buildingSlots[i];
                float dxO = slot.CenterX - ox;
                float dzO = slot.CenterZ - oz;
                float distO = Mathf.Sqrt(dxO * dxO + dzO * dzO);
                float jitter = Mathf.Sin(slot.CenterX * 0.11f + slot.CenterZ * 0.09f) * 2.4f
                    + Mathf.Cos(slot.CenterX * 0.07f - slot.CenterZ * 0.13f) * 1.8f;
                float localProg = Mathf.Clamp01((waveRadiusM + jitter - distO) / 14.0f) * intensity;
                if (localProg <= 0.015f) continue;

                float dxC = slot.CenterX - camPos.x;
                float dzC = slot.CenterZ - camPos.z;
                float camDistSq = dxC * dxC + dzC * dzC;
                bool isNear = camDistSq <= nearDistSq;

                float sinkM = ComputeBuildingSinkMeters(localProg, slot.RoofY, slot.Height);
                float curRoofY = Mathf.Max(slot.GroundY + 1.25f, slot.RoofY - sinkM);
                float curHeight = Mathf.Max(1.25f, curRoofY - slot.GroundY);

                // 1) Volumetric 3D constrictor coils + street-root anchors around this building
                AppendBuildingTendrils(in slot, localProg, curRoofY, curHeight, isNear);

                // 2) Boiling obsidian-crimson mud collar hugging the building's base on sidewalks/streets
                if (camDistSq <= mudDistSq)
                    AppendBuildingMudCollar(world.Nav, in slot, localProg);

                // 3) Rising devouring smoke/crimson wisps billowing off engulfed roofs
                if (camDistSq <= plumeDistSq && localProg > 0.16f)
                    AppendBuildingRoofPlumes(in slot, localProg, curRoofY, camPos);

                // Track the closest engulfed buildings to siphon crimson energy streams straight into the Greater Grail
                if (localProg > 0.22f)
                {
                    float dxB = slot.CenterX - bx;
                    float dzB = slot.CenterZ - bz;
                    float bossDistSq = dxB * dxB + dzB * dzB;
                    if (bossDistSq > 12f && bossDistSq < 56f * 56f)
                        InsertFeedCandidate(i, bossDistSq, localProg, curRoofY, ref feedCount);
                }
            }

            // 4) Siphon leyline ribbons streaming from the nearest engulfed Fuyuki buildings directly into Angra Mainyu
            for (int f = 0; f < feedCount; f++)
            {
                var fc = topFeeders[f];
                var slot = buildingSlots[fc.SlotIndex];
                AppendFeedingStream(in slot, fc.CurRoofY, fc.Prog, bossCrownWorld, camPos, f);
            }

            UploadTendrilMesh(pulse);
            UploadMudCollarMesh(intensity);
            UploadPlumeMesh(intensity);
        }

        /// <summary>Matches the shader sink curve in <c>FbtApplyBuildingAngraDevour</c> so tendrils stay locked onto collapsing roofs.</summary>
        static float ComputeBuildingSinkMeters(float localProg, float roofY, float height)
        {
            float upperMask = ViewRuntimeUtils.SmoothRange01(0.85f, 6.2f, roofY);
            float s = ViewRuntimeUtils.SmoothRange01(0.24f, 1.0f, localProg);
            s = s * s * (3f - 2f * s);
            return Mathf.Min(height * 0.42f, s * MaxBuildingSinkMeters * upperMask);
        }

        static void AppendBuildingTendrils(in BuildingSlot slot, float prog, float curRoofY, float curHeight, bool isNear)
        {
            float growT = ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01(prog / 0.48f));
            if (growT <= 0.02f) return;

            float perimeter = Mathf.Sqrt(slot.HalfX * slot.HalfX + slot.HalfZ * slot.HalfZ);
            float scaleRad = Mathf.Clamp(0.28f + perimeter * 0.026f, 0.30f, 0.54f);
            // Coherent chiral twist per building (all main coils wrap in the SAME direction like giant clutching fingers!)
            float chirality = slot.Seed >= 0.5f ? 1f : -1f;
            int coilCount = isNear ? 4 : 2;
            int coilSegs = isNear ? 22 : 10;
            int tubeSides = isNear ? 6 : 4;

            // A) Massive sculpted constrictor tentacles erupting from the mud collar, hugging all 4 facades,
            //    and hooking their razor-sharp claws over the rooftop to drag the building downward.
            for (int c = 0; c < coilCount; c++)
            {
                float frac = c / (float)coilCount;
                float startAng = frac * Mathf.PI * 2f + slot.Seed * 6.283f;
                float turns = (0.76f + 0.24f * Hash01(slot.Seed * 37.1f + c * 3.17f)) * chirality;
                float baseR = (isNear ? scaleRad : scaleRad * 1.28f) * (0.90f + 0.22f * Hash01(slot.Seed * 19.3f + c * 5.1f));
                float coilSeed = Hash01(slot.Seed * 53.7f + c * 7.3f);
                float climbReach = Mathf.Clamp01(growT * (0.90f + 0.20f * coilSeed));
                if (climbReach <= 0.04f) continue;

                float padBase = 0.85f;
                float padWall = 0.24f + baseR * 0.42f;

                for (int s = 0; s <= coilSegs; s++)
                {
                    float u = s / (float)coilSegs;
                    float uEff = u * climbReach;

                    // Superellipse rounded-rectangle perimeter cleanly hugging building facades
                    float ang = startAng + uEff * turns * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    float rx = SignedPow(ca, 0.52f);
                    float rz = SignedPow(sa, 0.52f);

                    // Subtle organic muscular breathing wave along the spine
                    float writhe = Mathf.Sin(uEff * 7.5f - animClock * 3.0f + coilSeed * 19f) * 0.14f * Mathf.Sin(u * Mathf.PI);
                    float squeeze = 1f - prog * 0.05f;

                    // Top 26% hooks sharply INWARD OVER the rooftop like giant clawed black fingers biting into the roof!
                    float roofHook = ViewRuntimeUtils.SmoothRange01(0.72f, 1.0f, uEff);
                    float radialScale = Mathf.Lerp(1.0f, 0.24f, roofHook) * squeeze;
                    float wallPad = Mathf.Lerp(padBase, padWall, Mathf.Clamp01(uEff * 3.5f)) * (1f - roofHook * 0.82f);

                    float px = slot.CenterX + rx * ((slot.HalfX + wallPad) * radialScale) + ca * writhe;
                    float pz = slot.CenterZ + rz * ((slot.HalfZ + wallPad) * radialScale) + sa * writhe;

                    float yFrac = Mathf.Clamp01(uEff / 0.78f);
                    float yWave = Mathf.Sin(uEff * 8.5f - animClock * 2.5f + c * 2.1f) * 0.18f * (1f - roofHook);
                    float roofClawArch = roofHook > 0f ? Mathf.Sin(roofHook * Mathf.PI) * 0.62f - roofHook * 0.18f : 0f;
                    float py = slot.GroundY - 0.16f + yFrac * (curHeight + 0.14f) + yWave + roofClawArch;
                    if (roofHook > 0.30f) py = Mathf.Max(py, curRoofY + 0.08f);

                    spinePts[s] = new Vector3(px, py, pz);
                    // Thick muscular root tapering cleanly to a razor-sharp claw tip
                    float rootFlare = 1f + 0.38f * Mathf.Pow(1f - u, 3.2f);
                    float taper = Mathf.Pow(1f - u, 0.78f);
                    float pulseMuscle = 1f + 0.14f * Mathf.Sin(u * 12f - animClock * 3.8f + coilSeed * 11f);
                    spineRad[s] = Mathf.Max(0.032f, baseR * rootFlare * taper * pulseMuscle * (0.48f + 0.52f * climbReach));
                }

                Emit3dTube(coilSegs, tubeSides, prog, coilSeed, tipBoost: 1f);
            }

            if (!isNear) return;

            // B) 2 grounded muscular root-claws creeping across the boiling mud collar & clamping onto the lower stories
            const int anchorSegs = 12;
            for (int a = 0; a < 2; a++)
            {
                float aSeed = Hash01(slot.Seed * 83.1f + a * 11.7f);
                float sideAng = (a * Mathf.PI) + slot.Seed * 6.283f + 0.65f;
                float ca = Mathf.Cos(sideAng);
                float sa = Mathf.Sin(sideAng);
                float rx = SignedPow(ca, 0.52f);
                float rz = SignedPow(sa, 0.52f);

                float streetReach = 1.85f + aSeed * 1.15f;
                float clampH = Mathf.Min(curHeight * 0.78f, 4.6f);
                Vector3 p0 = new Vector3(
                    slot.CenterX + rx * (slot.HalfX + streetReach),
                    slot.GroundY - 0.15f,
                    slot.CenterZ + rz * (slot.HalfZ + streetReach));
                Vector3 p1 = new Vector3(
                    slot.CenterX + rx * (slot.HalfX + streetReach * 0.62f),
                    slot.GroundY + clampH * 0.42f,
                    slot.CenterZ + rz * (slot.HalfZ + streetReach * 0.62f));
                Vector3 p2 = new Vector3(
                    slot.CenterX + rx * (slot.HalfX + 0.45f),
                    slot.GroundY + clampH * 0.88f,
                    slot.CenterZ + rz * (slot.HalfZ + 0.45f));
                Vector3 p3 = new Vector3(
                    slot.CenterX + rx * (slot.HalfX * 0.92f),
                    slot.GroundY + clampH,
                    slot.CenterZ + rz * (slot.HalfZ * 0.92f));

                float anchorGrow = ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((prog - 0.04f) / 0.40f));
                if (anchorGrow <= 0.04f) continue;

                float baseR = scaleRad * (0.95f + 0.18f * aSeed);
                for (int s = 0; s <= anchorSegs; s++)
                {
                    float u = s / (float)anchorSegs;
                    float t = u * anchorGrow;
                    float omt = 1f - t;
                    Vector3 pt = (omt * omt * omt) * p0
                        + (3f * omt * omt * t) * p1
                        + (3f * omt * t * t) * p2
                        + (t * t * t) * p3;
                    float sway = Mathf.Sin(t * 6.5f - animClock * 3.4f + aSeed * 14f) * 0.16f * Mathf.Sin(t * Mathf.PI);
                    pt.x += -sa * sway;
                    pt.z += ca * sway;
                    spinePts[s] = pt;
                    spineRad[s] = Mathf.Max(0.035f, baseR * Mathf.Pow(1f - u, 0.72f) * (0.50f + 0.50f * anchorGrow));
                }

                Emit3dTube(anchorSegs, 5, prog, aSeed, tipBoost: 0.85f);
            }
        }

        static void Emit3dTube(int segs, int sides, float devourProg, float seed, float tipBoost)
        {
            int baseVert = tVerts.Count;
            Color vCol = new Color(devourProg, seed, tipBoost, 1f);

            for (int s = 0; s <= segs; s++)
            {
                Vector3 cur = spinePts[s];
                Vector3 tang = s == 0
                    ? (spinePts[1] - cur)
                    : (s == segs ? (cur - spinePts[s - 1]) : (spinePts[s + 1] - spinePts[s - 1]));
                if (tang.sqrMagnitude < 1e-6f) tang = Vector3.up;
                else tang.Normalize();

                Vector3 refUp = Mathf.Abs(tang.y) < 0.92f ? Vector3.up : Vector3.right;
                Vector3 sideA = Vector3.Cross(tang, refUp).normalized;
                Vector3 sideB = Vector3.Cross(tang, sideA).normalized;

                float r = spineRad[s];
                float vCoord = s / (float)segs;
                float twist = vCoord * 3.2f + seed * 6.283f;

                for (int k = 0; k <= sides; k++)
                {
                    float uCoord = k / (float)sides;
                    float a = uCoord * Mathf.PI * 2f + twist;
                    Vector3 n = sideA * Mathf.Cos(a) + sideB * Mathf.Sin(a);
                    tVerts.Add(cur + n * r);
                    tNormals.Add(n);
                    tUvs.Add(new Vector2(uCoord, vCoord));
                    tColors.Add(vCol);
                }
            }

            int ringStride = sides + 1;
            for (int s = 0; s < segs; s++)
            {
                int r0 = baseVert + s * ringStride;
                int r1 = r0 + ringStride;
                for (int k = 0; k < sides; k++)
                {
                    int v00 = r0 + k;
                    int v01 = v00 + 1;
                    int v10 = r1 + k;
                    int v11 = v10 + 1;
                    tTris.Add(v00); tTris.Add(v10); tTris.Add(v11);
                    tTris.Add(v00); tTris.Add(v11); tTris.Add(v01);
                }
            }
        }

        static void AppendBuildingMudCollar(MapNavGrid nav, in BuildingSlot slot, float prog)
        {
            const int segs = 16;
            float expand = ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01(prog / 0.42f));
            if (expand <= 0.03f) return;

            float skirt = Mathf.Lerp(0.55f, 2.35f, expand);
            float innerScale = 0.72f;
            int baseVert = mVerts.Count;
            Color innerCol = new Color(1f, 1f, 1f, Mathf.Clamp01(expand * 0.96f));
            Color outerCol = new Color(1f, 1f, 1f, Mathf.Clamp01(expand * 0.90f));

            for (int a = 0; a <= segs; a++)
            {
                float af = a / (float)segs;
                float ang = af * Mathf.PI * 2f;
                float rx = SignedPow(Mathf.Cos(ang), 0.56f);
                float rz = SignedPow(Mathf.Sin(ang), 0.56f);
                float lobe = 1f + 0.14f * Mathf.Sin(ang * 5f + slot.Seed * 17f) + 0.08f * Mathf.Cos(ang * 3f - slot.Seed * 11f);

                float ix = slot.CenterX + rx * (slot.HalfX * innerScale);
                float iz = slot.CenterZ + rz * (slot.HalfZ * innerScale);
                float iy = DarkSakuraCorruptionView.SampleGroundY(nav, ix, iz) + 0.068f;

                float ox = slot.CenterX + rx * (slot.HalfX + skirt * lobe);
                float oz = slot.CenterZ + rz * (slot.HalfZ + skirt * lobe);
                float oy = DarkSakuraCorruptionView.SampleGroundY(nav, ox, oz) + 0.062f;

                mVerts.Add(new Vector3(ix, iy, iz));
                mUvs.Add(new Vector2(0.18f, af));
                mColors.Add(innerCol);

                mVerts.Add(new Vector3(ox, oy, oz));
                mUvs.Add(new Vector2(0.96f, af));
                mColors.Add(outerCol);
            }

            for (int a = 0; a < segs; a++)
            {
                int v0 = baseVert + a * 2;
                mTris.Add(v0); mTris.Add(v0 + 1); mTris.Add(v0 + 3);
                mTris.Add(v0); mTris.Add(v0 + 3); mTris.Add(v0 + 2);
            }
        }

        static void AppendBuildingRoofPlumes(in BuildingSlot slot, float prog, float curRoofY, Vector3 camPos)
        {
            const int plumeCount = 2;
            const int segs = 6;
            float plumeAlpha = ViewRuntimeUtils.SmoothRange01(0.16f, 0.52f, prog) * 0.82f;
            if (plumeAlpha <= 0.02f) return;

            for (int p = 0; p < plumeCount; p++)
            {
                float seed = Hash01(slot.Seed * 41.3f + p * 9.1f);
                float ang = seed * Mathf.PI * 2f + p * Mathf.PI;
                float ox = slot.CenterX + Mathf.Cos(ang) * slot.HalfX * 0.42f;
                float oz = slot.CenterZ + Mathf.Sin(ang) * slot.HalfZ * 0.42f;
                float heightM = 3.2f + seed * 2.8f;

                int baseVert = pVerts.Count;
                Vector3 prev = new Vector3(ox, curRoofY - 0.1f, oz);
                for (int s = 0; s <= segs; s++)
                {
                    float vf = s / (float)segs;
                    float sway = Mathf.Sin(vf * 5.2f - animClock * 2.9f + seed * 16f) * (0.45f + vf * 0.65f);
                    Vector3 cur = new Vector3(
                        ox + Mathf.Cos(ang + vf * 1.4f) * sway,
                        curRoofY - 0.1f + vf * heightM,
                        oz + Mathf.Sin(ang + vf * 1.4f) * sway);

                    Vector3 tang = s == 0 ? Vector3.up : (cur - prev).normalized;
                    if (tang.sqrMagnitude < 1e-5f) tang = Vector3.up;
                    prev = cur;

                    Vector3 perp = Vector3.Cross(tang, (camPos - cur).normalized);
                    if (perp.sqrMagnitude < 1e-4f) perp = Vector3.right;
                    else perp.Normalize();

                    float halfW = Mathf.Lerp(0.42f, 0.06f, Mathf.Pow(vf, 0.78f));
                    float a = plumeAlpha * (1f - vf * 0.25f);
                    pVerts.Add(cur - perp * halfW);
                    pVerts.Add(cur + perp * halfW);
                    pUvs.Add(new Vector2(0f, vf));
                    pUvs.Add(new Vector2(1f, vf));
                    var col = new Color(1f, 1f, 1f, a);
                    pColors.Add(col);
                    pColors.Add(col);
                }

                for (int s = 0; s < segs; s++)
                {
                    int v0 = baseVert + s * 2;
                    pTris.Add(v0); pTris.Add(v0 + 2); pTris.Add(v0 + 3);
                    pTris.Add(v0); pTris.Add(v0 + 3); pTris.Add(v0 + 1);
                }
            }
        }

        static void AppendFeedingStream(
            in BuildingSlot slot, float curRoofY, float prog, Vector3 bossCrownWorld, Vector3 camPos, int streamIdx)
        {
            const int segs = 14;
            float streamAlpha = ViewRuntimeUtils.SmoothRange01(0.22f, 0.55f, prog) * 0.90f;
            if (streamAlpha <= 0.02f) return;

            Vector3 start = new Vector3(slot.CenterX, curRoofY + 0.35f, slot.CenterZ);
            Vector3 chord = bossCrownWorld - start;
            float dist = Mathf.Max(1f, chord.magnitude);
            Vector3 fwd = chord / dist;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();

            float arcLift = Mathf.Clamp(dist * 0.24f, 2.2f, 6.8f);
            float seed = slot.Seed * 17.3f + streamIdx * 2.41f;

            int baseVert = pVerts.Count;
            Vector3 prev = start;
            for (int s = 0; s <= segs; s++)
            {
                float vf = s / (float)segs;
                float arch = Mathf.Sin(vf * Mathf.PI);
                float wave = Mathf.Sin(vf * 7.0f - animClock * 4.4f + seed) * (0.45f * arch);
                Vector3 cur = Vector3.Lerp(start, bossCrownWorld, vf)
                    + Vector3.up * (arch * arcLift + Mathf.Cos(vf * 5.0f - animClock * 3.1f + seed) * 0.25f * arch)
                    + side * wave;

                Vector3 tang = s == 0 ? fwd : (cur - prev).normalized;
                if (tang.sqrMagnitude < 1e-5f) tang = fwd;
                prev = cur;

                Vector3 perp = Vector3.Cross(tang, (camPos - cur).normalized);
                if (perp.sqrMagnitude < 1e-4f) perp = Vector3.up;
                else perp.Normalize();

                float halfW = Mathf.Lerp(0.40f, 0.18f, vf) * (0.78f + 0.35f * arch);
                float a = streamAlpha * Mathf.Clamp01(vf * 6f) * Mathf.Clamp01((1f - vf) * 6f + 0.25f);
                pVerts.Add(cur - perp * halfW);
                pVerts.Add(cur + perp * halfW);
                pUvs.Add(new Vector2(0f, vf));
                pUvs.Add(new Vector2(1f, vf));
                var col = new Color(1f, 1f, 1f, a);
                pColors.Add(col);
                pColors.Add(col);
            }

            for (int s = 0; s < segs; s++)
            {
                int v0 = baseVert + s * 2;
                pTris.Add(v0); pTris.Add(v0 + 2); pTris.Add(v0 + 3);
                pTris.Add(v0); pTris.Add(v0 + 3); pTris.Add(v0 + 1);
            }
        }

        static void InsertFeedCandidate(int slotIdx, float distSq, float prog, float curRoofY, ref int count)
        {
            if (count < MaxFeedingStreams)
            {
                topFeeders[count++] = new FeedCandidate { SlotIndex = slotIdx, DistSq = distSq, Prog = prog, CurRoofY = curRoofY };
                return;
            }
            int worstIdx = 0;
            float worstDist = topFeeders[0].DistSq;
            for (int i = 1; i < MaxFeedingStreams; i++)
            {
                if (topFeeders[i].DistSq > worstDist)
                {
                    worstDist = topFeeders[i].DistSq;
                    worstIdx = i;
                }
            }
            if (distSq < worstDist)
                topFeeders[worstIdx] = new FeedCandidate { SlotIndex = slotIdx, DistSq = distSq, Prog = prog, CurRoofY = curRoofY };
        }

        static void UploadTendrilMesh(float pulse)
        {
            if (tVerts.Count == 0)
            {
                if (tendrilGo != null && tendrilGo.activeSelf) tendrilGo.SetActive(false);
                return;
            }
            tendrilMesh.Clear(false);
            tendrilMesh.SetVertices(tVerts);
            tendrilMesh.SetNormals(tNormals);
            tendrilMesh.SetUVs(0, tUvs);
            tendrilMesh.SetColors(tColors);
            tendrilMesh.SetTriangles(tTris, 0, true);
            tendrilMesh.RecalculateBounds();
            tendrilProps.Clear();
            tendrilProps.SetColor(IdAccentColor, TendrilCrimson);
            tendrilProps.SetFloat(IdPulse, pulse);
            tendrilRenderer.SetPropertyBlock(tendrilProps);
            if (!tendrilGo.activeSelf) tendrilGo.SetActive(true);
        }

        static void UploadMudCollarMesh(float intensity)
        {
            if (mVerts.Count == 0)
            {
                if (mudCollarGo != null && mudCollarGo.activeSelf) mudCollarGo.SetActive(false);
                return;
            }
            mudCollarMesh.Clear(false);
            mudCollarMesh.SetVertices(mVerts);
            mudCollarMesh.SetUVs(0, mUvs);
            mudCollarMesh.SetColors(mColors);
            mudCollarMesh.SetTriangles(mTris, 0, true);
            mudCollarMesh.RecalculateBounds();
            mudCollarProps.Clear();
            mudCollarProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
            mudCollarProps.SetColor(IdAccentColor, MudCollarCrimson);
            mudCollarProps.SetFloat(IdMode, 0f);
            mudCollarProps.SetFloat(IdProgress, 0.88f);
            mudCollarProps.SetFloat(IdAlpha, 0.94f * intensity);
            mudCollarProps.SetFloat(IdSeed, 13.7f);
            mudCollarRenderer.SetPropertyBlock(mudCollarProps);
            if (!mudCollarGo.activeSelf) mudCollarGo.SetActive(true);
        }

        static void UploadPlumeMesh(float intensity)
        {
            if (pVerts.Count == 0)
            {
                if (plumeGo != null && plumeGo.activeSelf) plumeGo.SetActive(false);
                return;
            }
            plumeMesh.Clear(false);
            plumeMesh.SetVertices(pVerts);
            plumeMesh.SetUVs(0, pUvs);
            plumeMesh.SetColors(pColors);
            plumeMesh.SetTriangles(pTris, 0, true);
            plumeMesh.RecalculateBounds();
            plumeProps.Clear();
            plumeProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            plumeProps.SetColor(IdAccentColor, PlumeCrimson);
            plumeProps.SetFloat(IdMode, 1f);
            plumeProps.SetFloat(IdProgress, 0.86f);
            plumeProps.SetFloat(IdAlpha, 0.92f * intensity);
            plumeProps.SetFloat(IdSeed, 21.3f);
            plumeRenderer.SetPropertyBlock(plumeProps);
            if (!plumeGo.activeSelf) plumeGo.SetActive(true);
        }

        static void EnsureBuildingSlots(Simulation world)
        {
            var nav = world?.Nav;
            var map = MapWorld.Current;
            if (nav == cachedNav && map == cachedMap && buildingSlots.Count > 0) return;

            cachedNav = nav;
            cachedMap = map;
            buildingSlots.Clear();
            if (nav == null || !nav.IsLoaded) return;

            float s = WorldScale.MetersPerUnit;
            var defs = nav.Buildings;
            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                if (def == null || def.Zone != MapNavGrid.ZoneArena) continue;

                float cx, cz, hx, hz, groundY, roofY;
                if (map != null && map.TryGetBuildingBounds(def.Id, out var wb) && wb.size.sqrMagnitude > 0.5f)
                {
                    cx = wb.center.x;
                    cz = wb.center.z;
                    hx = Mathf.Clamp(wb.extents.x, 1.1f, 18f);
                    hz = Mathf.Clamp(wb.extents.z, 1.1f, 18f);
                    groundY = DarkSakuraCorruptionView.SampleGroundY(nav, cx, cz);
                    roofY = Mathf.Max(groundY + 2.4f, wb.max.y);
                }
                else
                {
                    cx = def.Center.X * s;
                    cz = def.Center.Y * s;
                    hx = Mathf.Clamp((def.Max.X - def.Min.X) * s * 0.5f, 1.1f, 18f);
                    hz = Mathf.Clamp((def.Max.Y - def.Min.Y) * s * 0.5f, 1.1f, 18f);
                    groundY = DarkSakuraCorruptionView.SampleGroundY(nav, cx, cz);
                    roofY = groundY + 4.8f;
                }

                float height = Mathf.Max(2.2f, roofY - groundY);
                buildingSlots.Add(new BuildingSlot
                {
                    CenterX = cx,
                    CenterZ = cz,
                    HalfX = hx,
                    HalfZ = hz,
                    GroundY = groundY,
                    RoofY = roofY,
                    Height = height,
                    Seed = Hash01(i * 1.6180339f + cx * 0.031f - cz * 0.027f),
                });
            }

            // Include iconic Outskirts Castle landmark if present in MapWorld so even the skyline is engulfed!
            if (map != null)
            {
                var outskirts = map.transform.Find("OutskirtsPort");
                var castle = outskirts != null ? outskirts.Find("outskirts_castle") : null;
                var mr = castle != null ? castle.GetComponent<MeshRenderer>() : null;
                if (mr != null && mr.gameObject.activeInHierarchy)
                {
                    var wb = mr.bounds;
                    if (wb.size.y >= 3.0f)
                    {
                        float gy = wb.min.y;
                        buildingSlots.Add(new BuildingSlot
                        {
                            CenterX = wb.center.x,
                            CenterZ = wb.center.z,
                            HalfX = Mathf.Clamp(wb.extents.x * 0.85f, 2f, 22f),
                            HalfZ = Mathf.Clamp(wb.extents.z * 0.85f, 2f, 22f),
                            GroundY = gy,
                            RoofY = wb.max.y,
                            Height = Mathf.Max(4f, wb.max.y - gy),
                            Seed = 0.773f,
                        });
                    }
                }
            }
        }

        static void EnsureMeshObjects(Material tMat, Material mudMat, Material aerialMat)
        {
            EnsureReloadHook();
            if (tendrilGo == null)
            {
                tendrilGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraFuyukiDevourTendrils", tMat, out tendrilMesh, out tendrilRenderer);
                tendrilMesh.indexFormat = IndexFormat.UInt32;
                tendrilMesh.MarkDynamic();
                tendrilProps = new MaterialPropertyBlock();
            }
            if (mudCollarGo == null)
            {
                mudCollarGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraFuyukiDevourMudCollars", mudMat, out mudCollarMesh, out mudCollarRenderer);
                mudCollarMesh.indexFormat = IndexFormat.UInt32;
                mudCollarMesh.MarkDynamic();
                mudCollarProps = new MaterialPropertyBlock();
            }
            if (plumeGo == null)
            {
                plumeGo = DarkSakuraCorruptionView.CreateVfxMeshObject("AngraFuyukiDevourPlumes", aerialMat, out plumeMesh, out plumeRenderer);
                plumeMesh.indexFormat = IndexFormat.UInt32;
                plumeMesh.MarkDynamic();
                plumeProps = new MaterialPropertyBlock();
            }
        }

        static void HideMeshesOnly()
        {
            if (tendrilGo != null && tendrilGo.activeSelf) tendrilGo.SetActive(false);
            if (mudCollarGo != null && mudCollarGo.activeSelf) mudCollarGo.SetActive(false);
            if (plumeGo != null && plumeGo.activeSelf) plumeGo.SetActive(false);
        }

        internal static void Hide()
        {
            HideMeshesOnly();
            if (globalsActive)
            {
                globalsActive = false;
                Shader.SetGlobalVector(IdDevourOrigin, Vector4.zero);
                Shader.SetGlobalVector(IdDevourParams, Vector4.zero);
                FuyukiWinterTheme.SetDevourMaterialSwapRequired(MapWorld.Current, false);
            }
        }

        internal static void Dispose()
        {
            Hide();
            ViewRuntimeUtils.DestroySafe(tendrilGo); tendrilGo = null; tendrilRenderer = null;
            ViewRuntimeUtils.DestroySafe(tendrilMesh); tendrilMesh = null;
            ViewRuntimeUtils.DestroySafe(mudCollarGo); mudCollarGo = null; mudCollarRenderer = null;
            ViewRuntimeUtils.DestroySafe(mudCollarMesh); mudCollarMesh = null;
            ViewRuntimeUtils.DestroySafe(plumeGo); plumeGo = null; plumeRenderer = null;
            ViewRuntimeUtils.DestroySafe(plumeMesh); plumeMesh = null;
            ViewRuntimeUtils.DestroySafe(tendrilMat); tendrilMat = null;
            buildingSlots.Clear();
            cachedNav = null;
            cachedMap = null;
            tVerts.Clear(); tNormals.Clear(); tUvs.Clear(); tColors.Clear(); tTris.Clear();
            mVerts.Clear(); mUvs.Clear(); mColors.Clear(); mTris.Clear();
            pVerts.Clear(); pUvs.Clear(); pColors.Clear(); pTris.Clear();
            animClock = 0f;
        }

        static void EnsureReloadHook()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }

        static float SignedPow(float v, float p) =>
            v >= 0f ? Mathf.Pow(v, p) : -Mathf.Pow(-v, p);

        static float Hash01(float n)
        {
            float s = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }
    }
}
