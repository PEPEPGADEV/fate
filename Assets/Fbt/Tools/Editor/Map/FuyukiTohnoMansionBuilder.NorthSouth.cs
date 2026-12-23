using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiTohnoMansionBuilder
    {
        // =========================================================================
        // 12. SOUTH GRAND ENTRANCE FORECOURT & CLASSICAL PORTICO (Ref 1 Exterior!)
        //     (1F, lx ∈ [-16, +16], lz ∈ [-39, -21.76])
        // =========================================================================

        static void BuildSouthForecourt(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            // Sunlit pale limestone flagstone arrival courtyard (Ref 1 — grand formal plaza with inlaid entrance pathway!).
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.14f, cz - 30.40f), new Vector3(32.80f, 0.28f, 18.00f));

            // --- GRAND INLAID FORECOURT ENTRANCE PATHWAY (Gate -39.04 m -> Cross-Axial Arrival Medallion at -29.44 m -> Main Portico Steps -24.45 m!) ---
            // Medallion centered cleanly on the SW Ballroom / SE Servants' Door axis (lz = -29.44 m) so all 4 arms join flush with ZERO slicing lines!
            float pathY = y0 + 0.008f;
            float medZ = -29.44f;
            float medOuterR = 3.56f;
            float southArmStart = -39.04f, southArmEnd = medZ - medOuterR + 0.04f; // -39.04 .. -32.96
            float northArmStart = medZ + medOuterR - 0.04f, northArmEnd = -24.42f; // -25.92 .. -24.42
            float southMid = (southArmStart + southArmEnd) * 0.5f, southLen = southArmEnd - southArmStart;
            float northMid = (northArmStart + northArmEnd) * 0.5f, northLen = northArmEnd - northArmStart;

            // Main axial Carrara marble walkway (split around the circular medallion — zero borders cutting through the rosette!).
            m.Marble.AddBox(new Vector3(cx, pathY, cz + southMid), new Vector3(4.36f, 0.016f, southLen));
            m.Marble.AddBox(new Vector3(cx, pathY, cz + northMid), new Vector3(4.36f, 0.016f, northLen));
            for (int side = -1; side <= 1; side += 2)
            {
                // Dark-slate runner curbs & outer marble trim flanking South & North axial walkway segments.
                m.SlateRoof.AddBox(new Vector3(cx + side * 2.36f, pathY, cz + southMid), new Vector3(0.36f, 0.016f, southLen));
                m.Marble.AddBox(new Vector3(cx + side * 2.63f, pathY, cz + southMid), new Vector3(0.18f, 0.016f, southLen));
                m.SlateRoof.AddBox(new Vector3(cx + side * 2.36f, pathY, cz + northMid), new Vector3(0.36f, 0.016f, northLen));
                m.Marble.AddBox(new Vector3(cx + side * 2.63f, pathY, cz + northMid), new Vector3(0.18f, 0.016f, northLen));

                // Lateral walkways aligned DEAD-CENTER on lz = -29.44 m from the medallion rim (±3.52 m) to SW Ballroom & SE Servants' Doors (±15.65 m)!
                float latStart = medOuterR - 0.04f, latEnd = 15.65f;
                float latMid = (latStart + latEnd) * 0.5f, latLen = latEnd - latStart;
                m.Marble.AddBox(new Vector3(cx + side * latMid, pathY, cz + medZ), new Vector3(latLen, 0.016f, 2.36f));
                m.SlateRoof.AddBox(new Vector3(cx + side * latMid, pathY, cz + medZ - 1.30f), new Vector3(latLen, 0.016f, 0.24f));
                m.SlateRoof.AddBox(new Vector3(cx + side * latMid, pathY, cz + medZ + 1.30f), new Vector3(latLen, 0.016f, 0.24f));
            }
            // Horizontal dark-slate threshold dividers framing the South promenade rhythm from the Forecourt Gate to the Medallion.
            float[] walkBands = { -37.20f, -35.10f };
            for (int i = 0; i < walkBands.Length; i++)
                m.SlateRoof.AddBox(new Vector3(cx, pathY + 0.002f, cz + walkBands[i]), new Vector3(4.36f, 0.016f, 0.16f));

            // Aristocratic circular inlaid arrival medallion (solid Carrara disc + crisp concentric slate & brass rings — 100% flush & clean!).
            Vector3 medCenter = new Vector3(cx, y0 + 0.014f, cz + medZ);
            m.Marble.AddVerticalCylinder(new Vector3(cx, y0 + 0.001f, cz + medZ), medOuterR - 0.10f, 0.017f, 32);
            AddHorizontalRing(m.SlateRoof, medCenter, medOuterR, 0.014f, 0.34f, 32);
            AddHorizontalRing(m.Marble, medCenter + Vector3.up * 0.001f, medOuterR - 0.34f, 0.014f, 0.24f, 32);
            AddHorizontalRing(m.SlateRoof, medCenter + Vector3.up * 0.002f, 1.72f, 0.014f, 0.18f, 24);
            m.Brass.AddBox(medCenter + Vector3.up * 0.004f, new Vector3(0.96f, 0.010f, 0.96f), yawDeg: 45f);
            m.Marble.AddBox(medCenter + Vector3.up * 0.006f, new Vector3(0.62f, 0.010f, 0.62f), yawDeg: 45f);

            // Refined marble arrival landing apron + 5 crisp low Ref 1 Carrara entrance steps rising smoothly into the Grand Mahogany Doors!
            m.Marble.AddBox(new Vector3(cx, y0 + 0.012f, cz - 23.00f), new Vector3(7.60f, 0.024f, 2.90f));
            for (int st = 0; st < 5; st++)
            {
                float stepZ = cz - 24.08f + st * 0.34f;
                float stepTop = y0 + (st + 1) * 0.026f;
                float depthRem = (cz - 21.80f) - stepZ;
                m.Marble.AddBox(new Vector3(cx, (y0 + stepTop) * 0.5f, stepZ + depthRem * 0.5f), new Vector3(4.36f, stepTop - y0, depthRem));
                m.Brass.AddBox(new Vector3(cx, stepTop + 0.002f, stepZ + 0.012f), new Vector3(4.30f, 0.008f, 0.028f));
            }
            for (int cs = -1; cs <= 1; cs += 2)
                m.Marble.AddBox(new Vector3(cx + cs * 2.26f, y0 + 0.14f, cz - 23.00f), new Vector3(0.18f, 0.28f, 2.36f));

            // --- CONNECTED PAIRED-COLUMN CLASSICAL ENTRANCE PORTICO & ROOF BALUSTRADE (Ref 1!) ---
            // Canopy sits in PorticoCanopyMarble/Brass (IsOccluder=true) so heroes passing underneath remain 100% readable!
            m.PorticoCanopyMarble.AddBox(new Vector3(cx, y0 + 3.44f, cz - 22.92f), new Vector3(7.90f, 0.34f, 2.96f));
            m.PorticoCanopyMarble.AddBox(new Vector3(cx, y0 + 3.68f, cz - 22.92f), new Vector3(8.20f, 0.12f, 3.16f));
            m.PorticoCanopyBrass.AddBox(new Vector3(cx, y0 + 3.28f, cz - 24.42f), new Vector3(7.80f, 0.06f, 0.06f));
            // Classical stone balcony balustrade atop the entrance portico (matching Ref 1 balcony above the front door!).
            float balBaseY = y0 + 3.74f;
            m.PorticoCanopyMarble.AddBox(new Vector3(cx, balBaseY + 0.56f, cz - 24.30f), new Vector3(8.00f, 0.12f, 0.22f));
            for (int b = -8; b <= 8; b++)
            {
                bool isPost = b == -8 || b == 0 || b == 8;
                m.PorticoCanopyMarble.AddBox(new Vector3(cx + b * 0.48f, balBaseY + 0.28f, cz - 24.30f),
                    new Vector3(isPost ? 0.22f : 0.10f, 0.56f, isPost ? 0.22f : 0.10f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                m.PorticoCanopyMarble.AddBox(new Vector3(cx + side * 3.84f, balBaseY + 0.56f, cz - 22.95f), new Vector3(0.22f, 0.12f, 2.75f));
                for (int b = 0; b < 4; b++)
                    m.PorticoCanopyMarble.AddBox(new Vector3(cx + side * 3.84f, balBaseY + 0.28f, cz - 22.00f - b * 0.62f), new Vector3(0.10f, 0.56f, 0.10f));
            }

            // Sculpted arched entrance stone surround flanking the Grand Mahogany Double Doors on the South facade (in OccFoyerFrontTrim so it fades with the wall!).
            m.OccFoyerFrontTrim.AddBox(new Vector3(cx, y0 + 2.86f, cz - 21.78f), new Vector3(4.50f, 0.34f, 0.18f));
            m.Brass.AddBox(new Vector3(cx, y0 + 2.86f, cz - 21.88f), new Vector3(0.36f, 0.42f, 0.08f));

            // --- SOUTH MANSION FRONT FACADE CLASSICAL WINDOWS, PILASTERS & SMOOTH CURVED STONE CARRIAGE CURBS (Ref 1!) ---
            m.OccFoyerFrontTrim.AddBox(new Vector3(cx, y0 + 3.16f, cz - 21.78f), new Vector3(32.20f, 0.18f, 0.16f));
            float[] frontWinXs = { 6.30f, 9.70f, 13.10f };
            float[] frontPilXs = { 4.60f, 8.00f, 11.40f, 14.80f };

            for (int side = -1; side <= 1; side += 2)
            {
                // Paired classical marble portico columns cleanly outside the 3.84 m door swing arc (±2.58 & ±3.42, z = -24.12)!
                AddClassicalColumn(m.Marble, m.Marble, m.Brass, new Vector3(cx + side * 2.58f, y0, cz - 24.12f), 3.28f, radius: 0.20f);
                AddClassicalColumn(m.Marble, m.Marble, m.Brass, new Vector3(cx + side * 3.42f, y0, cz - 24.12f), 3.28f, radius: 0.20f);

                // Rhythmic tall white-mullioned European mansion windows & classical pilasters across the South facade (in OccFoyerFront so they fade seamlessly with wall #0)!
                for (int i = 0; i < frontWinXs.Length; i++)
                    AddMultiPaneWindow(m.OccFoyerFrontTrim, m.OccFoyerFrontGlass, new Vector3(cx + side * frontWinXs[i], y0 + 1.66f, cz - 21.76f), Vector3.back, 1.85f, 2.15f, cols: 3, rows: 4);
                for (int i = 0; i < frontPilXs.Length; i++)
                    m.OccFoyerFrontTrim.AddBox(new Vector3(cx + side * frontPilXs[i], y0 + 1.62f, cz - 21.78f), new Vector3(0.36f, 3.18f, 0.14f));

                // Smooth 16-segment carved stone curved carriage parapet sweeping gracefully out from the portico columns (exact Ref 1 curve!).
                const int RampSegs = 16;
                Vector2 prevPt = new Vector2(cx + side * 3.82f, cz - 23.75f);
                float prevH = 0.76f;
                for (int k = 1; k <= RampSegs; k++)
                {
                    float u = k / (float)RampSegs;
                    float nx = cx + side * Mathf.Lerp(3.82f, 8.85f, u);
                    float nz = cz - Mathf.Lerp(23.75f, 21.92f, 1f - (1f - u) * (1f - u));
                    float nh = Mathf.Lerp(0.76f, 0.16f, u);
                    Vector2 curPt = new Vector2(nx, nz);
                    m.Marble.AddSlopedSpandrel(prevPt, curPt, y0, y0 + prevH, y0 + nh, width: 0.28f, copingGen: m.Trim[0], copeH: 0.045f, copeOverhang: 0.01f);
                    prevPt = curPt;
                    prevH = nh;
                }

                // U-shaped flanking Forecourt Wing Facades (|lx| = 16.00 m facing inward into the courtyard, Ref 1!)
                float wingFaceX = cx + side * 16.00f;
                Vector3 wingNorm = new Vector3(-side, 0f, 0f);
                AddMultiPaneWindow(m.Trim[0], m.WindowGlass, new Vector3(wingFaceX, y0 + 1.68f, cz - 24.80f), wingNorm, 2.00f, 2.15f, cols: 3, rows: 4);
                AddMultiPaneWindow(m.Trim[0], m.WindowGlass, new Vector3(wingFaceX, y0 + 1.68f, cz - 34.40f), wingNorm, 2.00f, 2.15f, cols: 3, rows: 4);
                m.Trim[0].AddBox(new Vector3(wingFaceX + wingNorm.x * 0.04f, y0 + 1.68f, cz - 22.60f), new Vector3(0.14f, 3.20f, 0.36f));
                m.Trim[0].AddBox(new Vector3(wingFaceX + wingNorm.x * 0.04f, y0 + 1.68f, cz - 26.80f), new Vector3(0.14f, 3.20f, 0.36f));
                m.Trim[0].AddBox(new Vector3(wingFaceX + wingNorm.x * 0.04f, y0 + 1.68f, cz - 32.10f), new Vector3(0.14f, 3.20f, 0.36f));
                m.Trim[0].AddBox(new Vector3(wingFaceX + wingNorm.x * 0.04f, y0 + 1.68f, cz - 36.80f), new Vector3(0.14f, 3.20f, 0.36f));

                // Estate iron-and-brass 3-globe carriage streetlamps tucked into the inner courtyard corners (exact Ref 1 placement!).
                Vector3 lp = new Vector3(cx + side * 12.60f, y0, cz - 24.20f);
                m.MahoganyDark.AddTaperedCylinder(lp, 0.22f, 0.075f, 3.30f, 8);
                AddGlobe(m.BulbGlow, lp + Vector3.up * 3.48f, 0.20f);
                for (int a = -1; a <= 1; a += 2)
                {
                    m.Brass.AddRod(lp + Vector3.up * 2.95f, lp + new Vector3(a * 0.44f, 3.22f, 0f), 0.024f, 6);
                    AddGlobe(m.BulbGlow, lp + new Vector3(a * 0.44f, 3.38f, 0f), 0.15f);
                }

                // Ref 1 foreground low rustic stone border planters & manicured flowering shrubs framing the south corners!
                // (Far SW & SE corner shade trees at ±14.50, -37.90 are now real baked Fuyuki 3D trees in BuildMansionForestChunks!)
                m.Marble.AddBox(new Vector3(cx + side * 10.60f, y0 + 0.36f, cz - 38.20f), new Vector3(9.80f, 0.72f, 1.45f));
                m.RoseBush.AddBox(new Vector3(cx + side * 10.00f, y0 + 0.88f, cz - 38.20f), new Vector3(7.20f, 0.56f, 1.12f));
                for (int sh = 0; sh < 4; sh++)
                    AddGlobe(m.RoseBush, new Vector3(cx + side * (7.10f + sh * 1.90f), y0 + 1.06f, cz - 38.20f), 0.56f + (sh % 2) * 0.10f);

                // Classical stone arrival gate piers & glowing globe lanterns flanking the South Forecourt Gate (±4.55 m)!
                m.Marble.AddBox(new Vector3(cx + side * 4.55f, y0 + 1.12f, cz - 39.36f), new Vector3(1.05f, 2.24f, 1.05f));
                m.Marble.AddBox(new Vector3(cx + side * 4.55f, y0 + 2.30f, cz - 39.36f), new Vector3(1.20f, 0.14f, 1.20f));
                AddGlobe(m.BulbGlow, new Vector3(cx + side * 4.55f, y0 + 2.58f, cz - 39.36f), 0.22f);

                // Split classical stone balustrade flanking the South Forecourt Gate (NEVER blocking the entrance gap ±4.55 m!).
                float wallMidX = side * 10.60f;
                float wallLen = 11.20f;
                m.Marble.AddBox(new Vector3(cx + wallMidX, y0 + 0.46f, cz - 39.36f), new Vector3(wallLen, 0.92f, 0.64f));
                m.Marble.AddBox(new Vector3(cx + wallMidX, y0 + 0.98f, cz - 39.36f), new Vector3(wallLen + 0.12f, 0.12f, 0.78f));
            }

            // Flush stone gate threshold + see-through wrought-iron courtyard gates connecting the South Approach Avenue straight into the Forecourt!
            m.Marble.AddBox(new Vector3(cx, y0 + 0.010f, cz - 39.36f), new Vector3(8.10f, 0.024f, 0.76f));
            AddWroughtIronGateSpan(m, new Vector3(cx, y0 + 0.02f, cz - 39.36f), totalWidth: 8.00f, edgeH: 1.56f, centerH: 1.98f, barsPerLeaf: 8);

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_forecourt", Pos = new Vector3(cx, y0 + 6.40f, cz - 29.00f), Color = new Color(1.00f, 0.96f, 0.86f), Range = 26.0f, Intensity = 13.5f });
        }

        // =========================================================================
        // 13. NORTH REAR ROSE GARDEN & MARBLE FOUNTAIN COURTYARD (1F, lx ∈ [-18.56, +18.56], lz ∈ [+16.64, +39.04])
        // =========================================================================

        static void BuildNorthRoseGarden(MansionMeshes m, float cx, float cz, float y0, List<MansionLightSpec> lights)
        {
            // Lush sunlit lawn base + crisp cross-axial limestone flagstone promenade & central fountain plaza!
            m.GardenLawn.AddBox(new Vector3(cx, y0 - 0.15f, cz + 27.84f), new Vector3(38.00f, 0.28f, 23.00f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 32.96f), new Vector3(37.40f, 0.04f, 4.40f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 28.16f), new Vector3(11.60f, 0.04f, 11.60f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 27.84f), new Vector3(4.20f, 0.04f, 21.80f));
            m.GardenStone.AddBox(new Vector3(cx, y0 - 0.01f, cz + 19.60f), new Vector3(36.00f, 0.04f, 4.20f));

            // Flanking masonry walls separating Rose Garden from NW/NE Garden Terrace Stairs (|lx| = 18.88 m, GLAZED FRENCH DOORS at lz = +32.96 m!).
            for (int side = -1; side <= 1; side += 2)
            {
                AddSegmentedWallZ(m, cx, cz, side * 18.88f, 16.64f, 39.04f, y0, y0 + 3.55f, new[] { (32.96f, 3.20f) });
                float wallInX = cx + side * 18.56f;
                Vector3 inward = new Vector3(-side, 0f, 0f);
                // Classical pilasters & garden wall sconces adorning the Rose Garden flanking walls!
                float[] gPilZs = { 19.2f, 23.6f, 28.0f, 30.8f, 35.1f, 38.2f };
                for (int p = 0; p < gPilZs.Length; p++)
                    m.Trim[1].AddBox(new Vector3(wallInX + inward.x * 0.05f, y0 + 1.75f, cz + gPilZs[p]), new Vector3(0.14f, 3.45f, 0.34f));
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(wallInX + inward.x * 0.10f, y0 + 2.20f, cz + 30.80f), inward);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(wallInX + inward.x * 0.10f, y0 + 2.20f, cz + 35.10f), inward);
            }

            // North Rear Perimeter Garden Wall split cleanly around a central wrought-iron garden gate opening (±2.10 m, lz = +39.36 m)!
            for (int side = -1; side <= 1; side += 2)
            {
                float segMidX = side * 10.65f;
                float segLen = 17.10f;
                m.Marble.AddBox(new Vector3(cx + segMidX, y0 + 0.90f, cz + 39.36f), new Vector3(segLen, 1.80f, 0.64f));
                m.Marble.AddBox(new Vector3(cx + segMidX, y0 + 1.88f, cz + 39.36f), new Vector3(segLen + 0.12f, 0.16f, 0.80f));
                float[] nPostXs = { 2.15f, 6.20f, 10.40f, 14.60f, 18.60f };
                for (int pi = 0; pi < nPostXs.Length; pi++)
                {
                    Vector3 post = new Vector3(cx + side * nPostXs[pi], y0, cz + 39.36f);
                    float postH = pi == 0 ? 2.68f : 2.50f;
                    float postW = pi == 0 ? 0.88f : 0.74f;
                    m.Marble.AddBox(post + Vector3.up * (postH * 0.5f), new Vector3(postW, postH, postW + 0.08f));
                    AddGlobe(m.BulbGlow, post + Vector3.up * (postH + 0.24f), pi == 0 ? 0.21f : 0.18f);
                }
            }
            m.Marble.AddBox(new Vector3(cx, y0 + 0.010f, cz + 39.36f), new Vector3(3.60f, 0.024f, 0.76f));
            AddWroughtIronGateSpan(m, new Vector3(cx, y0 + 0.02f, cz + 39.36f), totalWidth: 3.45f, edgeH: 1.72f, centerH: 2.14f, barsPerLeaf: 5);

            // --- CENTRAL SCULPTED MARBLE FOUNTAIN (matches nav obstacle center lx = 0, lz = +28.16 m, R = 3.20 m!) ---
            Vector3 fc = new Vector3(cx, y0, cz + 28.16f);
            m.Marble.AddTaperedCylinder(fc, 3.16f, 3.26f, 0.64f, 24);
            // Molded outer curb ring framing the clear turquoise reflecting pool!
            AddHorizontalRing(m.Marble, fc + Vector3.up * 0.68f, 3.04f, 0.18f, 0.38f, 24);
            m.FountainWater.AddVerticalCylinder(fc + Vector3.up * 0.66f, 2.86f, 0.03f, 24);
            m.Marble.AddTaperedCylinder(fc + Vector3.up * 0.66f, 0.68f, 0.44f, 1.12f, 14);
            m.Marble.AddTaperedCylinder(fc + Vector3.up * 1.72f, 0.52f, 1.50f, 0.34f, 18);
            AddHorizontalRing(m.Marble, fc + Vector3.up * 2.08f, 1.40f, 0.12f, 0.18f, 18);
            m.FountainWater.AddVerticalCylinder(fc + Vector3.up * 2.06f, 1.32f, 0.03f, 18);
            // Sculpted antique brass baroque finial spire + delicate concentric water ripple rings (NO solid blue cone!).
            m.Marble.AddTaperedCylinder(fc + Vector3.up * 2.06f, 0.32f, 0.16f, 0.88f, 12);
            m.Brass.AddTaperedCylinder(fc + Vector3.up * 2.92f, 0.24f, 0.10f, 0.36f, 10);
            AddGlobe(m.Brass, fc + Vector3.up * 3.36f, 0.14f);
            m.Brass.AddTaperedCylinder(fc + Vector3.up * 3.48f, 0.08f, 0.015f, 0.38f, 8);
            AddHorizontalRing(m.Trim[1], fc + Vector3.up * 0.68f, 1.65f, 0.008f, 0.04f, 24);
            AddHorizontalRing(m.Trim[1], fc + Vector3.up * 0.68f, 2.25f, 0.008f, 0.03f, 24);
            AddHorizontalRing(m.Trim[1], fc + Vector3.up * 2.08f, 0.78f, 0.008f, 0.03f, 18);

            // Symmetrical blooming rose parterre beds, sculpted estate cypress trees & marble garden benches!
            for (int side = -1; side <= 1; side += 2)
            {
                m.RoseBush.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.52f, cz + 25.40f), new Vector3(7.20f, 1.04f, 3.80f));
                m.Marble.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.15f, cz + 25.40f), new Vector3(7.55f, 0.30f, 4.15f));
                m.RoseBush.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.52f, cz + 37.60f), new Vector3(7.40f, 1.04f, 1.60f));
                m.Marble.AddBox(new Vector3(cx + side * 12.00f, y0 + 0.14f, cz + 37.60f), new Vector3(7.70f, 0.28f, 1.85f));
                // (NW & NE Rose Garden corner cypress trees at ±16.30, +37.40 are now real baked Fuyuki 3D cypresses in BuildMansionForestChunks!)
                // Garden marble benches facing the fountain!
                Vector3 bn = new Vector3(cx + side * 6.40f, y0, cz + 28.16f);
                m.Marble.AddBox(bn + Vector3.up * 0.48f, new Vector3(0.68f, 0.12f, 2.20f));
                m.Marble.AddBox(bn + new Vector3(0f, 0.24f, -0.78f), new Vector3(0.56f, 0.48f, 0.24f));
                m.Marble.AddBox(bn + new Vector3(0f, 0.24f, 0.78f), new Vector3(0.56f, 0.48f, 0.24f));
                // Classical walkway lanterns flanking the fountain square!
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 gl = new Vector3(cx + side * 5.80f, y0, cz + 28.16f + sz * 5.80f);
                    m.MahoganyDark.AddTaperedCylinder(gl, 0.16f, 0.07f, 2.50f, 8);
                    AddGlobe(m.BulbGlow, gl + Vector3.up * 2.66f, 0.18f);
                }
            }

            lights.Add(new MansionLightSpec { Name = "m_mansion_light_rose_garden", Pos = new Vector3(cx, y0 + 7.60f, cz + 28.16f), Color = new Color(0.94f, 0.97f, 1.00f), Range = 28.0f, Intensity = 12.5f });
        }

        // =========================================================================
        // 14. UPPER SUITES (NW AKIHA SALON & STUDY + NE HISUI/GUEST SUITE & SHIKI BEDROOM)
        //     + 1F GALLERY HALLWAYS + ALL 4 SECONDARY STAIRCASES
        // =========================================================================

        static void BuildUpperSuitesAndAllSecondaryStairs(
            MansionMeshes m, float cx, float cz, float y0, float y2, List<MansionLightSpec> lights)
        {
            float railH = 0.94f;
            float rise = y2 - y0; // 3.20 m
            const int Steps = 24;
            float stepH = rise / Steps;

            for (int side = -1; side <= 1; side += 2)
            {
                int sec = side < 0 ? 2 : 4; // NW=2, NE=4
                var parquet = m.Parquet[sec];
                var wood = m.Mahogany[sec];
                var red = m.CarpetRed[sec];
                var plaster = m.Plaster[sec];
                var trim = m.Trim[sec];

                // --- 1F NW/NE GROUND GALLERY HALLWAYS (|lx| ∈ [32.00, 56.96], lz ∈ [+8.96, +16.64], y0) ---
                parquet.AddBox(new Vector3(cx + side * 44.48f, y0 - 0.14f, cz + 12.80f), new Vector3(25.40f, 0.28f, 8.20f));
                AddRunnerX(red, m.CarpetGold, cx, cz, side < 0 ? -55.40f : 32.20f, side < 0 ? -32.20f : 55.40f, 12.80f, 2.40f, y0, 0.13f);
                // Gallery corridor wainscoting, framed Baroque portraits, twin wall sconces, console tables & outer curtained end-window!
                m.MahoganyDark.AddBox(new Vector3(cx + side * 44.50f, y0 + 0.56f, cz + 16.60f), new Vector3(24.60f, 1.12f, 0.08f));
                wood.AddBox(new Vector3(cx + side * 44.50f, y0 + 1.14f, cz + 16.58f), new Vector3(24.70f, 0.08f, 0.12f));
                float[] galArtXs = { 35.8f, 41.8f, 47.8f, 53.2f };
                for (int g = 0; g < galArtXs.Length; g++)
                {
                    float gx = cx + side * galArtXs[g];
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(gx, y0 + 2.18f, cz + 16.60f), Vector3.back, 1.85f, 1.15f);
                    AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(gx + side * 1.45f, y0 + 2.18f, cz + 16.54f), Vector3.back);
                    if (g == 1 || g == 2)
                    {
                        // Slim antique marble-topped gallery console table tucked cleanly against North corridor wall!
                        wood.AddBox(new Vector3(gx, y0 + 0.42f, cz + 16.22f), new Vector3(1.65f, 0.84f, 0.52f));
                        m.Marble.AddBox(new Vector3(gx, y0 + 0.86f, cz + 16.22f), new Vector3(1.78f, 0.06f, 0.60f));
                        m.CreamFabric.AddTaperedCylinder(new Vector3(gx, y0 + 0.89f, cz + 16.22f), 0.10f, 0.14f, 0.34f, 8);
                    }
                }
                AddCurtainedWindow(trim, m.WindowGlass, m.CurtainGreen, m.Brass,
                    new Vector3(cx + side * 56.94f, y0 + 2.05f, cz + 12.80f), new Vector3(-side, 0f, 0f), 2.40f, 2.45f);

                // --- 2F UPPER VESTIBULES (L-shaped deck matching nav, ZERO carpet Z-fighting!) ---
                parquet.AddBox(new Vector3(cx + side * 20.48f, y2 - 0.14f, cz + 12.96f), new Vector3(7.68f, 0.28f, 6.72f));
                parquet.AddBox(new Vector3(cx + side * 21.76f, y2 - 0.14f, cz + 18.72f), new Vector3(5.12f, 0.28f, 4.80f));
                // Mahogany fascia & turned balustrade closing the South cliff edge (lz = +9.60 m, |lx| ∈ [16.64, 24.32])!
                m.MahoganyDark.AddBox(new Vector3(cx + side * 20.48f, y2 - 0.24f, cz + 9.60f), new Vector3(7.80f, 0.44f, 0.38f));
                wood.AddBox(new Vector3(cx + side * 20.48f, y2 - 0.46f, cz + 9.60f), new Vector3(7.88f, 0.09f, 0.44f));
                AddHorizontalBalustrade(m.MahoganyDark, wood, m.Brass,
                    new Vector3(cx + side * 16.64f, y2, cz + 9.60f),
                    new Vector3(cx + side * 24.32f, y2, cz + 9.60f),
                    railH, placeStartPost: false, placeEndPost: true);
                // Seamless non-overlapping L-junction carpet:
                // Horizontal band runs from |lx| = 16.64 to 20.66 (meets vertical runner edge at |lx| = 21.76 - 1.10 = 20.66!).
                // Vertical band runs from lz = 11.70 to 21.12 at |lx| = 21.76, width 2.20 m, with inner side gold border opened cleanly at lz ∈ [11.83, 13.77]!
                float vXMin = side < 0 ? -20.66f : 16.64f;
                float vXMax = side < 0 ? -16.64f : 20.66f;
                AddRunnerX(red, m.CarpetGold, cx, cz, vXMin, vXMax, 12.80f, 2.20f, y2, 0.13f);
                // Vertical vestibule band (|lx| ∈ [20.66, 22.86], lz ∈ [11.70, 21.12]):
                float vx = cx + side * 21.76f;
                float vRedW = 2.20f - 0.26f;
                red.AddBox(new Vector3(vx, y2 + 0.008f, cz + 16.41f), new Vector3(vRedW, 0.016f, 9.42f));
                // Outer vertical gold border (|lx| = 22.795): cleanly opens across the Wing Staircase connector (lz ∈ [11.70, 13.75]) so zero gold lines slice across crimson!
                m.CarpetGold.AddBox(new Vector3(cx + side * 22.795f, y2 + 0.008f, cz + 17.435f), new Vector3(0.13f, 0.016f, 7.37f));
                red.AddBox(new Vector3(cx + side * 22.795f, y2 + 0.008f, cz + 12.79f), new Vector3(0.13f, 0.016f, 1.92f));
                m.CarpetGold.AddBox(new Vector3(cx + side * 22.795f, y2 + 0.008f, cz + 11.765f), new Vector3(0.13f, 0.016f, 0.13f));
                // South horizontal cap closing the L-corner at lz = 11.765!
                m.CarpetGold.AddBox(new Vector3(vx, y2 + 0.008f, cz + 11.765f), new Vector3(vRedW, 0.016f, 0.13f));
                // Inner vertical gold border (|lx| = 20.725) runs ONLY north of the horizontal runner (lz ∈ [13.77, 21.12]) + red fill across the junction!
                m.CarpetGold.AddBox(new Vector3(cx + side * 20.725f, y2 + 0.008f, cz + 17.445f), new Vector3(0.13f, 0.016f, 7.35f));
                red.AddBox(new Vector3(cx + side * 20.725f, y2 + 0.008f, cz + 12.80f), new Vector3(0.13f, 0.016f, 1.94f));
                m.CarpetGold.AddBox(new Vector3(cx + side * 20.725f, y2 + 0.008f, cz + 11.765f), new Vector3(0.13f, 0.016f, 0.13f));
                // Outer short connecting runner toward the Wing Staircase top (|lx| ∈ [22.86, 24.32], exact alignment lz = 12.80, width 2.20 m!).
                AddRunnerX(red, m.CarpetGold, cx, cz, side < 0 ? -24.32f : 22.86f, side < 0 ? -22.86f : 24.32f, 12.80f, 2.20f, y2, 0.13f);

                // Framed Baroque oil painting & sconce on the North Vestibule wall (clearly visible, out of Door #17/#18 swing arc!).
                AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + side * 17.90f, y2 + 1.95f, cz + 15.96f), Vector3.back, 1.65f, 1.15f);

                // --- NW & NE INTERIOR WING STAIRCASES (|lx| ∈ [24.32, 32.00], lz ∈ [+10.24, +14.72], 4.48 m wide, 24 steps!) ---
                float wStairD = 7.68f / Steps; // 0.32 m
                float wMidZ = cz + 12.48f;
                const float wThick = 0.015f;
                for (int i = 0; i < Steps; i++)
                {
                    float ax0 = 32.00f - i * wStairD;
                    float ax1 = ax0 - wStairD;
                    float axMid = (ax0 + ax1) * 0.5f;
                    float yt = y0 + (i + 1) * stepH;
                    float yb = y0 + i * stepH;
                    float wx = cx + side * axMid;
                    float riserX = cx + side * (ax0 + wThick * 0.5f + 0.006f);

                    wood.AddBox(new Vector3(wx, (y0 + yt) * 0.5f, wMidZ), new Vector3(wStairD + 0.01f, yt - y0, 4.48f));
                    // Full tread + riser crimson-and-gold runner (zero bare step gaps!)
                    red.AddBox(new Vector3(wx, yt + wThick * 0.5f, wMidZ), new Vector3(wStairD + 0.016f, wThick, 2.54f));
                    red.AddBox(new Vector3(riserX, (yb + yt) * 0.5f, wMidZ), new Vector3(wThick, stepH + wThick, 2.54f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float gz = wMidZ + s * 1.40f;
                        m.CarpetGold.AddBox(new Vector3(wx, yt + wThick * 0.5f, gz), new Vector3(wStairD + 0.016f, wThick, 0.24f));
                        m.CarpetGold.AddBox(new Vector3(riserX, (yb + yt) * 0.5f, gz), new Vector3(wThick, stepH + wThick, 0.24f));
                    }
                    // Slender polished brass stair rod nested cleanly in the tread-riser crease!
                    m.Brass.AddBox(new Vector3(cx + side * (ax0 + 0.014f), yb + 0.018f, wMidZ), new Vector3(0.022f, 0.022f, 3.16f));
                }
                // Sloped mahogany balustrades flanking BOTH South (+10.00 m) and North (+14.96 m) edges of the Wing Staircase!
                float[] wsRailZs = { cz + 10.00f, cz + 14.96f };
                for (int r = 0; r < wsRailZs.Length; r++)
                {
                    Vector3 rb = new Vector3(cx + side * 32.00f, y0 + 0.14f, wsRailZs[r]);
                    Vector3 rt = new Vector3(cx + side * 24.32f, y2, wsRailZs[r]);
                    m.MahoganyDark.AddSlopedSpandrel(new Vector2(rb.x, wsRailZs[r]), new Vector2(rt.x, wsRailZs[r]),
                        y0, y0 + 0.14f, y2 + 0.08f, 0.30f, wood, 0.05f, 0.02f);
                    AddNewelPost(m.MahoganyDark, wood, m.Brass, new Vector3(rb.x, y0, wsRailZs[r]), 1.16f, 0.30f);
                    AddProfiledHandrailSegment(m.MahoganyDark, wood, rb + Vector3.up * railH, rt + Vector3.up * railH, 0.14f, 0.085f);
                    for (int k = 1; k <= 20; k++)
                        AddTurnedBaluster(wood, Vector3.Lerp(rb, rt, k / 21f), railH - 0.06f);
                }

                // --- NW & NE GARDEN TERRACE STAIRCASES (|lx| ∈ [19.20, 24.32], lz ∈ [+21.12, +28.80], 5.12 m wide, 24 stone steps!) ---
                float gMidX = cx + side * 21.76f;
                float gStairD = 7.68f / Steps;
                for (int i = 0; i < Steps; i++)
                {
                    float z0 = 28.80f - i * gStairD;
                    float z1 = z0 - gStairD;
                    float yt = y0 + (i + 1) * stepH;
                    m.GardenStone.AddBox(new Vector3(gMidX, (y0 + yt) * 0.5f, cz + (z0 + z1) * 0.5f), new Vector3(5.12f, yt - y0, gStairD + 0.01f));
                    m.Marble.AddBox(new Vector3(gMidX, yt - 0.016f, cz + z0 + 0.01f), new Vector3(5.12f, 0.032f, 0.04f));
                }
                // Sleek wall-mounted brass handrails descending the Garden Terrace stone stairs!
                for (int s = -1; s <= 1; s += 2)
                {
                    float hx = gMidX + s * 2.38f;
                    m.Brass.AddRod(new Vector3(hx, y2 + 0.88f, cz + 21.12f), new Vector3(hx, y0 + 0.88f, cz + 28.80f), 0.032f, 6);
                }
                // Lower 1F Garden Terrace Landing (+28.80..+39.04 m, y0) leading straight into the Glazed Rose Garden French Doors (+32.96 m)!
                m.GardenStone.AddBox(new Vector3(gMidX, y0 - 0.14f, cz + 33.92f), new Vector3(5.40f, 0.28f, 10.60f));
                m.Marble.AddBox(new Vector3(gMidX, y0 + 0.90f, cz + 39.36f), new Vector3(5.80f, 1.80f, 0.64f));
                m.Marble.AddBox(new Vector3(gMidX, y0 + 1.88f, cz + 39.36f), new Vector3(5.90f, 0.14f, 0.78f));
                // Decorative classical marble planter urns framing the lower garden terrace landing!
                Vector3 gUrn = new Vector3(gMidX, y0, cz + 37.90f);
                m.Marble.AddBox(gUrn + Vector3.up * 0.34f, new Vector3(0.88f, 0.68f, 0.88f));
                m.RoseBush.AddBox(gUrn + Vector3.up * 0.92f, new Vector3(0.76f, 0.64f, 0.76f));

                // --- 2F UPPER SUITES DECK & REFINED CUTAWAY WALLS (|lx| ∈ [24.96, 56.96], lz ∈ [+17.28, +39.04], y2 = 5.76 m!) ---
                parquet.AddBox(new Vector3(cx + side * 40.96f, y2 - 0.14f, cz + 28.16f), new Vector3(32.60f, 0.28f, 22.40f));

                // South Suite Wall separating 1F NW/NE Hallway from 2F Suites (lz = +16.96 m):
                // Refined cutaway height y2 + 1.35 m (instead of 9.16 m!) so Door #19/#20 & 2F Suites stay 100% VISIBLE from the 55° camera!
                AddSolidWallSegmentX(m, cx, cz, side < 0 ? -56.96f : 24.32f, side < 0 ? -24.32f : 56.96f, 16.96f, y0, y2 + 1.35f);

                // Inner Suite Wall separating 2F Vestibule/Garden Stair from Akiha Salon / East Guest Suite (|lx| = 24.64 m, SWINGING DOOR at lz = +19.20 m, y2!).
                float suiteDivTopY = y2 + 3.05f;
                AddSegmentedWallZ(m, cx, cz, side * 24.64f, 16.96f, 39.04f, y0, suiteDivTopY, new[] { (19.20f, 2.56f) }, doorBaseY: y2);

                // Mid Suite Dividing Wall (Akiha Salon <-> Akiha Study & Guest Suite <-> Shiki's Bedroom at |lx| = 39.36 m, SWINGING DOOR at lz = +28.16 m, y2!).
                AddSegmentedWallZ(m, cx, cz, side * 39.36f, 17.28f, 39.04f, y2, suiteDivTopY, new[] { (28.16f, 2.56f) }, doorBaseY: y2);

                // Outer North & Side Suite Walls — cleanly butt-joined at z = +8.64 (ZERO overlap with Wings.cs!)
                float outerNorthTopY = y2 + 3.80f;
                plaster.AddBox(new Vector3(cx + side * 57.28f, (y0 + outerNorthTopY) * 0.5f, cz + 24.16f), new Vector3(0.64f, outerNorthTopY - y0, 31.04f));
                plaster.AddBox(new Vector3(cx + side * 40.96f, (y0 + outerNorthTopY) * 0.5f, cz + 39.36f), new Vector3(33.28f, outerNorthTopY - y0, 0.64f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 40.96f, outerNorthTopY + 0.05f, cz + 39.36f), new Vector3(33.36f, 0.12f, 0.74f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 57.28f, outerNorthTopY + 0.05f, cz + 24.16f), new Vector3(0.74f, 0.12f, 31.12f));
                // Interior mahogany wainscoting along the North wall of both 2F Suites!
                m.MahoganyDark.AddBox(new Vector3(cx + side * 40.96f, y2 + 0.52f, cz + 39.00f), new Vector3(31.80f, 1.04f, 0.08f));
                wood.AddBox(new Vector3(cx + side * 40.96f, y2 + 1.06f, cz + 38.98f), new Vector3(31.90f, 0.07f, 0.12f));

                float[] nWinXs = { 29.0f, 34.8f, 44.5f, 51.5f };
                for (int i = 0; i < nWinXs.Length; i++)
                {
                    AddCurtainedWindow(trim, m.WindowGlass, m.CurtainGreen, m.Brass,
                        new Vector3(cx + side * nWinXs[i], y2 + 2.15f, cz + 39.02f), Vector3.back, 2.45f, 2.55f);
                }
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 31.90f, y2 + 2.35f, cz + 38.94f), Vector3.back);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 48.00f, y2 + 2.35f, cz + 38.94f), Vector3.back);

                // Deep aristocratic inset-framed burgundy carpets in BOTH inner & outer 2F suites!
                AddInsetFramedCarpet(red, m.CarpetGold, cx, cz, side < 0 ? -37.20f : 26.80f, side < 0 ? -26.80f : 37.20f, 19.60f, 36.40f, y2, outerRim: 0.22f, goldW: 0.13f);
                AddInsetFramedCarpet(red, m.CarpetGold, cx, cz, side < 0 ? -54.80f : 41.60f, side < 0 ? -41.60f : 54.80f, 19.60f, 36.40f, y2, outerRim: 0.22f, goldW: 0.13f);

                // --- ROOM-SPECIFIC RICH TSUKIHIME FURNISHINGS ---
                if (side < 0)
                {
                    // NW Inner: AKIHA'S PRIVATE CRIMSON TEA SALON — distinct parlor with carpet medallion, upright piano & tea salon!
                    Vector3 sTable = new Vector3(cx - 32.00f, y2, cz + 28.16f);
                    AddCarpetMedallion(m.CarpetGold, red, sTable, outerRadius: 3.15f);
                    AddCoffeeTable(wood, m.MahoganyDark, m.CreamFabric, m.Brass, sTable, 2.25f, 2.25f, 0.58f, addTeaSet: true);
                    // Twin plush velvet armchairs framing Akiha's salon tea table (West & East sides, clear of landmark (-32, +23)!)
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, sTable + new Vector3(-2.15f, 0f, 0f), yawDeg: 90f, width: 1.55f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, sTable + new Vector3(2.15f, 0f, 0f), yawDeg: -90f, width: 1.55f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, sTable + new Vector3(0f, 0f, 2.35f), yawDeg: 180f, width: 2.80f);
                    // Upright Ebony Parlor Piano with ivory keyboard & velvet stool along the South wall (signature Akiha detail!)
                    Vector3 upP = new Vector3(cx - 32.00f, y2, cz + 17.95f);
                    m.PianoBlack.AddBox(upP + Vector3.up * 0.68f, new Vector3(2.20f, 1.36f, 0.72f));
                    m.PianoBlack.AddBox(upP + new Vector3(0f, 0.76f, 0.42f), new Vector3(2.12f, 0.14f, 0.34f));
                    m.CreamFabric.AddBox(upP + new Vector3(0f, 0.84f, 0.46f), new Vector3(1.88f, 0.04f, 0.22f));
                    m.Brass.AddBox(upP + new Vector3(0f, 1.16f, 0.38f), new Vector3(0.86f, 0.24f, 0.04f));
                    m.PianoBlack.AddBox(upP + new Vector3(0f, 0.46f, 1.10f), new Vector3(1.10f, 0.08f, 0.42f));
                    red.AddBox(upP + new Vector3(0f, 0.52f, 1.10f), new Vector3(1.02f, 0.05f, 0.36f));
                    for (int ps = -1; ps <= 1; ps += 2)
                        m.PianoBlack.AddBox(upP + new Vector3(ps * 0.44f, 0.23f, 1.10f), new Vector3(0.08f, 0.46f, 0.36f));
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx - 32.00f, y2, cz + 38.00f), yawDeg: 180f, width: 3.40f);
                    // Decorative marble console & gilded tea cabinet against East wall (clear of Door #19 at z = 19.20!)
                    wood.AddBox(new Vector3(cx - 25.45f, y2 + 0.48f, cz + 28.16f), new Vector3(0.95f, 0.96f, 4.20f));
                    m.Marble.AddBox(new Vector3(cx - 25.45f, y2 + 1.00f, cz + 28.16f), new Vector3(1.08f, 0.08f, 4.35f));
                    m.Brass.AddTaperedCylinder(new Vector3(cx - 25.45f, y2 + 1.04f, cz + 27.10f), 0.14f, 0.18f, 0.38f, 8);
                    m.CreamFabric.AddTaperedCylinder(new Vector3(cx - 25.45f, y2 + 1.04f, cz + 29.20f), 0.12f, 0.18f, 0.34f, 8);
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 29.60f, y2, cz + 18.10f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 34.40f, y2, cz + 38.00f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 29.80f, y2, cz + 30.20f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.00f, y2, cz + 22.00f), Vector3.right, 4.40f, 2.85f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.00f, y2, cz + 34.20f), Vector3.right, 4.40f, 2.85f);
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 25.00f, y2 + 2.00f, cz + 28.16f), Vector3.left, 2.60f, 1.35f);
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx - 25.00f, y2 + 2.00f, cz + 34.40f), Vector3.left, 2.00f, 1.25f);
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 25.80f, y2, cz + 38.00f));
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 38.00f, y2, cz + 18.20f));

                    // NW Outer: AKIHA'S PRIVATE STUDY — executive desk over carpet medallion, brass globe, crimson tapestry & archives!
                    Vector3 desk = new Vector3(cx - 48.64f, y2, cz + 30.08f);
                    AddCarpetMedallion(m.CarpetGold, red, desk, outerRadius: 3.10f);
                    wood.AddBox(desk + Vector3.up * 0.44f, new Vector3(3.30f, 0.88f, 1.90f));
                    m.MahoganyDark.AddBox(desk + Vector3.up * 0.90f, new Vector3(3.50f, 0.08f, 2.10f));
                    m.CurtainGreen.AddBox(desk + new Vector3(0f, 0.95f, 0f), new Vector3(1.30f, 0.015f, 0.82f));
                    m.CreamFabric.AddBox(desk + new Vector3(0.08f, 0.962f, -0.04f), new Vector3(0.46f, 0.012f, 0.34f), yawDeg: -8f);
                    m.Brass.AddVerticalCylinder(desk + new Vector3(0.54f, 0.95f, 0.24f), 0.055f, 0.09f, 8);
                    m.BooksRed.AddBox(desk + new Vector3(1.15f, 1.00f, 0.25f), new Vector3(0.42f, 0.14f, 0.34f));
                    m.BooksBlue.AddBox(desk + new Vector3(1.12f, 1.12f, 0.20f), new Vector3(0.36f, 0.10f, 0.30f));
                    // Crimson & gold Tohno family crest tapestry hanging between the Study North windows!
                    red.AddBox(new Vector3(cx - 48.00f, y2 + 2.05f, cz + 38.94f), new Vector3(1.65f, 1.95f, 0.05f));
                    m.CarpetGold.AddBox(new Vector3(cx - 48.00f, y2 + 2.05f, cz + 38.90f), new Vector3(0.70f, 0.70f, 0.03f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 45f);
                    m.Brass.AddBox(new Vector3(cx - 48.00f, y2 + 3.05f, cz + 38.92f), new Vector3(1.90f, 0.06f, 0.08f));
                    // Executive armchair behind desk + twin visitor armchairs facing Akiha's desk!
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, desk + new Vector3(0f, 0f, 1.45f), yawDeg: 180f, width: 1.20f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, desk + new Vector3(-0.95f, 0f, -1.65f), yawDeg: 0f, width: 1.05f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, desk + new Vector3(0.95f, 0f, -1.65f), yawDeg: 0f, width: 1.05f);
                    AddBankerDeskLamp(m.Brass, m.CurtainGreen, m.BulbGlow, desk + new Vector3(-1.20f, 0.94f, -0.35f));
                    AddGlobeStand(wood, m.Brass, m.Marble, new Vector3(cx - 52.80f, y2, cz + 32.40f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 56.88f, y2, cz + 23.50f), Vector3.right, 5.40f, 3.00f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 56.88f, y2, cz + 32.50f), Vector3.right, 5.40f, 3.00f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.72f, y2, cz + 22.00f), Vector3.left, 4.40f, 2.85f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx - 39.72f, y2, cz + 34.20f), Vector3.left, 4.40f, 2.85f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx - 48.20f, y2, cz + 18.20f), yawDeg: 0f, width: 3.40f);
                    AddCoffeeTable(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx - 48.20f, y2, cz + 19.80f), 1.60f, 0.90f, 0.48f, addTeaSet: true);
                    AddGrandfatherClock(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx - 42.20f, y2, cz + 38.40f));
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.80f, y2, cz + 18.20f));
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx - 55.80f, y2, cz + 38.00f));
                }
                else
                {
                    // NE Inner: HISUI & KOHAKU'S MAIDS' TEA & LINEN SUITE — distinctly furnished (NO LONGER a clone of Akiha's Salon!).
                    // Central walnut tea-service & linen prep table with 3-tier brass tea stand, folded linens & 4 carved wooden chairs (exact nav footprint!).
                    Vector3 gTable = new Vector3(cx + 32.00f, y2, cz + 28.16f);
                    AddCoffeeTable(wood, m.MahoganyDark, m.CreamFabric, m.Brass, gTable, 3.20f, 1.75f, 0.78f, addTeaSet: true);
                    // 3-tier Victorian brass afternoon-tea stand + neatly folded white linen stacks + porcelain flower vase!
                    Vector3 tier = gTable + new Vector3(-0.78f, 0.78f, 0.12f);
                    m.Brass.AddVerticalCylinder(tier, 0.025f, 0.52f, 8);
                    m.CreamFabric.AddVerticalCylinder(tier + Vector3.up * 0.12f, 0.24f, 0.025f, 12);
                    m.CreamFabric.AddVerticalCylinder(tier + Vector3.up * 0.30f, 0.18f, 0.025f, 12);
                    m.CreamFabric.AddVerticalCylinder(tier + Vector3.up * 0.46f, 0.12f, 0.025f, 12);
                    m.CreamFabric.AddBox(gTable + new Vector3(0.95f, 0.84f, -0.22f), new Vector3(0.62f, 0.12f, 0.46f));
                    m.CreamFabric.AddBox(gTable + new Vector3(0.95f, 0.94f, -0.22f), new Vector3(0.56f, 0.08f, 0.42f));
                    m.CreamFabric.AddTaperedCylinder(gTable + new Vector3(0.92f, 0.78f, 0.42f), 0.08f, 0.12f, 0.26f, 8);
                    m.RoseBush.AddBox(gTable + new Vector3(0.92f, 1.10f, 0.42f), new Vector3(0.28f, 0.22f, 0.28f));
                    AddChairYaw(wood, m.MahoganyDark, m.CurtainGreen, gTable + new Vector3(-0.85f, 0f, -1.22f), yawDeg: 0f);
                    AddChairYaw(wood, m.MahoganyDark, m.CurtainGreen, gTable + new Vector3(0.85f, 0f, -1.22f), yawDeg: 0f);
                    AddChairYaw(wood, m.MahoganyDark, m.CurtainGreen, gTable + new Vector3(-0.85f, 0f, 1.22f), yawDeg: 180f);
                    AddChairYaw(wood, m.MahoganyDark, m.CurtainGreen, gTable + new Vector3(0.85f, 0f, 1.22f), yawDeg: 180f);

                    // Tall mahogany Linen Armoire cabinet against the West wall (between Door #20 and North wall!).
                    Vector3 arm = new Vector3(cx + 25.55f, y2, cz + 28.16f);
                    wood.AddBox(arm + Vector3.up * 1.32f, new Vector3(0.98f, 2.64f, 3.60f));
                    m.MahoganyDark.AddBox(arm + Vector3.up * 2.68f, new Vector3(1.12f, 0.12f, 3.76f));
                    m.Brass.AddBox(arm + new Vector3(0.50f, 1.24f, -0.22f), new Vector3(0.04f, 0.22f, 0.05f));
                    m.Brass.AddBox(arm + new Vector3(0.50f, 1.24f, 0.22f), new Vector3(0.04f, 0.22f, 0.05f));

                    // Glazed Porcelain China & Tea-Service Display Hutch along the North wall!
                    Vector3 hutch = new Vector3(cx + 32.00f, y2, cz + 38.10f);
                    wood.AddBox(hutch + Vector3.up * 0.48f, new Vector3(3.40f, 0.96f, 0.98f));
                    m.Marble.AddBox(hutch + Vector3.up * 1.00f, new Vector3(3.56f, 0.08f, 1.08f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.CreamFabric, m.Brass, m.CreamFabric, m.Brass, new Vector3(cx + 32.00f, y2 + 1.04f, cz + 38.52f), Vector3.back, 3.10f, 1.72f);

                    // Neat maid sitting bench & brass tea trolley along the South wall!
                    wood.AddBox(new Vector3(cx + 32.00f, y2 + 0.44f, cz + 18.10f), new Vector3(2.80f, 0.10f, 0.72f));
                    m.CurtainGreen.AddBox(new Vector3(cx + 32.00f, y2 + 0.52f, cz + 18.10f), new Vector3(2.68f, 0.08f, 0.64f));
                    for (int bs = -1; bs <= 1; bs += 2)
                        m.MahoganyDark.AddBox(new Vector3(cx + 32.00f + bs * 1.22f, y2 + 0.22f, cz + 18.10f), new Vector3(0.12f, 0.44f, 0.62f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 29.70f, y2, cz + 18.20f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 34.40f, y2, cz + 38.00f));
                    AddBookshelfUnit(wood, m.MahoganyDark, m.CreamFabric, m.BooksGreen, m.Brass, m.Brass, new Vector3(cx + 39.00f, y2, cz + 22.00f), Vector3.left, 4.40f, 2.85f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.CreamFabric, m.BooksBlue, m.Brass, m.Brass, new Vector3(cx + 39.00f, y2, cz + 34.20f), Vector3.left, 4.40f, 2.85f);
                    AddGrandfatherClock(wood, m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx + 26.20f, y2, cz + 38.30f));
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + 25.00f, y2 + 2.00f, cz + 34.20f), Vector3.right, 2.00f, 1.25f);
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 38.00f, y2, cz + 18.20f));
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 38.00f, y2, cz + 38.00f));

                    // NE Outer: SHIKI'S BEDROOM — sculpted four-poster bed with finials & corner canopy drapes, study desk, wardrobe & lounge!
                    Vector3 bed = new Vector3(cx + 54.40f, y2, cz + 31.04f);
                    m.MahoganyDark.AddBox(bed + Vector3.up * 0.24f, new Vector3(4.30f, 0.48f, 3.60f));
                    m.CreamFabric.AddBox(bed + Vector3.up * 0.56f, new Vector3(4.00f, 0.34f, 3.30f));
                    // Folded royal burgundy comforter + antique gold trim stripe + neat cream pillows!
                    red.AddBox(bed + new Vector3(-0.56f, 0.74f, 0f), new Vector3(2.48f, 0.11f, 3.36f));
                    m.CarpetGold.AddBox(bed + new Vector3(0.64f, 0.76f, 0f), new Vector3(0.14f, 0.10f, 3.38f));
                    m.CreamFabric.AddBox(bed + new Vector3(1.55f, 0.84f, -0.80f), new Vector3(0.62f, 0.24f, 1.10f));
                    m.CreamFabric.AddBox(bed + new Vector3(1.55f, 0.84f, 0.80f), new Vector3(0.62f, 0.24f, 1.10f));
                    m.Terracotta.AddBox(bed + new Vector3(1.18f, 0.82f, 0f), new Vector3(0.38f, 0.20f, 0.72f));
                    // Carved paneled mahogany headboard + crown cornice!
                    m.MahoganyDark.AddBox(bed + new Vector3(2.05f, 1.25f, 0f), new Vector3(0.22f, 2.50f, 3.70f));
                    wood.AddBox(bed + new Vector3(1.92f, 1.48f, 0f), new Vector3(0.06f, 1.30f, 3.10f));
                    m.Brass.AddBox(bed + new Vector3(2.05f, 2.54f, 0f), new Vector3(0.28f, 0.08f, 3.80f));
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 post = bed + new Vector3(sx * 2.02f, 0f, sz * 1.72f);
                            wood.AddVerticalCylinder(post, 0.085f, 2.68f, 8);
                            AddGlobe(m.Brass, post + Vector3.up * 2.78f, 0.11f);
                            // Draped emerald-and-gold corner canopy tie-backs framing all 4 bedposts!
                            m.CurtainGreen.AddBox(post + new Vector3(-sx * 0.12f, 1.50f, -sz * 0.10f), new Vector3(0.22f, 2.10f, 0.22f));
                            m.Brass.AddBox(post + new Vector3(-sx * 0.12f, 1.18f, -sz * 0.10f), new Vector3(0.26f, 0.055f, 0.26f));
                        }
                    m.MahoganyDark.AddBox(bed + new Vector3(0f, 2.65f, -1.72f), new Vector3(4.15f, 0.12f, 0.12f));
                    m.MahoganyDark.AddBox(bed + new Vector3(0f, 2.65f, 1.72f), new Vector3(4.15f, 0.12f, 0.12f));
                    m.MahoganyDark.AddBox(bed + new Vector3(-2.02f, 2.65f, 0f), new Vector3(0.12f, 0.12f, 3.55f));
                    m.MahoganyDark.AddBox(bed + new Vector3(2.02f, 2.65f, 0f), new Vector3(0.12f, 0.12f, 3.55f));
                    // Valance border crowning the four-poster canopy frame!
                    m.CurtainGreen.AddBox(bed + new Vector3(0f, 2.56f, -1.72f), new Vector3(4.06f, 0.16f, 0.06f));
                    m.CurtainGreen.AddBox(bed + new Vector3(0f, 2.56f, 1.72f), new Vector3(4.06f, 0.16f, 0.06f));
                    m.CurtainGreen.AddBox(bed + new Vector3(-2.02f, 2.56f, 0f), new Vector3(0.06f, 0.16f, 3.44f));
                    // Twin mahogany bedside nightstands with glowing table lamps & brass bedside alarm clock!
                    for (int ns = -1; ns <= 1; ns += 2)
                    {
                        Vector3 nt = bed + new Vector3(1.55f, 0f, ns * 2.55f);
                        wood.AddBox(nt + Vector3.up * 0.34f, new Vector3(0.88f, 0.68f, 0.88f));
                        m.MahoganyDark.AddBox(nt + Vector3.up * 0.70f, new Vector3(0.96f, 0.06f, 0.96f));
                        m.Brass.AddTaperedCylinder(nt + Vector3.up * 0.73f, 0.10f, 0.04f, 0.28f, 8);
                        m.CreamFabric.AddTaperedCylinder(nt + Vector3.up * 0.96f, 0.20f, 0.12f, 0.26f, 10);
                        AddGlobe(m.BulbGlow, nt + Vector3.up * 1.04f, 0.08f);
                        if (ns < 0)
                            AddGlobe(m.Brass, nt + new Vector3(-0.24f, 0.80f, 0.20f), 0.075f); // Shiki's bedside alarm clock!
                    }
                    // Shiki's student writing desk & study chair by the North window + stacked schoolbooks, open notebook & desk lamp!
                    Vector3 sDesk = new Vector3(cx + 47.40f, y2, cz + 38.05f);
                    wood.AddBox(sDesk + Vector3.up * 0.42f, new Vector3(3.00f, 0.84f, 1.24f));
                    m.MahoganyDark.AddBox(sDesk + Vector3.up * 0.86f, new Vector3(3.16f, 0.07f, 1.36f));
                    m.CreamFabric.AddBox(sDesk + new Vector3(0.05f, 0.905f, -0.05f), new Vector3(0.54f, 0.018f, 0.38f), yawDeg: 6f);
                    m.BooksBlue.AddBox(sDesk + new Vector3(-0.95f, 0.95f, 0.15f), new Vector3(0.40f, 0.12f, 0.32f));
                    m.BooksRed.AddBox(sDesk + new Vector3(-0.90f, 1.05f, 0.12f), new Vector3(0.36f, 0.10f, 0.28f));
                    AddBankerDeskLamp(m.Brass, m.CurtainGreen, m.BulbGlow, sDesk + new Vector3(1.05f, 0.90f, 0.20f));
                    AddChairYaw(wood, m.MahoganyDark, red, sDesk + new Vector3(0f, 0f, -1.05f), yawDeg: 0f);
                    // Tall mahogany wardrobe cabinet against the East wall south of Shiki's bed!
                    wood.AddBox(new Vector3(cx + 56.25f, y2 + 1.35f, cz + 23.20f), new Vector3(1.10f, 2.70f, 3.20f));
                    m.MahoganyDark.AddBox(new Vector3(cx + 56.25f, y2 + 2.76f, cz + 23.20f), new Vector3(1.24f, 0.14f, 3.36f));
                    m.Brass.AddBox(new Vector3(cx + 55.68f, y2 + 1.26f, cz + 23.02f), new Vector3(0.05f, 0.20f, 0.05f));
                    m.Brass.AddBox(new Vector3(cx + 55.68f, y2 + 1.26f, cz + 23.38f), new Vector3(0.05f, 0.20f, 0.05f));
                    // Cozy student reading table & velvet armchair cluster in center-west of Shiki's Bedroom (clear of landmark (+46, +23)!)
                    Vector3 rTab = new Vector3(cx + 46.72f, y2, cz + 30.72f);
                    AddCoffeeTable(wood, m.MahoganyDark, m.CreamFabric, m.Brass, rTab, 1.75f, 1.75f, 0.56f, addTeaSet: true);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, rTab + new Vector3(-1.85f, 0f, 0f), yawDeg: 90f, width: 1.40f);
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, rTab + new Vector3(0f, 0f, 1.90f), yawDeg: 180f, width: 2.20f);
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, rTab + new Vector3(-1.60f, 0f, 1.60f));
                    AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 45.40f, y2, cz + 38.05f));
                    AddParlorSofa(wood, m.CreamFabric, m.Terracotta, new Vector3(cx + 48.00f, y2, cz + 18.20f), yawDeg: 0f, width: 3.40f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.72f, y2, cz + 22.00f), Vector3.right, 4.40f, 2.85f);
                    AddBookshelfUnit(wood, m.MahoganyDark, m.BooksRed, m.BooksBlue, m.BooksGreen, m.Brass, new Vector3(cx + 39.72f, y2, cz + 34.20f), Vector3.right, 4.40f, 2.85f);
                    AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 55.80f, y2, cz + 18.20f));
                }

                // Lighting for Upper Suites & Wing Stairwell Hallways.
                lights.Add(new MansionLightSpec
                {
                    Name = side < 0 ? "m_mansion_light_suite_nw_in" : "m_mansion_light_suite_ne_in",
                    Pos = new Vector3(cx + side * 32.00f, y2 + 3.40f, cz + 28.16f),
                    Color = new Color(1.00f, 0.90f, 0.72f),
                    Range = 20.0f,
                    Intensity = 14.0f,
                });
                lights.Add(new MansionLightSpec
                {
                    Name = side < 0 ? "m_mansion_light_suite_nw_out" : "m_mansion_light_suite_ne_out",
                    Pos = new Vector3(cx + side * 48.20f, y2 + 3.40f, cz + 28.16f),
                    Color = new Color(1.00f, 0.90f, 0.72f),
                    Range = 20.0f,
                    Intensity = 14.0f,
                });
                lights.Add(new MansionLightSpec
                {
                    Name = side < 0 ? "m_mansion_light_hall_nw" : "m_mansion_light_hall_ne",
                    Pos = new Vector3(cx + side * 38.00f, y0 + 4.40f, cz + 12.80f),
                    Color = new Color(1.00f, 0.89f, 0.70f),
                    Range = 22.0f,
                    Intensity = 13.5f,
                });
            }
        }
    }
}
