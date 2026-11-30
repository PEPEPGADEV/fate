using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    public static partial class FuyukiChurchRedesignBuilder
    {
        static void BuildHillRetainingWallsAndBalustrades(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen)
        {
            const float DeepBot = 1.85f;
            const float TopY = 3.845f;
            const float Thick = 0.52f;
            const float CopeW = 0.58f;
            const float CopeH = 0.065f;

            // 1. Sloped stone spandrel cheek walls along Stair_01 (West), Stair_02 (South), Stair_03 (North)
            wallGen.AddSlopedSpandrel(new Vector2(63.35f, -3.77f), new Vector2(67.44f, -3.77f), DeepBot, 2.64f, 3.84f, 0.24f, copingGen);
            wallGen.AddSlopedSpandrel(new Vector2(63.35f,  0.97f), new Vector2(67.44f,  0.97f), DeepBot, 2.64f, 3.84f, 0.24f, copingGen);
            wallGen.AddSlopedSpandrel(new Vector2(68.33f, -8.25f), new Vector2(68.33f, -6.16f), DeepBot, 2.64f, 3.44f, 0.24f, copingGen);
            wallGen.AddSlopedSpandrel(new Vector2(72.27f, -8.25f), new Vector2(72.27f, -6.16f), DeepBot, 2.64f, 3.44f, 0.24f, copingGen);
            wallGen.AddSlopedSpandrel(new Vector2(72.03f, 10.33f), new Vector2(72.03f,  7.28f), DeepBot, 2.64f, 3.84f, 0.24f, copingGen);
            wallGen.AddSlopedSpandrel(new Vector2(75.57f, 10.33f), new Vector2(75.57f,  7.28f), DeepBot, 2.64f, 3.84f, 0.24f, copingGen);

            // 2. SW Retaining Wall (Stair_02 west stairwell -> SW corner -> Stair_01 south cheek)
            var swRun = new[]
            {
                new Vector2(68.26f, -4.92f),
                new Vector2(68.26f, -6.16f),
                new Vector2(67.44f, -6.16f),
                new Vector2(67.44f, -3.77f),
            };
            wallGen.AddMiteredWallRun(swRun, DeepBot, TopY, 0.42f);
            copingGen.AddMiteredCopingRun(swRun, TopY, CopeH, 0.48f);
            wallGen.AddPier(new Vector2(67.44f, -6.16f), DeepBot, TopY, 0.56f, copingGen);

            // 3. NW Retaining Wall (Stair_01 north cheek -> NW corner -> Stair_03 west cheek)
            var nwRun = new[]
            {
                new Vector2(67.44f, 0.97f),
                new Vector2(67.44f, 7.28f),
                new Vector2(72.03f, 7.28f),
            };
            wallGen.AddMiteredWallRun(nwRun, DeepBot, TopY, Thick);
            copingGen.AddMiteredCopingRun(nwRun, TopY, CopeH, CopeW);
            wallGen.AddPier(new Vector2(67.44f, 4.10f), DeepBot, TopY, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(67.44f, 7.28f), DeepBot, TopY, 0.56f, copingGen);
            wallGen.AddPier(new Vector2(72.03f, 7.28f), DeepBot, TopY, 0.52f, copingGen);

            // 4. NE Retaining Wall (Stair_03 east cheek -> NE corner -> north wall of o_church2)
            var neRun = new[]
            {
                new Vector2(75.57f, 7.28f),
                new Vector2(79.92f, 7.28f),
                new Vector2(79.92f, 2.95f),
            };
            wallGen.AddMiteredWallRun(neRun, DeepBot, TopY, Thick);
            copingGen.AddMiteredCopingRun(neRun, TopY, CopeH, CopeW);
            wallGen.AddPier(new Vector2(75.57f, 7.28f), DeepBot, TopY, 0.52f, copingGen);
            wallGen.AddPier(new Vector2(79.92f, 7.28f), DeepBot, TopY, 0.56f, copingGen);

            // 5. SE South Retaining Plinth under o_church2 (Stair_02 east stairwell -> Z=-6.16 -> X=80.32)
            var seRun = new[]
            {
                new Vector2(72.34f, -4.92f),
                new Vector2(72.34f, -6.16f),
                new Vector2(80.32f, -6.16f),
                new Vector2(80.32f, -5.68f),
            };
            wallGen.AddMiteredWallRun(seRun, DeepBot, TopY, 0.42f);
            copingGen.AddMiteredCopingRun(seRun, TopY, CopeH, 0.48f);
            wallGen.AddPier(new Vector2(76.20f, -6.16f), DeepBot, TopY, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(79.80f, -6.16f), DeepBot, TopY, 0.56f, copingGen);

            // 6. Upper 3.84m Stone-and-Iron Balustrades crowning the Church Hill edges
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(67.48f, HillY, -6.12f), new Vector3(67.48f, HillY, -4.02f), segs: 1);
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(67.48f, HillY, -6.12f), new Vector3(68.26f, HillY, -6.12f), segs: 1);
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(68.26f, HillY, -6.12f), new Vector3(68.26f, HillY, -5.00f), segs: 1);
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(72.34f, HillY, -5.00f), new Vector3(72.34f, HillY, -6.12f), segs: 1);

            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(67.48f, HillY,  1.22f), new Vector3(67.48f, HillY,  7.24f), segs: 2);
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(67.48f, HillY,  7.24f), new Vector3(72.00f, HillY,  7.24f), segs: 2);
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(75.60f, HillY,  7.24f), new Vector3(79.88f, HillY,  7.24f), segs: 2);
            BuildBalustradeRun(wallGen, copingGen, ironGen, new Vector3(79.88f, HillY,  7.24f), new Vector3(79.88f, HillY,  3.10f), segs: 2);
        }

        static void BuildBalustradeRun(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to, int segs)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.2f) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.21f, new Vector3(0.30f, 0.42f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.38f, 0.08f, totalLen), yaw);

            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.50f, new Vector3(0.42f, 1.00f, 0.42f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.05f, new Vector3(0.52f, 0.10f, 0.52f), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.21f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.21f);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.16f) continue;
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.62f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.96f, new Vector3(0.05f, 0.05f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.24f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 0.74f, new Vector3(0.03f, 0.48f, 0.03f), yaw);
                }
            }
        }

        static void BuildGraveyardFence(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen)
        {
            // Flat 2.56m cemetery perimeter fence tying directly into the SW (67.44,-6.16) & SE (79.80,-6.16) hill retaining walls
            BuildIronFenceRun(wallGen, copingGen, ironGen, new Vector3(62.20f, YardY, -15.20f), new Vector3(62.20f, YardY, -10.10f));
            AddGatePost(wallGen, copingGen, ironGen, new Vector3(62.20f, YardY, -10.10f), swingOpen: true, openDir: new Vector3(1f, 0f, 0.25f));
            AddGatePost(wallGen, copingGen, ironGen, new Vector3(62.20f, YardY, -6.50f), swingOpen: true, openDir: new Vector3(1f, 0f, -0.25f));
            BuildIronFenceRun(wallGen, copingGen, ironGen, new Vector3(62.20f, YardY, -6.50f), new Vector3(62.20f, YardY, -6.16f));
            BuildIronFenceRun(wallGen, copingGen, ironGen, new Vector3(62.20f, YardY, -6.16f), new Vector3(67.18f, YardY, -6.16f));
            BuildIronFenceRun(wallGen, copingGen, ironGen, new Vector3(62.20f, YardY, -15.20f), new Vector3(79.80f, YardY, -15.20f));
            BuildIronFenceRun(wallGen, copingGen, ironGen, new Vector3(79.80f, YardY, -15.20f), new Vector3(79.80f, YardY, -6.38f));
        }

        static void BuildEntryArch(MeshGen pillarGen, MeshGen copingGen, MeshGen archBeamGen, MeshGen ironGen, Vector3 center, float clearHalfZ)
        {
            float pillarW = 0.64f, pillarH = 3.25f;
            Vector3 pSouth = center + new Vector3(0f, 0f, -clearHalfZ - pillarW * 0.5f);
            Vector3 pNorth = center + new Vector3(0f, 0f, clearHalfZ + pillarW * 0.5f);

            foreach (var p in new[] { pSouth, pNorth })
            {
                pillarGen.AddBox(p + Vector3.up * 0.30f, new Vector3(pillarW + 0.16f, 0.60f, pillarW + 0.16f));
                pillarGen.AddBox(p + Vector3.up * (pillarH * 0.5f), new Vector3(pillarW, pillarH, pillarW));
                copingGen.AddBox(p + Vector3.up * (pillarH + 0.12f), new Vector3(pillarW + 0.22f, 0.24f, pillarW + 0.22f));
                copingGen.AddBox(p + Vector3.up * (pillarH + 0.38f), new Vector3(pillarW * 0.6f, 0.32f, pillarW * 0.6f));
                ironGen.AddBox(p + Vector3.up * (pillarH + 0.72f), new Vector3(0.06f, 0.42f, 0.06f));
                ironGen.AddBox(p + Vector3.up * (pillarH + 0.78f), new Vector3(0.06f, 0.06f, 0.28f));
            }

            float spanZ = (clearHalfZ + pillarW * 0.5f) * 2f;
            archBeamGen.AddBox(center + Vector3.up * (pillarH + 0.10f), new Vector3(0.28f, 0.22f, spanZ));
            ironGen.AddBox(center + Vector3.up * (pillarH + 0.48f), new Vector3(0.08f, 0.10f, spanZ * 0.72f));
            for (int i = -4; i <= 4; i++)
            {
                float zOff = i * (clearHalfZ * 0.2f);
                float archRise = (1f - (i * i) / 20f) * 0.42f;
                ironGen.AddBox(center + new Vector3(0f, pillarH + 0.28f + archRise * 0.5f, zOff), new Vector3(0.05f, 0.22f + archRise, 0.05f));
            }
            ironGen.AddBox(center + Vector3.up * (pillarH + 0.92f), new Vector3(0.07f, 0.68f, 0.07f));
            ironGen.AddBox(center + Vector3.up * (pillarH + 1.02f), new Vector3(0.07f, 0.07f, 0.42f));
        }

        static void BuildIronFenceRun(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.15f) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.14f, new Vector3(0.32f, 0.68f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.51f, new Vector3(0.40f, 0.08f, totalLen), yaw);

            int segs = Mathf.Max(1, Mathf.RoundToInt(totalLen / 3.2f));
            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.62f, new Vector3(0.44f, 1.64f, 0.44f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.49f, new Vector3(0.54f, 0.12f, 0.54f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.61f, new Vector3(0.32f, 0.14f, 0.32f), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.22f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.22f);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.2f) continue;
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.72f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 1.32f, new Vector3(0.05f, 0.05f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.22f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 1.00f, new Vector3(0.035f, 0.92f, 0.035f), yaw);
                    ironGen.AddBox(pk + Vector3.up * 1.50f, new Vector3(0.055f, 0.10f, 0.055f), yaw + 45f);
                }
            }
        }

        static void AddGatePost(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 pos, bool swingOpen, Vector3 openDir)
        {
            wallGen.AddBox(pos + Vector3.up * 0.95f, new Vector3(0.62f, 2.30f, 0.62f));
            copingGen.AddBox(pos + Vector3.up * 2.18f, new Vector3(0.76f, 0.16f, 0.76f));
            copingGen.AddBox(pos + Vector3.up * 2.38f, new Vector3(0.46f, 0.24f, 0.46f));
            ironGen.AddBox(pos + Vector3.up * 2.66f, new Vector3(0.05f, 0.34f, 0.05f));

            if (swingOpen)
            {
                Vector3 d = openDir.normalized;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float leafLen = 1.45f;
                Vector3 mid = pos + d * (leafLen * 0.5f + 0.30f);
                ironGen.AddBox(mid + Vector3.up * 0.78f, new Vector3(0.06f, 0.06f, leafLen), yaw);
                ironGen.AddBox(mid + Vector3.up * 1.58f, new Vector3(0.06f, 0.06f, leafLen), yaw);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 pk = pos + d * (0.42f + i * 0.22f);
                    ironGen.AddBox(pk + Vector3.up * 1.15f, new Vector3(0.04f, 1.25f, 0.04f), yaw);
                }
            }
        }

        static void BuildCentralMemorial(MeshGen memGen, MeshGen ironGen, Vector3 center)
        {
            memGen.AddBox(center + Vector3.up * 0.14f, new Vector3(2.2f, 0.28f, 2.2f));
            memGen.AddBox(center + Vector3.up * 0.40f, new Vector3(1.55f, 0.24f, 1.55f));
            memGen.AddBox(center + Vector3.up * 1.05f, new Vector3(0.86f, 1.06f, 0.86f));
            memGen.AddBox(center + Vector3.up * 1.66f, new Vector3(1.02f, 0.16f, 1.02f));
            memGen.AddBox(center + Vector3.up * 2.48f, new Vector3(0.32f, 1.52f, 0.28f));
            memGen.AddBox(center + Vector3.up * 2.78f, new Vector3(0.28f, 0.28f, 1.10f));
            foreach (var sx in new[] { -1.25f, 1.25f })
            foreach (var sz in new[] { -1.25f, 1.25f })
            {
                Vector3 bp = center + new Vector3(sx, 0f, sz);
                memGen.AddBox(bp + Vector3.up * 0.28f, new Vector3(0.28f, 0.56f, 0.28f));
                ironGen.AddBox(bp + Vector3.up * 0.62f, new Vector3(0.16f, 0.12f, 0.16f));
            }
        }

        static void BuildMausoleum(MeshGen mausGen, MeshGen roofGen, MeshGen ironGen, Vector3 center)
        {
            mausGen.AddBox(center + Vector3.up * 0.14f, new Vector3(3.2f, 0.28f, 3.8f));
            mausGen.AddBox(center + Vector3.up * 0.34f, new Vector3(2.85f, 0.16f, 3.45f));
            mausGen.AddBox(center + Vector3.up * 1.50f, new Vector3(2.55f, 2.16f, 3.15f));
            foreach (var sx in new[] { -1.24f, 1.24f })
            foreach (var sz in new[] { -1.54f, 1.54f })
                mausGen.AddBox(center + new Vector3(sx, 1.50f, sz), new Vector3(0.30f, 2.22f, 0.30f));

            mausGen.AddBox(center + Vector3.up * 2.66f, new Vector3(2.88f, 0.18f, 3.48f));
            roofGen.AddPitchedRoof(center, widthX: 3.60f, depthZ: 3.00f, eaveH: 2.75f, ridgeH: 3.88f, yawDeg: 90f);

            Vector3 doorPos = center + new Vector3(-1.30f, 0.42f, 0f);
            mausGen.AddBox(doorPos + new Vector3(0f, 0.92f, -0.72f), new Vector3(0.24f, 1.84f, 0.26f));
            mausGen.AddBox(doorPos + new Vector3(0f, 0.92f,  0.72f), new Vector3(0.24f, 1.84f, 0.26f));
            mausGen.AddBox(doorPos + new Vector3(0f, 1.92f,  0f),    new Vector3(0.28f, 0.26f, 1.72f));
            ironGen.AddBox(doorPos + new Vector3(0.05f, 0.90f, 0f),  new Vector3(0.06f, 1.78f, 1.18f));
            roofGen.AddBox(center + new Vector3(-1.25f, 4.12f, 0f),  new Vector3(0.14f, 0.56f, 0.14f));
            roofGen.AddBox(center + new Vector3(-1.25f, 4.22f, 0f),  new Vector3(0.14f, 0.14f, 0.40f));
        }

        static void BuildGraveyardPlots(MeshGen gGen, MeshGen kerbGen, MeshGen turfGen, MeshGen ironGen)
        {
            // 1. SW Kerbed Burial Bed (X=[63.20..68.40], Z=[-14.70..-12.90])
            AddPlotBed(kerbGen, turfGen, YardY, Rect.MinMaxRect(63.20f, -14.70f, 68.40f, -12.90f));
            float[] swX = { 63.90f, 65.15f, 66.45f, 67.70f };
            for (int i = 0; i < swX.Length; i++)
                AddMonument(gGen, kerbGen, ironGen, new Vector3(swX[i], YardY + 0.05f, -13.80f), kind: i % 3, yawDeg: 0f);

            // 2. NW Kerbed Burial Bed along north fence (X=[63.90..67.70], Z=[-7.85..-6.45])
            AddPlotBed(kerbGen, turfGen, YardY, Rect.MinMaxRect(63.90f, -7.85f, 67.70f, -6.45f));
            float[] nwX = { 64.55f, 65.80f, 67.05f };
            for (int i = 0; i < nwX.Length; i++)
                AddMonument(gGen, kerbGen, ironGen, new Vector3(nwX[i], YardY + 0.05f, -7.15f), kind: i % 2, yawDeg: 180f);

            // 3. NE Kerbed Burial Bed along Church plinth (X=[73.05..78.85], Z=[-10.15..-6.50])
            AddPlotBed(kerbGen, turfGen, YardY, Rect.MinMaxRect(73.05f, -10.15f, 78.85f, -6.50f));
            float[] neX = { 73.85f, 75.25f, 76.65f, 78.05f };
            for (int i = 0; i < neX.Length; i++)
            {
                AddMonument(gGen, kerbGen, ironGen, new Vector3(neX[i], YardY + 0.05f, -7.45f), kind: (i + 2) % 3, yawDeg: 180f);
                AddMonument(gGen, kerbGen, ironGen, new Vector3(neX[i], YardY + 0.05f, -9.25f), kind: i % 3, yawDeg: 180f);
            }

            // 4. SE Mausoleum South Border Bed (X=[73.40..75.95], Z=[-14.80..-13.45])
            AddPlotBed(kerbGen, turfGen, YardY, Rect.MinMaxRect(73.40f, -14.80f, 75.95f, -13.45f));
            AddMonument(gGen, kerbGen, ironGen, new Vector3(74.10f, YardY + 0.05f, -14.12f), kind: 0, yawDeg: 0f);
            AddMonument(gGen, kerbGen, ironGen, new Vector3(75.25f, YardY + 0.05f, -14.12f), kind: 1, yawDeg: 0f);

            // 5. Church Hill NE Memorial Bed (Y=3.84m, X=[76.40..78.20], Z=[3.35..5.75])
            AddPlotBed(kerbGen, turfGen, HillY, Rect.MinMaxRect(76.40f, 3.35f, 78.20f, 5.75f));
            AddMonument(gGen, kerbGen, ironGen, new Vector3(77.30f, HillY + 0.05f, 5.05f), kind: 1, yawDeg: -90f);
            AddMonument(gGen, kerbGen, ironGen, new Vector3(77.30f, HillY + 0.05f, 3.95f), kind: 0, yawDeg: -90f);
        }

        static void AddPlotBed(MeshGen kerbGen, MeshGen turfGen, float baseY, Rect r)
        {
            const float kw = 0.14f, kh = 0.11f, th = 0.055f;
            float cx = r.center.x, cz = r.center.y;
            kerbGen.AddBox(new Vector3(cx, baseY + kh * 0.5f, r.yMin + kw * 0.5f), new Vector3(r.width, kh, kw));
            kerbGen.AddBox(new Vector3(cx, baseY + kh * 0.5f, r.yMax - kw * 0.5f), new Vector3(r.width, kh, kw));
            kerbGen.AddBox(new Vector3(r.xMin + kw * 0.5f, baseY + kh * 0.5f, cz), new Vector3(kw, kh, r.height - kw * 2f));
            kerbGen.AddBox(new Vector3(r.xMax - kw * 0.5f, baseY + kh * 0.5f, cz), new Vector3(kw, kh, r.height - kw * 2f));
            turfGen.AddBox(new Vector3(cx, baseY + th * 0.5f, cz), new Vector3(r.width - kw * 2f, th, r.height - kw * 2f));
        }

        static void AddMonument(MeshGen mg, MeshGen trimGen, MeshGen ironGen, Vector3 pos, int kind, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            if (kind == 0)
            {
                // Stepped light-stone plinth + dark speckled granite headstone + pale engraved tablet
                trimGen.AddBox(pos + Vector3.up * 0.07f, new Vector3(0.66f, 0.14f, 1.12f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.17f, new Vector3(0.54f, 0.08f, 0.98f), yawDeg);
                mg.AddBox(pos + rot * new Vector3(0f, 0.62f, -0.34f), new Vector3(0.54f, 0.84f, 0.18f), yawDeg);
                trimGen.AddBox(pos + rot * new Vector3(0f, 1.07f, -0.34f), new Vector3(0.58f, 0.08f, 0.22f), yawDeg);
                mg.AddBox(pos + rot * new Vector3(0f, 1.15f, -0.34f), new Vector3(0.38f, 0.10f, 0.16f), yawDeg);
                trimGen.AddBox(pos + rot * new Vector3(0f, 0.66f, -0.245f), new Vector3(0.34f, 0.44f, 0.02f), yawDeg);
            }
            else if (kind == 1)
            {
                // Stepped plinth + dark granite Celtic/Gothic cross monument
                trimGen.AddBox(pos + Vector3.up * 0.08f, new Vector3(0.68f, 0.16f, 0.68f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.24f, new Vector3(0.52f, 0.18f, 0.52f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.80f, new Vector3(0.18f, 0.96f, 0.18f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.98f, new Vector3(0.58f, 0.16f, 0.16f), yawDeg);
                trimGen.AddBox(pos + rot * new Vector3(0f, 0.24f, 0.265f), new Vector3(0.30f, 0.10f, 0.02f), yawDeg);
            }
            else
            {
                // Molded stone sarcophagus with pitched granite lid & wrought-iron cross emblem
                trimGen.AddBox(pos + Vector3.up * 0.08f, new Vector3(0.84f, 0.16f, 1.34f), yawDeg);
                mg.AddBox(pos + Vector3.up * 0.33f, new Vector3(0.68f, 0.34f, 1.18f), yawDeg);
                trimGen.AddBox(pos + Vector3.up * 0.52f, new Vector3(0.76f, 0.06f, 1.26f), yawDeg);
                mg.AddPitchedRoof(pos, widthX: 0.72f, depthZ: 1.22f, eaveH: 0.55f, ridgeH: 0.70f, yawDeg: yawDeg);
                ironGen.AddBox(pos + Vector3.up * 0.71f, new Vector3(0.05f, 0.03f, 0.52f), yawDeg);
                ironGen.AddBox(pos + rot * new Vector3(0f, 0.71f, 0.08f), new Vector3(0.30f, 0.03f, 0.05f), yawDeg);
            }
        }

        static bool IsSEFoliageProp(string n) =>
            n.StartsWith("m_bush_", StringComparison.Ordinal)
            || n.StartsWith("m_flowers_", StringComparison.Ordinal)
            || n.StartsWith("m_plants", StringComparison.Ordinal)
            || n.StartsWith("m_leaves_", StringComparison.Ordinal)
            || n.StartsWith("m_campfire_rocks", StringComparison.Ordinal);

        static void WireArenaBase(
            Dictionary<string, Mesh> trimmedArena,
            Mesh mCoping, Mesh mWall, Mesh mIron, Mesh mArch, Mesh mGraves, Mesh mTurf,
            Mesh mMem, Mesh mMaus, Mesh mMausRoof, Mesh mLampFrame, Mesh mLampGlow,
            Material copingMat, Material wallMat, Material ironMat, Material stoneMat, Material roofMat, Material graveMat, Material turfMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var legacyName in LegacyToDisable)
                {
                    var t = root.transform.Find(legacyName);
                    if (t != null) t.gameObject.SetActive(false);
                }
                foreach (var kv in trimmedArena)
                {
                    var t = root.transform.Find(kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = kv.Value;
                }

                var old = root.transform.Find("ChurchGraveyardRedesign");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var container = new GameObject("ChurchGraveyardRedesign");
                container.transform.SetParent(root.transform, false);

                FuyukiDistrictUtils.AddNode(container.transform, "ChurchParapetCoping", mCoping, copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "ChurchStoneWalls", mWall, wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(container.transform, "ChurchIronFences", mIron, ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "ChurchEntryArch", mArch, copingMat, MapSurfaceKind.Ignored, true);
                FuyukiDistrictUtils.AddNode(container.transform, "GraveyardMonuments", mGraves, graveMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(container.transform, "GraveyardPlotTurf", mTurf, turfMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "GraveyardCentralMemorial", mMem, stoneMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(container.transform, "GraveyardMausoleum", mMaus, wallMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(container.transform, "GraveyardMausoleumRoof", mMausRoof, roofMat, MapSurfaceKind.Ignored, true);
                FuyukiDistrictUtils.AddNode(container.transform, "ChurchLanternFrames", mLampFrame, ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "ChurchLanternGlow", mLampGlow, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateCypressTrees()
        {
            var cypressPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CypressPrefabPath);
            if (cypressPrefab == null) return;

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("ChurchCypressTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("ChurchCypressTrees");
                group.transform.SetParent(root.transform, false);

                var spots = new (Vector3 pos, float yaw, float scaleY)[]
                {
                    (new Vector3(62.85f, YardY, -14.60f), 15f, 1.35f),
                    (new Vector3(79.15f, YardY, -14.60f), 40f, 1.42f),
                    (new Vector3(79.25f, YardY,  -7.10f), 75f, 1.30f),
                    (new Vector3(63.05f, YardY,  -7.10f), 25f, 1.25f),
                    (new Vector3(68.25f, HillY,   6.45f), 60f, 1.38f),
                    (new Vector3(78.80f, HillY,   6.35f), 10f, 1.45f),
                    (new Vector3(68.15f, HillY,  -5.35f), 50f, 1.32f),
                };

                Color darkCypress = new Color(0.46f, 0.62f, 0.44f, 1f);
                for (int i = 0; i < spots.Length; i++)
                {
                    var sp = spots[i];
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(cypressPrefab, group.transform);
                    inst.name = $"Cypress_{i:00}";
                    inst.transform.localPosition = sp.pos;
                    inst.transform.localRotation = Quaternion.Euler(0f, sp.yaw, 0f);
                    inst.transform.localScale = new Vector3(0.72f, sp.scaleY, 0.72f);
                    if (inst.TryGetComponent<FuyukiTreeInstance>(out var treeComp))
                        treeComp.Tint = darkCypress;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
