using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the Gothic Stone Causeway leading from the SW Arena Castle Threshold up to the
    /// Einzbern Castle forecourt (X in [-118.5, -80.0], Z in [-45.5, -2.0]):
    /// 1. Trims legacy outskirts_roads inside the castle approach rect via FindOriginalMesh.
    /// 2. Fits a smooth Catmull-Rom spline with strictly monotonic elevation between the arena exit
    ///    and the castle entrance threshold.
    /// 3. Generates a 3.40m crowned Gothic stone carriageway, +0.16m flanking curbs with 2.60m deep
    ///    retaining shoulders, and 6 pairs of roadside stone lanterns.
    /// 4. Conforms outskirts_ground under &amp; alongside the causeway, clears clipping inst_* trees,
    ///    and registers 3 near-arena CastleRoadLights in StreetLamps.prefab.
    /// </summary>
    public static class FuyukiCastleRoadBuilder
    {
        public const string OutskirtsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab";
        public const string OutskirtsMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/OutskirtsPort_meshes.asset";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string CastleRoadMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiCastleRoadMeshes.asset";

        const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string TombGraniteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";

        const float HalfRoadWidth = 1.70f;
        const float CrownEdgeWidth = 1.45f;
        const float CurbWidth = 0.36f;
        const float CurbHeight = 0.16f;
        const float ShoulderOutWidth = 0.16f;
        const float ShoulderSkirtDepth = 2.60f;
        const float ConformInnerDist = 2.45f;
        const float ConformOuterDist = 5.50f;
        const float TreeClearRadius = 3.40f;
        const int SplineSampleCount = 72;

        static readonly Rect CastleApproachTrimRect = new Rect(-118.5f, -45.5f, 38.5f, 43.5f);
        static readonly float[] LanternPairParams = { 0.14f, 0.29f, 0.44f, 0.59f, 0.74f, 0.90f };
        static readonly float[] NightLightParams = { 0.14f, 0.36f, 0.58f };

        struct SplineSample
        {
            public Vector3 Pos;
            public Vector3 ForwardXZ;
            public Vector3 RightXZ;
            public float T;
        }

        [MenuItem("Fbt/Map/Rebuild Castle Approach Road", priority = 55)]
        public static void RebuildAll()
        {
            var gothicStoneMat = AssetDatabase.LoadAssetAtPath<Material>(GothicStoneMatPath);
            var curbStoneMat = AssetDatabase.LoadAssetAtPath<Material>(TombGraniteMatPath) ?? gothicStoneMat;
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            if (gothicStoneMat == null || glowMat == null)
            {
                Debug.LogError("FuyukiCastleRoadBuilder: missing required materials (fuyuki_gothic_stone or fuyuki_lantern_glow).");
                return;
            }

            var outLib = FuyukiDistrictUtils.LoadAssetMeshLookup(OutskirtsMeshesPath);
            if (outLib.Count == 0)
            {
                Debug.LogError($"FuyukiCastleRoadBuilder: failed to load {OutskirtsMeshesPath}.");
                return;
            }

            Mesh trimmedRoads;
            Mesh shapedGround;
            Mesh roadMesh;
            Mesh curbMesh;
            Mesh lanternFrameMesh;
            Mesh lanternGlowMesh;
            Vector3[] lightPositions;

            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var outskirts = root.transform.Find("FuyukiOutskirts") ?? root.transform;
                var roadsTf = outskirts.Find("outskirts_roads");
                var groundTf = outskirts.Find("outskirts_ground");
                var castleTf = outskirts.Find("outskirts_castle");

                if (roadsTf == null || !roadsTf.TryGetComponent<MeshFilter>(out var roadsMf)
                    || groundTf == null || !groundTf.TryGetComponent<MeshFilter>(out var groundMf))
                {
                    Debug.LogError("FuyukiCastleRoadBuilder: outskirts_roads or outskirts_ground missing from OutskirtsPort.prefab.");
                    return;
                }

                Mesh origRoads = FuyukiDistrictUtils.FindOriginalMesh(outLib, roadsMf.sharedMesh, OutskirtsMeshesPath, null, "_castle_trimmed");
                Mesh origGround = FuyukiDistrictUtils.FindOriginalMesh(outLib, groundMf.sharedMesh, OutskirtsMeshesPath, null, "_castle_shaped");
                Mesh origCastle = castleTf != null && castleTf.TryGetComponent<MeshFilter>(out var castleMf)
                    ? FuyukiDistrictUtils.FindOriginalMesh(outLib, castleMf.sharedMesh, OutskirtsMeshesPath)
                    : null;

                if (origRoads == null || !origRoads.isReadable || origGround == null || !origGround.isReadable)
                {
                    Debug.LogError("FuyukiCastleRoadBuilder: original outskirts meshes are missing or not readable.");
                    return;
                }

                trimmedRoads = FuyukiDistrictUtils.TrimMeshOutsideRects(
                    origRoads, roadsTf, origRoads.name + "_castle_trimmed", new[] { CastleApproachTrimRect }, "_castle_trimmed");

                var samples = BuildCausewaySpline(origRoads, roadsTf, origGround, groundTf, origCastle, castleTf);
                shapedGround = ConformOutskirtsGround(groundMf.sharedMesh, origGround, groundTf, samples);

                BuildCausewayGeometry(samples, out roadMesh, out curbMesh, out lanternFrameMesh, out lanternGlowMesh);
                lightPositions = SampleLightPositions(samples);

                FuyukiDistrictUtils.SaveMeshLibrary(
                    CastleRoadMeshesPath,
                    trimmedRoads,
                    shapedGround,
                    roadMesh,
                    curbMesh,
                    lanternFrameMesh,
                    lanternGlowMesh);

                roadsMf.sharedMesh = trimmedRoads;
                groundMf.sharedMesh = shapedGround;

                var oldGroup = outskirts.Find("CastleApproachGroup");
                if (oldGroup != null) UnityEngine.Object.DestroyImmediate(oldGroup.gameObject);
                var group = new GameObject("CastleApproachGroup");
                group.transform.SetParent(outskirts, false);
                FuyukiDistrictUtils.AddNode(group.transform, "CastleApproachRoad", roadMesh, gothicStoneMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(group.transform, "CastleApproachCurbs", curbMesh, curbStoneMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "CastleApproachLanternFrames", lanternFrameMesh, curbStoneMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "CastleApproachLanternGlow", lanternGlowMesh, glowMat, MapSurfaceKind.Ignored, false);

                ClearRoadsideTrees(root.transform, samples);
                PrefabUtility.SaveAsPrefabAsset(root, OutskirtsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath,
                "CastleRoadLights",
                "CastleRoadLight",
                lightPositions,
                heightOffset: 2.70f,
                color: new Color(1.0f, 0.80f, 0.48f, 1f),
                range: 11.0f,
                maxIntensity: 13.0f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiCastleRoadBuilder: rebuilt Castle Approach Road, conformed terrain, cleared trees, and updated lights.");
        }

        static SplineSample[] BuildCausewaySpline(
            Mesh origRoads, Transform roadsTf,
            Mesh origGround, Transform groundTf,
            Mesh origCastle, Transform castleTf)
        {
            var roadVerts = TransformVertices(origRoads, roadsTf);
            var groundVerts = TransformVertices(origGround, groundTf);
            var castleVerts = origCastle != null && origCastle.isReadable ? TransformVertices(origCastle, castleTf) : null;

            Vector3 startPt = SampleArenaJunctionStart(roadVerts);
            Vector3 endPt = SampleCastleThresholdEnd(castleVerts, groundVerts);

            var midXZ = new[]
            {
                new Vector2(-86.5f, -8.3f),
                new Vector2(-92.0f, -13.0f),
                new Vector2(-97.5f, -19.8f),
                new Vector2(-103.5f, -28.0f),
                new Vector2(-108.8f, -36.5f),
            };

            var ctrl = new Vector3[midXZ.Length + 2];
            ctrl[0] = startPt;
            for (int i = 0; i < midXZ.Length; i++)
            {
                float y = SampleSmoothedGroundY(groundVerts, midXZ[i].x, midXZ[i].y, 2.6f, Mathf.Lerp(startPt.y, endPt.y, (i + 1f) / (midXZ.Length + 1f)));
                ctrl[i + 1] = new Vector3(midXZ[i].x, y, midXZ[i].y);
            }
            ctrl[ctrl.Length - 1] = endPt;

            // Enforce monotonic control point heights before spline sampling
            for (int i = 1; i < ctrl.Length - 1; i++)
                ctrl[i].y = Mathf.Clamp(ctrl[i].y, ctrl[i - 1].y + 0.15f, endPt.y - 0.15f);

            // Dense Catmull-Rom evaluation then XZ arc-length resampling
            const int DenseN = 320;
            var densePts = new Vector3[DenseN + 1];
            var denseArc = new float[DenseN + 1];
            for (int i = 0; i <= DenseN; i++)
            {
                densePts[i] = EvaluateCatmullRomChain(ctrl, i / (float)DenseN);
                if (i > 0)
                {
                    Vector2 d = new Vector2(densePts[i].x - densePts[i - 1].x, densePts[i].z - densePts[i - 1].z);
                    denseArc[i] = denseArc[i - 1] + d.magnitude;
                }
            }

            float totalLen = denseArc[DenseN];
            var samples = new SplineSample[SplineSampleCount + 1];
            int cursor = 0;
            for (int i = 0; i <= SplineSampleCount; i++)
            {
                float t = i / (float)SplineSampleCount;
                float targetArc = t * totalLen;
                while (cursor < DenseN - 1 && denseArc[cursor + 1] < targetArc) cursor++;
                float segLen = Mathf.Max(1e-5f, denseArc[cursor + 1] - denseArc[cursor]);
                float u = Mathf.Clamp01((targetArc - denseArc[cursor]) / segLen);
                samples[i].Pos = Vector3.Lerp(densePts[cursor], densePts[cursor + 1], u);
                samples[i].T = t;
            }

            // Smooth elevation profile while pinning endpoints, then enforce strict monotonic climb
            var smoothedY = new float[samples.Length];
            for (int i = 0; i < samples.Length; i++) smoothedY[i] = samples[i].Pos.y;
            for (int pass = 0; pass < 3; pass++)
            {
                var nextY = (float[])smoothedY.Clone();
                for (int i = 1; i < samples.Length - 1; i++)
                    nextY[i] = 0.25f * smoothedY[i - 1] + 0.50f * smoothedY[i] + 0.25f * smoothedY[i + 1];
                smoothedY = nextY;
            }

            smoothedY[0] = startPt.y;
            smoothedY[samples.Length - 1] = endPt.y;
            for (int i = 1; i < samples.Length - 1; i++)
                smoothedY[i] = Mathf.Max(smoothedY[i], smoothedY[i - 1] + 0.01f);
            for (int i = samples.Length - 2; i >= 1; i--)
                smoothedY[i] = Mathf.Min(smoothedY[i], smoothedY[i + 1] - 0.01f);

            for (int i = 0; i < samples.Length; i++)
                samples[i].Pos.y = smoothedY[i];

            for (int i = 0; i < samples.Length; i++)
            {
                Vector3 a = samples[Mathf.Max(0, i - 1)].Pos;
                Vector3 b = samples[Mathf.Min(samples.Length - 1, i + 1)].Pos;
                Vector3 fwd = new Vector3(b.x - a.x, 0f, b.z - a.z);
                if (fwd.sqrMagnitude < 1e-6f) fwd = new Vector3(-0.7f, 0f, -0.7f);
                fwd.Normalize();
                samples[i].ForwardXZ = fwd;
                samples[i].RightXZ = new Vector3(fwd.z, 0f, -fwd.x);
            }

            return samples;
        }

        static Vector3 SampleArenaJunctionStart(Vector3[] roadVerts)
        {
            float maxX = float.MinValue;
            for (int i = 0; i < roadVerts.Length; i++)
            {
                Vector3 p = roadVerts[i];
                if (p.x >= -84.0f && p.x <= -77.0f && p.z >= -10.0f && p.z <= -3.0f && p.x > maxX)
                    maxX = p.x;
            }

            if (maxX < -90f)
                return new Vector3(-81.55f, 2.56f, -6.50f);

            float sumZ = 0f, sumY = 0f;
            int count = 0;
            for (int i = 0; i < roadVerts.Length; i++)
            {
                Vector3 p = roadVerts[i];
                if (p.x >= maxX - 1.0f && p.x <= maxX + 0.05f && p.z >= -10.0f && p.z <= -3.0f)
                {
                    sumZ += p.z;
                    sumY += p.y;
                    count++;
                }
            }

            float avgZ = count > 0 ? sumZ / count : -6.50f;
            float avgY = count > 0 ? sumY / count : 2.56f;
            // Snap slightly inside Relief_0 western edge (-81.84) at ParkY (2.56m) for a flush threshold
            return new Vector3(Mathf.Clamp(maxX, -81.80f, -81.45f), Mathf.Min(avgY, 2.56f), Mathf.Clamp(avgZ, -7.20f, -5.80f));
        }

        static Vector3 SampleCastleThresholdEnd(Vector3[] castleVerts, Vector3[] groundVerts)
        {
            float sumY = 0f;
            int count = 0;
            if (castleVerts != null)
            {
                for (int i = 0; i < castleVerts.Length; i++)
                {
                    Vector3 p = castleVerts[i];
                    if (p.x >= -117.5f && p.x <= -110.5f && p.z >= -45.0f && p.z <= -38.5f && p.y >= 11.8f && p.y <= 12.3f)
                    {
                        sumY += p.y;
                        count++;
                    }
                }
            }

            float endY = count > 0
                ? Mathf.Clamp(sumY / count, 12.05f, 12.10f)
                : SampleSmoothedGroundY(groundVerts, -113.0f, -40.4f, 2.0f, 12.08f);
            return new Vector3(-113.2f, Mathf.Clamp(endY, 12.05f, 12.10f), -40.5f);
        }

        static float SampleSmoothedGroundY(Vector3[] groundVerts, float wx, float wz, float radius, float fallbackY)
        {
            float wSum = 0f, ySum = 0f;
            float rSq = radius * radius;
            for (int i = 0; i < groundVerts.Length; i++)
            {
                float dx = groundVerts[i].x - wx;
                float dz = groundVerts[i].z - wz;
                float dSq = dx * dx + dz * dz;
                if (dSq > rSq) continue;
                float w = 1f - Mathf.Sqrt(dSq) / radius;
                wSum += w;
                ySum += groundVerts[i].y * w;
            }
            return wSum > 1e-4f ? ySum / wSum : fallbackY;
        }

        static Vector3[] TransformVertices(Mesh mesh, Transform xf)
        {
            var src = mesh.vertices;
            var world = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++)
                world[i] = xf != null ? xf.TransformPoint(src[i]) : src[i];
            return world;
        }

        static Vector3 EvaluateCatmullRomChain(Vector3[] pts, float t)
        {
            int segs = pts.Length - 1;
            float scaled = Mathf.Clamp01(t) * segs;
            int idx = Mathf.Min(segs - 1, Mathf.FloorToInt(scaled));
            float u = scaled - idx;
            Vector3 p0 = pts[Mathf.Max(0, idx - 1)];
            Vector3 p1 = pts[idx];
            Vector3 p2 = pts[idx + 1];
            Vector3 p3 = pts[Mathf.Min(segs, idx + 2)];
            return 0.5f * ((2f * p1)
                + (-p0 + p2) * u
                + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (u * u)
                + (-p0 + 3f * p1 - 3f * p2 + p3) * (u * u * u));
        }

        static void BuildCausewayGeometry(
            SplineSample[] samples,
            out Mesh roadMesh, out Mesh curbMesh,
            out Mesh lanternFrameMesh, out Mesh lanternGlowMesh)
        {
            var roadGen = new MeshGen();
            var curbGen = new MeshGen();
            var frameGen = new MeshGen();
            var glowGen = new MeshGen();

            float[] deckOffsets = { -HalfRoadWidth, -CrownEdgeWidth, 0f, CrownEdgeWidth, HalfRoadWidth };
            float[] deckCrowns = { 0.00f, 0.015f, 0.040f, 0.015f, 0.00f };

            for (int i = 0; i < samples.Length - 1; i++)
            {
                SplineSample s0 = samples[i];
                SplineSample s1 = samples[i + 1];

                // Crowned stone carriageway deck
                for (int k = 0; k < deckOffsets.Length - 1; k++)
                {
                    Vector3 a = s0.Pos + s0.RightXZ * deckOffsets[k] + Vector3.up * deckCrowns[k];
                    Vector3 b = s1.Pos + s1.RightXZ * deckOffsets[k] + Vector3.up * deckCrowns[k];
                    Vector3 c = s1.Pos + s1.RightXZ * deckOffsets[k + 1] + Vector3.up * deckCrowns[k + 1];
                    Vector3 d = s0.Pos + s0.RightXZ * deckOffsets[k + 1] + Vector3.up * deckCrowns[k + 1];
                    roadGen.AddQuad(a, b, c, d, ComputeFaceNormal(a, b, c));
                }

                // Flanking curbs (+0.16m, tapered to flush at both road thresholds) & 2.60m deep retaining shoulders
                float curbH0 = CurbHeight * CurbEnvelope(s0.T);
                float curbH1 = CurbHeight * CurbEnvelope(s1.T);

                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 inBot0 = s0.Pos + s0.RightXZ * (side * HalfRoadWidth) - Vector3.up * 0.02f;
                    Vector3 inBot1 = s1.Pos + s1.RightXZ * (side * HalfRoadWidth) - Vector3.up * 0.02f;
                    Vector3 inTop0 = s0.Pos + s0.RightXZ * (side * HalfRoadWidth) + Vector3.up * curbH0;
                    Vector3 inTop1 = s1.Pos + s1.RightXZ * (side * HalfRoadWidth) + Vector3.up * curbH1;

                    float outCurbU = side * (HalfRoadWidth + CurbWidth);
                    Vector3 outTop0 = s0.Pos + s0.RightXZ * outCurbU + Vector3.up * curbH0;
                    Vector3 outTop1 = s1.Pos + s1.RightXZ * outCurbU + Vector3.up * curbH1;

                    float skirtU = side * (HalfRoadWidth + CurbWidth + ShoulderOutWidth);
                    Vector3 skirt0 = s0.Pos + s0.RightXZ * skirtU - Vector3.up * ShoulderSkirtDepth;
                    Vector3 skirt1 = s1.Pos + s1.RightXZ * skirtU - Vector3.up * ShoulderSkirtDepth;

                    Vector3 inwardN = -s0.RightXZ * side;
                    Vector3 outwardN = s0.RightXZ * side;

                    curbGen.AddQuad(inBot0, inBot1, inTop1, inTop0, inwardN);
                    curbGen.AddQuad(inTop0, inTop1, outTop1, outTop0, ComputeFaceNormal(inTop0, inTop1, outTop1));
                    curbGen.AddQuad(outTop0, outTop1, skirt1, skirt0, ComputeOutwardFaceNormal(outTop0, outTop1, skirt0, outwardN));
                }
            }

            // Cap start and end cross-sections cleanly under carriageway and shoulders
            AddEndCap(roadGen, curbGen, samples[0], -samples[0].ForwardXZ, CurbHeight * CurbEnvelope(0f));
            AddEndCap(roadGen, curbGen, samples[samples.Length - 1], samples[samples.Length - 1].ForwardXZ, CurbHeight * CurbEnvelope(1f));

            // 6 pairs of Gothic stone roadside lanterns along the curbs
            float lanternCenterOffset = HalfRoadWidth + CurbWidth * 0.5f;
            for (int p = 0; p < LanternPairParams.Length; p++)
            {
                SplineSample sp = EvaluateSampleAtT(samples, LanternPairParams[p]);
                float curbH = CurbHeight * CurbEnvelope(sp.T);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 basePos = sp.Pos + sp.RightXZ * (side * lanternCenterOffset) + Vector3.up * curbH;
                    FuyukiDistrictUtils.BuildLanternPost(frameGen, glowGen, basePos, compact: true);
                }
            }

            roadMesh = roadGen.ToMesh("castle_approach_road");
            curbMesh = curbGen.ToMesh("castle_approach_curbs");
            lanternFrameMesh = frameGen.ToMesh("castle_approach_lantern_frames");
            lanternGlowMesh = glowGen.ToMesh("castle_approach_lantern_glow");
        }

        static void AddEndCap(MeshGen roadGen, MeshGen curbGen, SplineSample s, Vector3 outwardDir, float curbH)
        {
            Vector3 lDeck = s.Pos - s.RightXZ * HalfRoadWidth;
            Vector3 rDeck = s.Pos + s.RightXZ * HalfRoadWidth;
            roadGen.AddQuad(
                lDeck - Vector3.up * 0.25f,
                lDeck + Vector3.up * 0.01f,
                rDeck + Vector3.up * 0.01f,
                rDeck - Vector3.up * 0.25f,
                outwardDir);

            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 inTop = s.Pos + s.RightXZ * (side * HalfRoadWidth) + Vector3.up * curbH;
                Vector3 outTop = s.Pos + s.RightXZ * (side * (HalfRoadWidth + CurbWidth)) + Vector3.up * curbH;
                Vector3 inBot = s.Pos + s.RightXZ * (side * HalfRoadWidth) - Vector3.up * ShoulderSkirtDepth;
                Vector3 outBot = s.Pos + s.RightXZ * (side * (HalfRoadWidth + CurbWidth + ShoulderOutWidth)) - Vector3.up * ShoulderSkirtDepth;
                curbGen.AddQuad(inBot, inTop, outTop, outBot, outwardDir);
            }
        }

        static float CurbEnvelope(float t)
        {
            float startRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.045f));
            float endRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - t) / 0.045f));
            return Mathf.Min(startRamp, endRamp);
        }

        static Vector3 ComputeFaceNormal(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return Vector3.up;
            n.Normalize();
            return n.y < 0f ? -n : n;
        }

        static Vector3 ComputeOutwardFaceNormal(Vector3 a, Vector3 b, Vector3 c, Vector3 hintOutward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return hintOutward;
            n.Normalize();
            return Vector3.Dot(n, hintOutward) < 0f ? -n : n;
        }

        static SplineSample EvaluateSampleAtT(SplineSample[] samples, float t)
        {
            float scaled = Mathf.Clamp01(t) * (samples.Length - 1);
            int i = Mathf.Min(samples.Length - 2, Mathf.FloorToInt(scaled));
            float u = scaled - i;
            Vector3 fwd = Vector3.Lerp(samples[i].ForwardXZ, samples[i + 1].ForwardXZ, u).normalized;
            return new SplineSample
            {
                Pos = Vector3.Lerp(samples[i].Pos, samples[i + 1].Pos, u),
                ForwardXZ = fwd,
                RightXZ = new Vector3(fwd.z, 0f, -fwd.x),
                T = t,
            };
        }

        static Vector3[] SampleLightPositions(SplineSample[] samples)
        {
            var pts = new Vector3[NightLightParams.Length];
            for (int i = 0; i < NightLightParams.Length; i++)
                pts[i] = EvaluateSampleAtT(samples, NightLightParams[i]).Pos;
            return pts;
        }

        static Mesh ConformOutskirtsGround(Mesh curMesh, Mesh origGround, Transform groundTf, SplineSample[] samples)
        {
            Mesh baseMesh = curMesh != null && curMesh.isReadable && curMesh.vertexCount == origGround.vertexCount
                ? curMesh
                : origGround;

            var shaped = UnityEngine.Object.Instantiate(baseMesh);
            shaped.name = "OutskirtsPort_m532_castle_shaped";

            var verts = shaped.vertices;
            var origVerts = origGround.vertices;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = groundTf.TransformPoint(verts[i]);
                if (wp.z < -46.5f || wp.z > -1.0f || wp.x < -121.0f || wp.x > -77.0f) continue;
                // Leave Ryuudou south park clamp untouched if overlapping near Z = -1.8..-1.0
                if (wp.x >= -81.40f && wp.z >= -1.8f) continue;

                float origY = groundTf.TransformPoint(origVerts[i]).y;
                ClosestPointOnSplineXZ(samples, new Vector2(wp.x, wp.z), out float roadY, out float dist);
                if (dist > ConformOuterDist)
                {
                    wp.y = origY;
                    verts[i] = groundTf.InverseTransformPoint(wp);
                    continue;
                }

                float targetUnderRoad = roadY - 0.22f;
                if (dist <= ConformInnerDist)
                {
                    wp.y = targetUnderRoad;
                }
                else
                {
                    float alpha = Mathf.SmoothStep(0f, 1f, (dist - ConformInnerDist) / (ConformOuterDist - ConformInnerDist));
                    wp.y = Mathf.Lerp(targetUnderRoad, origY, alpha);
                }
                verts[i] = groundTf.InverseTransformPoint(wp);
            }

            shaped.vertices = verts;
            shaped.RecalculateNormals();
            shaped.RecalculateBounds();
            return shaped;
        }

        static void ClearRoadsideTrees(Transform root, SplineSample[] samples)
        {
            foreach (var tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (!tf.gameObject.name.StartsWith("inst_", StringComparison.Ordinal)) continue;
                Vector3 p = tf.position;
                ClosestPointOnSplineXZ(samples, new Vector2(p.x, p.z), out _, out float dist);
                if (dist < TreeClearRadius && tf.gameObject.activeSelf)
                    tf.gameObject.SetActive(false);
            }
        }

        static void ClosestPointOnSplineXZ(SplineSample[] samples, Vector2 ptXZ, out float roadY, out float minDist)
        {
            float bestSq = float.MaxValue;
            float bestY = samples[0].Pos.y;

            for (int i = 0; i < samples.Length - 1; i++)
            {
                Vector2 a = new Vector2(samples[i].Pos.x, samples[i].Pos.z);
                Vector2 b = new Vector2(samples[i + 1].Pos.x, samples[i + 1].Pos.z);
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float u = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(ptXZ - a, ab) / lenSq) : 0f;
                Vector2 proj = a + ab * u;
                float dSq = (ptXZ - proj).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestY = Mathf.Lerp(samples[i].Pos.y, samples[i + 1].Pos.y, u);
                }
            }

            roadY = bestY;
            minDist = Mathf.Sqrt(bestSq);
        }
    }
}
