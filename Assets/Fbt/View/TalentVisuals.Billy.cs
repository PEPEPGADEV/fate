using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float BillyAspect = 1.62f;
        const float BillyCenterY = 0.500f;

        // Left revolver cylinder geometry (isotropic vertical units; X divided by BillyAspect for true circles).
        static readonly Vector2 BillyDrumCenter = new Vector2(0.275f, 0.500f);
        const float BillyDrumOuterR = 0.365f;
        const float BillyDrumBevelR = 0.342f;
        const float BillyDrumChamberRingR = 0.232f;
        const float BillyDrumChamberR = 0.092f;
        const float BillyDrumCaseHeadR = 0.077f;
        const float BillyDrumStampR = 0.054f;
        const float BillyDrumPrimerR = 0.030f;
        const float BillyDrumHubR = 0.102f;
        const float BillyDrumPinR = 0.042f;

        // Right 8 upright cartridges geometry (2 rows x 4 columns).
        static readonly float[] BillyBulletColsX = { 0.600f, 0.704f, 0.808f, 0.912f };
        static readonly float[] BillyBulletRowsMidY = { 0.304f, 0.696f };

        // Chamber definitions ordered by node index 8..13:
        // 8 (10 o'clock), 9 (8 o'clock), 10 (2 o'clock), 11 (4 o'clock) = Yellow;
        // 12 (12 o'clock), 13 (6 o'clock) = Red.
        static readonly float[] BillyChamberAnglesDeg = { -150f, 150f, -30f, 30f, -90f, 90f };
        static readonly int[] BillyChamberNodeIndices = { 8, 9, 10, 11, 12, 13 };
        static readonly float[] BillyFluteAnglesDeg = { -60f, 0f, 60f, 120f, 180f, -120f };

        // Precomputed static revolver cylinder geometry.
        static readonly Vector2[] BillyDrumOuterPoly = BuildBillyDrumOuterPoly(144);
        static readonly Vector2[] BillyDrumBevelPoly = BuildBillyIsoCircle(BillyDrumCenter, BillyDrumBevelR, 96);
        static readonly Vector2[] BillyDrumBoltRingPoly = BuildBillyIsoCircle(BillyDrumCenter, BillyDrumChamberRingR, 72);
        static readonly Vector2[] BillyDrumHubPoly = BuildBillyIsoCircle(BillyDrumCenter, BillyDrumHubR, 48);
        static readonly Vector2[] BillyDrumStarPoly = BuildBillyExtractorStar(BillyDrumCenter, 0.056f, 0.094f);
        static readonly Vector2[] BillyDrumPinCollarPoly = BuildBillyIsoCircle(BillyDrumCenter, BillyDrumPinR, 32);
        static readonly Vector2[] BillyDrumPinBrassPoly = BuildBillyIsoCircle(BillyDrumCenter, 0.030f, 28);
        static readonly Vector2[] BillyDrumPinCorePoly = BuildBillyIsoCircle(BillyDrumCenter, 0.013f, 20);
        static readonly Vector2[] BillyDrumTopSheenArc = BuildBillyIsoArc(BillyDrumCenter, BillyDrumOuterR - 0.013f, -148f, -104f, 16);
        static readonly Vector2[] BillyDrumTopNotch =
        {
            new Vector2(BillyDrumCenter.x - 0.0115f, BillyDrumCenter.y - BillyDrumOuterR - 0.028f),
            new Vector2(BillyDrumCenter.x + 0.0115f, BillyDrumCenter.y - BillyDrumOuterR - 0.028f),
            new Vector2(BillyDrumCenter.x, BillyDrumCenter.y - BillyDrumOuterR - 0.002f),
        };
        static readonly Vector2[][] BillyDrumFlutePolys = BuildBillyFlutePolys();
        static readonly Vector2[] BillyChamberCenters = BuildBillyChamberCenters();
        static readonly Vector2[][] BillyChamberBorePolys = BuildBillyChamberRings(BillyDrumChamberR, 36);
        static readonly Vector2[][] BillyChamberCasePolys = BuildBillyChamberRings(BillyDrumCaseHeadR, 36);
        static readonly Vector2[][] BillyChamberStampPolys = BuildBillyChamberRings(BillyDrumStampR, 28);
        static readonly Vector2[][] BillyChamberPrimerPolys = BuildBillyChamberRings(BillyDrumPrimerR, 24);
        static readonly Vector2[][] BillyChamberSheenArcs = BuildBillyChamberSheens();

        // Precomputed static cartridge rack rails & 8 upright bullet geometries (nodes 0..7).
        static readonly Vector2[][] BillyRackBars = BuildBillyRackBars();
        static readonly Vector2[][] BillyBulletFullPolys = BuildBillyBullets(BulletPartKind.Full);
        static readonly Vector2[][] BillyBulletNosePolys = BuildBillyBullets(BulletPartKind.Nose);
        static readonly Vector2[][] BillyBulletCasingPolys = BuildBillyBullets(BulletPartKind.Casing);
        static readonly Vector2[][] BillyBulletGroovePolys = BuildBillyBullets(BulletPartKind.Groove);
        static readonly Vector2[][] BillyBulletRimPolys = BuildBillyBullets(BulletPartKind.Rim);
        static readonly Vector2[][] BillyBulletSheenPolys = BuildBillyBullets(BulletPartKind.Sheen);
        static readonly Vector2[][] BillyBulletShadowPolys = BuildBillyBullets(BulletPartKind.Shadow);
        static readonly Vector2[][] BillyBulletNoseSheenPolys = BuildBillyBullets(BulletPartKind.NoseSheen);

        // Palette: blued Western gunmetal steel, burnished brass Yellow chambers, scarlet Red chambers, gleaming silver-white cartridges.
        static readonly Color BillyDrumAuraSteel = new Color(0.60f, 0.70f, 0.86f, 1.00f);
        static readonly Color BillyRackAuraCool = new Color(0.76f, 0.85f, 0.98f, 1.00f);
        static readonly Color BillyDrumSteelBody = new Color(0.145f, 0.175f, 0.225f, 1.00f);
        static readonly Color BillyDrumSteelFace = new Color(0.185f, 0.220f, 0.280f, 1.00f);
        static readonly Color BillyDrumFluteDark = new Color(0.068f, 0.082f, 0.112f, 1.00f);
        static readonly Color BillyDrumRimStroke = new Color(0.58f, 0.65f, 0.76f, 0.72f);
        static readonly Color BillyDrumStarFill = new Color(0.24f, 0.28f, 0.36f, 1.00f);
        static readonly Color BillyDrumStarRim = new Color(0.68f, 0.74f, 0.84f, 0.78f);
        static readonly Color BillyDrumPinBrass = new Color(0.76f, 0.58f, 0.24f, 1.00f);
        static readonly Color BillyBoreDark = new Color(0.045f, 0.055f, 0.082f, 1.00f);

        static readonly Color BillyRackFill = new Color(0.085f, 0.102f, 0.142f, 0.94f);
        static readonly Color BillyRackRim = new Color(0.32f, 0.38f, 0.48f, 0.62f);

        static readonly Color BillyGlowWhite = HudTheme.Hex(0xDCE8FA);
        static readonly Color BillyGlowYellow = HudTheme.Hex(0xF5C244);
        static readonly Color BillyGlowRed = HudTheme.Hex(0xEE3844);
        static readonly Color BillyRejectFill = new Color(0.92f, 0.22f, 0.24f, 1.00f);

        enum BulletPartKind { Full, Nose, Casing, Groove, Rim, Sheen, Shadow, NoseSheen }

        static EmblemSpace BillySpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.90f, (stageW * 0.92f) / BillyAspect);
            return new EmblemSpace(stageW, stageH, unit * BillyAspect, unit, BillyCenterY, 405f);
        }

        static int HitTestBillyEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = BillySpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.02f || p.x > 0.98f || p.y < 0.04f || p.y > 0.96f) return -1;

            // 1. Revolver cylinder chambers (4 Yellow + 2 Red) with isotropic circular hit radius.
            float chamberHitR = BillyDrumChamberR + 0.014f;
            float chamberHitR2 = chamberHitR * chamberHitR;
            for (int c = 0; c < BillyChamberCenters.Length; c++)
            {
                var cc = BillyChamberCenters[c];
                float dx = (p.x - cc.x) * BillyAspect;
                float dy = p.y - cc.y;
                if (dx * dx + dy * dy <= chamberHitR2)
                    return BillyChamberNodeIndices[c];
            }

            // 2. Eight upright White cartridges on the right (exact silhouette + subtle edge margin).
            for (int b = 0; b < BillyBulletFullPolys.Length; b++)
            {
                if (PointInPolygon(p, BillyBulletFullPolys[b], false))
                    return b;
            }
            for (int b = 0; b < BillyBulletFullPolys.Length; b++)
            {
                if (PointInPolygonOrNear(p, BillyBulletFullPolys[b], false, 0.010f, BillyAspect))
                    return b;
            }

            // 3. Fallback to marker pins so clicking near any diamond always registers.
            return HitTestNearestAnchor(p, TalentCatalog.BillyTree, 0.024f, BillyAspect);
        }

        static void DrawBillyEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = BillySpace(rect.width, rect.height);
            float scale = space.ScaleNorm;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.Billy, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Soft blued-steel outer aura behind revolver cylinder & cool silver aura behind cartridge rack.
            DrawEmblemPolygonGlow(p, space, BillyDrumOuterPoly, false, 0.82f, BillyDrumAuraSteel);
            for (int r = 0; r < BillyRackBars.Length; r++)
                DrawEmblemPolygonGlow(p, space, BillyRackBars[r], false, 0.55f, BillyRackAuraCool);

            // 2. Revolver cylinder machined body, 6 recessed flutes, bolt circle, top sight notch, and center extractor star.
            DrawBillyDrumBody(p, space, scale);

            // 3. Six cylinder chambers (4 Yellow at 10/8/2/4 o'clock, 2 Red at 12/6 o'clock): base pass then focus pass.
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int c = 0; c < BillyChamberNodeIndices.Length; c++)
                {
                    int nodeIdx = BillyChamberNodeIndices[c];
                    var s = states[nodeIdx];
                    bool isFocus = s.Hovered || s.Rejected;
                    if (isFocus != focusPass) continue;
                    DrawBillyChamber(p, space, c, isRed: nodeIdx >= 12, scale, s);
                }
            }

            // 4. Right side cartridge rack rails & 8 upright White bullets (base pass then focus pass).
            DrawBillyRackBacking(p, space, scale);
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int b = 0; b < 8; b++)
                {
                    var s = states[b];
                    bool isFocus = s.Hovered || s.Rejected;
                    if (isFocus != focusPass) continue;
                    DrawBillyBullet(p, space, b, scale, s);
                }
            }

            // 5. Concentric diamond gem markers.
            if (tree != null && tree.Count > 0)
                DrawEmblemGemMarkers(p, space, Loadouts.Billy, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.88f);
        }

        static void DrawBillyDrumBody(Painter2D p, in EmblemSpace space, float scale)
        {
            FillEmblemPolygon(p, space, BillyDrumOuterPoly, false, BillyDrumSteelBody);
            FillEmblemPolygon(p, space, BillyDrumBevelPoly, false, BillyDrumSteelFace);
            StrokeEmblemPolygon(p, space, BillyDrumBevelPoly, false, new Color(0.42f, 0.48f, 0.58f, 0.36f), 1.2f * scale);
            StrokeEmblemPolygon(p, space, BillyDrumBoltRingPoly, false, new Color(0.56f, 0.62f, 0.72f, 0.16f), 1.1f * scale);

            for (int f = 0; f < BillyDrumFlutePolys.Length; f++)
            {
                FillEmblemPolygon(p, space, BillyDrumFlutePolys[f], false, BillyDrumFluteDark);
                StrokeEmblemPolygon(p, space, BillyDrumFlutePolys[f], false, new Color(0.44f, 0.50f, 0.60f, 0.34f), 0.9f * scale);
            }

            StrokeEmblemPath(p, space, BillyDrumTopSheenArc, false, new Color(0.84f, 0.90f, 0.98f, 0.34f), 2.4f * scale);
            StrokeEmblemPolygon(p, space, BillyDrumOuterPoly, false, BillyDrumRimStroke, 1.85f * scale);

            // Top firing-chamber alignment index notch.
            FillEmblemPolygon(p, space, BillyDrumTopNotch, false, new Color(0.92f, 0.68f, 0.28f, 0.92f));
            StrokeEmblemPolygon(p, space, BillyDrumTopNotch, false, new Color(1.00f, 0.90f, 0.64f, 0.85f), 0.9f * scale);

            // Center 6-point extractor star & brass spindle pin.
            FillEmblemPolygon(p, space, BillyDrumHubPoly, false, BillyDrumFluteDark);
            StrokeEmblemPolygon(p, space, BillyDrumHubPoly, false, new Color(0.48f, 0.54f, 0.64f, 0.48f), 1.1f * scale);
            FillEmblemPolygon(p, space, BillyDrumStarPoly, false, BillyDrumStarFill);
            StrokeEmblemPolygon(p, space, BillyDrumStarPoly, false, BillyDrumStarRim, 1.15f * scale);
            FillEmblemPolygon(p, space, BillyDrumPinCollarPoly, false, BillyBoreDark);
            FillEmblemPolygon(p, space, BillyDrumPinBrassPoly, false, BillyDrumPinBrass);
            StrokeEmblemPolygon(p, space, BillyDrumPinBrassPoly, false, new Color(1.00f, 0.88f, 0.58f, 0.72f), 1.0f * scale);
            FillEmblemPolygon(p, space, BillyDrumPinCorePoly, false, BillyBoreDark);
        }

        static void DrawBillyChamber(Painter2D p, in EmblemSpace space, int c, bool isRed, float scale, EmblemPartState s)
        {
            if (s.Rejected || s.Unlocked || s.Hovered)
            {
                if (!s.Excluded || s.Hovered || s.Rejected)
                {
                    Color glowCol = s.Rejected || isRed ? BillyGlowRed : BillyGlowYellow;
                    float boost = s.Rejected ? 1.85f : s.Excluded ? 0.35f : s.Hovered ? 1.85f : 1.55f;
                    DrawEmblemPolygonGlow(p, space, BillyChamberBorePolys[c], false, boost, glowCol);
                }
            }

            // Recessed dark steel chamber wall.
            FillEmblemPolygon(p, space, BillyChamberBorePolys[c], false, BillyBoreDark);

            Color caseFill, primerFill, stampCol, boreRim, sheenCol;
            if (s.Rejected)
            {
                caseFill = BillyRejectFill;
                primerFill = new Color(1.00f, 0.64f, 0.60f, 1.00f);
                stampCol = new Color(0.54f, 0.08f, 0.10f, 0.85f);
                boreRim = new Color(1.00f, 0.58f, 0.56f, 1.00f);
                sheenCol = new Color(1.00f, 0.84f, 0.80f, 0.65f);
            }
            else if (s.Excluded)
            {
                // Spent / locked-out Red chamber: dark empty gunmetal casing with muted strike dent.
                caseFill = s.Hovered ? new Color(0.22f, 0.16f, 0.18f, 1.00f) : new Color(0.13f, 0.10f, 0.12f, 1.00f);
                primerFill = new Color(0.08f, 0.06f, 0.08f, 1.00f);
                stampCol = new Color(0.28f, 0.18f, 0.20f, 0.55f);
                boreRim = s.Hovered ? new Color(0.64f, 0.36f, 0.38f, 0.78f) : new Color(0.38f, 0.22f, 0.24f, 0.58f);
                sheenCol = new Color(0.45f, 0.36f, 0.38f, 0.24f);
            }
            else if (isRed)
            {
                caseFill = s.Unlocked ? new Color(0.88f, 0.17f, 0.22f, 1.00f)
                    : s.Hovered ? new Color(0.95f, 0.34f, 0.36f, 1.00f)
                    : s.Available ? new Color(0.64f, 0.15f, 0.20f, 1.00f)
                    : new Color(0.49f, 0.13f, 0.17f, 1.00f);
                primerFill = s.Unlocked ? new Color(1.00f, 0.72f, 0.56f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.62f, 0.58f, 1.00f)
                    : new Color(0.76f, 0.26f, 0.28f, 1.00f);
                stampCol = s.Unlocked ? new Color(0.48f, 0.06f, 0.09f, 0.82f) : new Color(0.24f, 0.05f, 0.07f, 0.85f);
                boreRim = s.Hovered ? new Color(1.00f, 0.84f, 0.82f, 1.00f)
                    : s.Unlocked ? new Color(1.00f, 0.54f, 0.52f, 0.96f)
                    : s.Available ? new Color(0.92f, 0.34f, 0.38f, 0.92f)
                    : new Color(0.80f, 0.26f, 0.30f, 0.82f);
                sheenCol = s.Unlocked ? new Color(1.00f, 0.82f, 0.78f, 0.72f) : new Color(1.00f, 0.64f, 0.62f, 0.42f);
            }
            else
            {
                caseFill = s.Unlocked ? new Color(0.95f, 0.76f, 0.24f, 1.00f)
                    : s.Hovered ? new Color(0.99f, 0.86f, 0.44f, 1.00f)
                    : s.Available ? new Color(0.74f, 0.56f, 0.18f, 1.00f)
                    : new Color(0.58f, 0.44f, 0.15f, 1.00f);
                primerFill = s.Unlocked ? new Color(1.00f, 0.94f, 0.70f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.94f, 0.68f, 1.00f)
                    : new Color(0.84f, 0.68f, 0.28f, 1.00f);
                stampCol = s.Unlocked ? new Color(0.52f, 0.34f, 0.06f, 0.78f) : new Color(0.26f, 0.17f, 0.04f, 0.84f);
                boreRim = s.Hovered ? new Color(1.00f, 0.97f, 0.80f, 1.00f)
                    : s.Unlocked ? new Color(1.00f, 0.90f, 0.52f, 0.96f)
                    : s.Available ? new Color(0.96f, 0.78f, 0.34f, 0.92f)
                    : new Color(0.84f, 0.66f, 0.26f, 0.82f);
                sheenCol = s.Unlocked ? new Color(1.00f, 0.97f, 0.80f, 0.74f) : new Color(1.00f, 0.90f, 0.58f, 0.44f);
            }

            FillEmblemPolygon(p, space, BillyChamberCasePolys[c], false, caseFill);
            StrokeEmblemPath(p, space, BillyChamberSheenArcs[c], false, sheenCol, 2.2f * scale);
            StrokeEmblemPolygon(p, space, BillyChamberStampPolys[c], false, stampCol, 1.25f * scale);
            FillEmblemPolygon(p, space, BillyChamberPrimerPolys[c], false, primerFill);
            StrokeEmblemPolygon(p, space, BillyChamberPrimerPolys[c], false, stampCol, 1.05f * scale);

            float rimWidth = (s.Hovered || s.Rejected ? 2.5f : s.Unlocked ? 2.1f : 1.55f) * scale;
            StrokeEmblemPolygon(p, space, BillyChamberBorePolys[c], false, boreRim, rimWidth);
        }

        static void DrawBillyRackBacking(Painter2D p, in EmblemSpace space, float scale)
        {
            var grooveCol = new Color(0.035f, 0.045f, 0.068f, 0.78f);
            for (int r = 0; r < BillyRackBars.Length; r++)
            {
                FillEmblemPolygon(p, space, BillyRackBars[r], false, BillyRackFill);
                float midY = BillyBulletRowsMidY[r] + 0.098f;
                StrokeBillySeg(p, space, 0.574f, midY, 0.938f, midY, grooveCol, 1.6f * scale);
                StrokeEmblemPolygon(p, space, BillyRackBars[r], false, BillyRackRim, 1.2f * scale);

                // Subtle brass corner rivets anchoring each bandolier rack bar.
                DrawBillyRivet(p, space, 0.562f, midY, scale);
                DrawBillyRivet(p, space, 0.950f, midY, scale);
            }
        }

        static void DrawBillyRivet(Painter2D p, in EmblemSpace space, float lx, float ly, float scale)
        {
            var pt = space.Map(lx, ly);
            float r = 2.6f * scale;
            p.fillColor = new Color(0.68f, 0.56f, 0.30f, 0.84f);
            p.BeginPath();
            p.Arc(pt, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }

        static void DrawBillyBullet(Painter2D p, in EmblemSpace space, int b, float scale, EmblemPartState s)
        {
            if (s.Rejected || s.Unlocked || s.Hovered)
            {
                Color glowCol = s.Rejected ? BillyGlowRed : BillyGlowWhite;
                float boost = s.Rejected ? 1.80f : s.Hovered ? 1.45f : 1.05f;
                DrawEmblemPolygonGlow(p, space, BillyBulletFullPolys[b], false, boost, glowCol);
            }

            Color casingFill, noseFill, rimBaseFill, grooveFill, sheenCol, shadowCol, outlineCol;
            if (s.Rejected)
            {
                casingFill = BillyRejectFill;
                noseFill = new Color(1.00f, 0.48f, 0.46f, 1.00f);
                rimBaseFill = new Color(0.76f, 0.16f, 0.18f, 1.00f);
                grooveFill = new Color(0.46f, 0.08f, 0.10f, 1.00f);
                sheenCol = new Color(1.00f, 0.80f, 0.78f, 0.55f);
                shadowCol = new Color(0.56f, 0.10f, 0.12f, 0.48f);
                outlineCol = new Color(1.00f, 0.62f, 0.60f, 1.00f);
            }
            else if (s.Unlocked)
            {
                casingFill = new Color(0.88f, 0.92f, 0.98f, 1.00f);
                noseFill = new Color(0.97f, 0.99f, 1.00f, 1.00f);
                rimBaseFill = new Color(0.80f, 0.86f, 0.95f, 1.00f);
                grooveFill = new Color(0.36f, 0.43f, 0.56f, 1.00f);
                sheenCol = new Color(1.00f, 1.00f, 1.00f, 0.78f);
                shadowCol = new Color(0.54f, 0.62f, 0.76f, 0.46f);
                outlineCol = s.Hovered ? new Color(1.00f, 1.00f, 1.00f, 1.00f) : new Color(0.90f, 0.95f, 1.00f, 0.96f);
            }
            else if (s.Hovered)
            {
                casingFill = new Color(0.84f, 0.89f, 0.96f, 1.00f);
                noseFill = new Color(0.96f, 0.98f, 1.00f, 1.00f);
                rimBaseFill = new Color(0.76f, 0.82f, 0.92f, 1.00f);
                grooveFill = new Color(0.30f, 0.36f, 0.48f, 1.00f);
                sheenCol = new Color(1.00f, 1.00f, 1.00f, 0.70f);
                shadowCol = new Color(0.46f, 0.54f, 0.68f, 0.44f);
                outlineCol = new Color(1.00f, 1.00f, 1.00f, 1.00f);
            }
            else if (s.Available)
            {
                casingFill = new Color(0.69f, 0.74f, 0.83f, 1.00f);
                noseFill = new Color(0.84f, 0.89f, 0.96f, 1.00f);
                rimBaseFill = new Color(0.60f, 0.66f, 0.76f, 1.00f);
                grooveFill = new Color(0.22f, 0.26f, 0.35f, 1.00f);
                sheenCol = new Color(0.96f, 0.98f, 1.00f, 0.50f);
                shadowCol = new Color(0.32f, 0.38f, 0.49f, 0.45f);
                outlineCol = new Color(0.90f, 0.94f, 1.00f, 0.86f);
            }
            else
            {
                casingFill = new Color(0.58f, 0.63f, 0.72f, 1.00f);
                noseFill = new Color(0.74f, 0.79f, 0.88f, 1.00f);
                rimBaseFill = new Color(0.50f, 0.56f, 0.65f, 1.00f);
                grooveFill = new Color(0.18f, 0.22f, 0.30f, 1.00f);
                sheenCol = new Color(0.92f, 0.95f, 1.00f, 0.40f);
                shadowCol = new Color(0.26f, 0.31f, 0.41f, 0.46f);
                outlineCol = new Color(0.82f, 0.87f, 0.95f, 0.70f);
            }

            // Layered metallic cartridge rendering: ogive bullet head, straight casing, groove, flared rim, and 3D cylindrical sheen/shadow.
            FillEmblemPolygon(p, space, BillyBulletNosePolys[b], false, noseFill);
            FillEmblemPolygon(p, space, BillyBulletNoseSheenPolys[b], false, sheenCol);
            FillEmblemPolygon(p, space, BillyBulletCasingPolys[b], false, casingFill);
            FillEmblemPolygon(p, space, BillyBulletSheenPolys[b], false, sheenCol);
            FillEmblemPolygon(p, space, BillyBulletShadowPolys[b], false, shadowCol);
            FillEmblemPolygon(p, space, BillyBulletGroovePolys[b], false, grooveFill);
            FillEmblemPolygon(p, space, BillyBulletRimPolys[b], false, rimBaseFill);

            // Crisp case-mouth crimp line, cannelure crease, and subtle base-rim specular bevel.
            float cx = BillyBulletColsX[b & 3];
            float cy = BillyBulletRowsMidY[b >> 2];
            float casingHalfX = 0.044f / BillyAspect;
            float noseHalfX = 0.041f / BillyAspect;
            float rimHalfX = 0.049f / BillyAspect;
            Color crimpCol = new Color(0.16f, 0.20f, 0.28f, 0.78f);
            StrokeBillySeg(p, space, cx - casingHalfX, cy - 0.044f, cx + casingHalfX, cy - 0.044f, crimpCol, 1.45f * scale);
            StrokeBillySeg(p, space, cx - noseHalfX * 0.98f, cy - 0.064f, cx + noseHalfX * 0.98f, cy - 0.064f, new Color(0.22f, 0.27f, 0.36f, 0.52f), 1.05f * scale);
            StrokeBillySeg(p, space, cx - rimHalfX, cy + 0.141f, cx + rimHalfX * 0.35f, cy + 0.141f, new Color(1.00f, 1.00f, 1.00f, s.Unlocked || s.Hovered ? 0.65f : 0.36f), 1.05f * scale);

            float rw = (s.Hovered || s.Rejected ? 2.2f : s.Unlocked ? 1.75f : 1.25f) * scale;
            StrokeEmblemPolygon(p, space, BillyBulletFullPolys[b], false, outlineCol, rw);
        }

        static void StrokeBillySeg(Painter2D p, in EmblemSpace space, float ax, float ay, float bx, float by, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(space.Map(ax, ay));
            p.LineTo(space.Map(bx, by));
            p.Stroke();
        }

        // --- Static geometry builders ---

        static Vector2 BillyIsoPoint(Vector2 center, float radiusIso, float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector2(
                center.x + (radiusIso / BillyAspect) * Mathf.Cos(rad),
                center.y + radiusIso * Mathf.Sin(rad));
        }

        static Vector2[] BuildBillyIsoCircle(Vector2 center, float radiusIso, int segments)
        {
            var pts = new Vector2[segments];
            for (int i = 0; i < segments; i++)
                pts[i] = BillyIsoPoint(center, radiusIso, i * (360f / segments));
            return pts;
        }

        static Vector2[] BuildBillyIsoArc(Vector2 center, float radiusIso, float startDeg, float endDeg, int steps)
        {
            var pts = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
                pts[i] = BillyIsoPoint(center, radiusIso, Mathf.Lerp(startDeg, endDeg, (float)i / steps));
            return pts;
        }

        static Vector2[] BuildBillyDrumOuterPoly(int segments)
        {
            const float fluteHalfDeg = 14.5f;
            const float fluteDepth = 0.036f;
            var pts = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float deg = i * (360f / segments);
                float minDist = 180f;
                for (int f = 0; f < BillyFluteAnglesDeg.Length; f++)
                {
                    float d = Mathf.Abs(Mathf.DeltaAngle(deg, BillyFluteAnglesDeg[f]));
                    if (d < minDist) minDist = d;
                }
                float r = BillyDrumOuterR;
                if (minDist < fluteHalfDeg)
                {
                    float u = minDist / fluteHalfDeg;
                    r -= fluteDepth * 0.5f * (1f + Mathf.Cos(u * Mathf.PI));
                }
                pts[i] = BillyIsoPoint(BillyDrumCenter, r, deg);
            }
            return pts;
        }

        static Vector2[][] BuildBillyFlutePolys()
        {
            var list = new Vector2[BillyFluteAnglesDeg.Length][];
            for (int f = 0; f < list.Length; f++)
            {
                float a = BillyFluteAnglesDeg[f];
                // Smooth U-shaped machined flute channel milled inward from each outer cylinder scallop.
                list[f] = new[]
                {
                    BillyIsoPoint(BillyDrumCenter, 0.324f, a - 6.8f),
                    BillyIsoPoint(BillyDrumCenter, 0.320f, a),
                    BillyIsoPoint(BillyDrumCenter, 0.324f, a + 6.8f),
                    BillyIsoPoint(BillyDrumCenter, 0.272f, a + 5.2f),
                    BillyIsoPoint(BillyDrumCenter, 0.256f, a + 2.8f),
                    BillyIsoPoint(BillyDrumCenter, 0.250f, a),
                    BillyIsoPoint(BillyDrumCenter, 0.256f, a - 2.8f),
                    BillyIsoPoint(BillyDrumCenter, 0.272f, a - 5.2f),
                };
            }
            return list;
        }

        static Vector2[] BuildBillyExtractorStar(Vector2 center, float innerR, float outerR)
        {
            var pts = new Vector2[12];
            for (int i = 0; i < 6; i++)
            {
                float toothDeg = BillyFluteAnglesDeg[i];
                float valleyDeg = toothDeg + 30f;
                pts[i * 2] = BillyIsoPoint(center, outerR, toothDeg);
                pts[i * 2 + 1] = BillyIsoPoint(center, innerR, valleyDeg);
            }
            return pts;
        }

        static Vector2[] BuildBillyChamberCenters()
        {
            var pts = new Vector2[BillyChamberAnglesDeg.Length];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = BillyIsoPoint(BillyDrumCenter, BillyDrumChamberRingR, BillyChamberAnglesDeg[i]);
            return pts;
        }

        static Vector2[][] BuildBillyChamberRings(float radiusIso, int segments)
        {
            var list = new Vector2[BillyChamberCenters.Length][];
            for (int i = 0; i < list.Length; i++)
                list[i] = BuildBillyIsoCircle(BillyChamberCenters[i], radiusIso, segments);
            return list;
        }

        static Vector2[][] BuildBillyChamberSheens()
        {
            var list = new Vector2[BillyChamberCenters.Length][];
            for (int i = 0; i < list.Length; i++)
                list[i] = BuildBillyIsoArc(BillyChamberCenters[i], BillyDrumCaseHeadR - 0.011f, -155f, -70f, 10);
            return list;
        }

        static Vector2[][] BuildBillyRackBars()
        {
            var bars = new Vector2[BillyBulletRowsMidY.Length][];
            for (int r = 0; r < bars.Length; r++)
            {
                float top = BillyBulletRowsMidY[r] + 0.058f;
                float bot = BillyBulletRowsMidY[r] + 0.138f;
                const float x0 = 0.550f, x1 = 0.962f, cutX = 0.008f, cutY = 0.013f;
                bars[r] = new[]
                {
                    new Vector2(x0 + cutX, top),
                    new Vector2(x1 - cutX, top),
                    new Vector2(x1, top + cutY),
                    new Vector2(x1, bot - cutY),
                    new Vector2(x1 - cutX, bot),
                    new Vector2(x0 + cutX, bot),
                    new Vector2(x0, bot - cutY),
                    new Vector2(x0, top + cutY),
                };
            }
            return bars;
        }

        static Vector2[][] BuildBillyBullets(BulletPartKind kind)
        {
            var list = new Vector2[8][];
            for (int b = 0; b < 8; b++)
            {
                float cx = BillyBulletColsX[b & 3];
                float cy = BillyBulletRowsMidY[b >> 2];
                list[b] = BuildBillyBulletPart(cx, cy, kind);
            }
            return list;
        }

        static Vector2[] BuildBillyBulletPart(float cx, float cy, BulletPartKind kind)
        {
            static Vector2 Pt(float bx, float by, float xIso, float dy) =>
                new Vector2(bx + xIso / BillyAspect, by + dy);

            switch (kind)
            {
                case BulletPartKind.Full:
                {
                    // Symmetric upright .45 revolver cartridge profile: ogive tip -> casing -> extractor groove -> flared rim.
                    var rightProfile = new (float xIso, float dy)[]
                    {
                        (0.000f, -0.158f),
                        (0.012f, -0.151f),
                        (0.024f, -0.136f),
                        (0.033f, -0.114f),
                        (0.039f, -0.088f),
                        (0.041f, -0.064f),
                        (0.041f, -0.044f),
                        (0.044f, -0.044f),
                        (0.044f,  0.118f),
                        (0.037f,  0.121f),
                        (0.037f,  0.135f),
                        (0.052f,  0.138f),
                        (0.052f,  0.155f),
                        (0.048f,  0.158f),
                    };
                    var pts = new Vector2[rightProfile.Length * 2 - 1];
                    int k = 0;
                    for (int i = 0; i < rightProfile.Length; i++)
                        pts[k++] = Pt(cx, cy, rightProfile[i].xIso, rightProfile[i].dy);
                    for (int i = rightProfile.Length - 1; i >= 1; i--)
                        pts[k++] = Pt(cx, cy, -rightProfile[i].xIso, rightProfile[i].dy);
                    return pts;
                }
                case BulletPartKind.Nose:
                {
                    var rightNose = new (float xIso, float dy)[]
                    {
                        (0.000f, -0.158f),
                        (0.012f, -0.151f),
                        (0.024f, -0.136f),
                        (0.033f, -0.114f),
                        (0.039f, -0.088f),
                        (0.041f, -0.064f),
                        (0.041f, -0.044f),
                    };
                    var pts = new Vector2[rightNose.Length * 2 - 1];
                    int k = 0;
                    for (int i = 0; i < rightNose.Length; i++)
                        pts[k++] = Pt(cx, cy, rightNose[i].xIso, rightNose[i].dy);
                    for (int i = rightNose.Length - 1; i >= 1; i--)
                        pts[k++] = Pt(cx, cy, -rightNose[i].xIso, rightNose[i].dy);
                    return pts;
                }
                case BulletPartKind.NoseSheen:
                    return new[]
                    {
                        Pt(cx, cy, -0.004f, -0.148f),
                        Pt(cx, cy, -0.016f, -0.134f),
                        Pt(cx, cy, -0.026f, -0.104f),
                        Pt(cx, cy, -0.028f, -0.048f),
                        Pt(cx, cy, -0.014f, -0.048f),
                        Pt(cx, cy, -0.012f, -0.106f),
                        Pt(cx, cy, -0.004f, -0.136f),
                    };
                case BulletPartKind.Casing:
                    return new[]
                    {
                        Pt(cx, cy, -0.044f, -0.044f),
                        Pt(cx, cy,  0.044f, -0.044f),
                        Pt(cx, cy,  0.044f,  0.118f),
                        Pt(cx, cy, -0.044f,  0.118f),
                    };
                case BulletPartKind.Sheen:
                    return new[]
                    {
                        Pt(cx, cy, -0.030f, -0.041f),
                        Pt(cx, cy, -0.013f, -0.041f),
                        Pt(cx, cy, -0.013f,  0.115f),
                        Pt(cx, cy, -0.030f,  0.115f),
                    };
                case BulletPartKind.Shadow:
                    return new[]
                    {
                        Pt(cx, cy,  0.020f, -0.042f),
                        Pt(cx, cy,  0.043f, -0.042f),
                        Pt(cx, cy,  0.043f,  0.116f),
                        Pt(cx, cy,  0.020f,  0.116f),
                    };
                case BulletPartKind.Groove:
                    return new[]
                    {
                        Pt(cx, cy, -0.044f,  0.118f),
                        Pt(cx, cy,  0.044f,  0.118f),
                        Pt(cx, cy,  0.037f,  0.121f),
                        Pt(cx, cy,  0.037f,  0.135f),
                        Pt(cx, cy,  0.052f,  0.138f),
                        Pt(cx, cy, -0.052f,  0.138f),
                        Pt(cx, cy, -0.037f,  0.135f),
                        Pt(cx, cy, -0.037f,  0.121f),
                    };
                default: // Rim
                    return new[]
                    {
                        Pt(cx, cy, -0.052f,  0.138f),
                        Pt(cx, cy,  0.052f,  0.138f),
                        Pt(cx, cy,  0.052f,  0.155f),
                        Pt(cx, cy,  0.048f,  0.158f),
                        Pt(cx, cy, -0.048f,  0.158f),
                        Pt(cx, cy, -0.052f,  0.155f),
                    };
            }
        }

        static bool TryGetBillyTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                BillyTalents.LongBarrel => "Удлинённый ствол",
                BillyTalents.HollowPoint => "Тяжёлая пуля",
                BillyTalents.QuickHands => "Ловкие руки",
                BillyTalents.EagleEye => "Орлиный глаз",
                BillyTalents.Deadeye => "Роковой полдень",
                BillyTalents.SlipGuard => "Защитный отскок",
                BillyTalents.LuckyCoin => "Счастливая монета",
                BillyTalents.SteadyAim => "Затяжной прицел",
                BillyTalents.Stash => "Заначка",
                BillyTalents.EscapeArt => "Искусство побега",
                BillyTalents.Thunderer => "Громовержец",
                BillyTalents.Wanted => "Разыскивается",
                BillyTalents.FirstPerson => "Глазами стрелка",
                BillyTalents.Quickdraw => "Быстрая рука",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetBillyDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                BillyTalents.LongBarrel => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/billy_trickshot", "Коварный выстрел")
                    .AbilityIcon("W", "Hud/billy_triple_shot", "Осколочный выстрел")
                    .Summary("Увеличивает дальность применения способностей «Коварный выстрел» (Q) и «Осколочный выстрел» (W).")
                    .Stat("Дальность Q и W", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BillyTalents.LongBarrelRangeBonus, "0")}")} {DescriptionBlocks.Muted("(1000 → 1100 · с E: 1600 → 1700)")}")
                    .ToString(),
                BillyTalents.HollowPoint => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/billy_trickshot", "Коварный выстрел")
                    .Summary("Повышает масштабирование урона «Коварного выстрела» (Q) от Ловкости для основного выстрела и рикошетов.")
                    .Stat("Урон (основной)", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BillyTalents.HollowPointQPrimaryAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(2.35 → 2.7)")}")
                    .Stat("Урон (рикошет)", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BillyTalents.HollowPointQRicochetAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(1.6 → 1.8)")}")
                    .ToString(),
                BillyTalents.QuickHands => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает Ловкость Билли, усиливая базовые атаки и все его способности.")
                    .Stat("Ловкость", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BillyTalents.QuickHandsAgilityBonus, "0")}")} {DescriptionBlocks.Muted("(66 → 74)")}")
                    .ToString(),
                BillyTalents.EagleEye => DescriptionBlocks.Create()
                    .Summary("Расширяет базовый радиус обзора Билли, облегчая разведку и стрельбу с дальней дистанции.")
                    .Stat("Дальность обзора", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BillyTalents.EagleEyeVisionBonus, "0")}")} {DescriptionBlocks.Muted("(1800 → 2100 · с E: 2400 → 2700)")}")
                    .ToString(),
                BillyTalents.Deadeye => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/billy_highnoon", "Полдень")
                    .Summary("Увеличивает урон залпа «Полдня» (R) и долю чистого урона при усилении патроном (D).")
                    .Stat("Урон R (1 → макс.)", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BillyTalents.DeadeyeRAgiMultBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(2.4 → 2.8 · макс. ×3: 7.2 → 8.4)")}")
                    .Stat("Чистый урон (D)", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BillyTalents.DeadeyeRPurePctBonus, "0")}%")} {DescriptionBlocks.Muted("(15% → 30% от урона залпа)")}")
                    .ToString(),
                BillyTalents.SlipGuard => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/billy_skedaddle", "Отскок")
                    .Summary("Накладывает круговой щит на время отскока назад от способности «Отскок» (E).")
                    .Stat("Щит в отскоке", $"{DescriptionBlocks.Guard($"LVL {BillyTalents.SlipGuardShieldLevel}")} {DescriptionBlocks.Muted("(360° · действует до окончания отскока)")}")
                    .ToString(),
                BillyTalents.LuckyCoin => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает максимальное здоровье и скорость передвижения Билли.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BillyTalents.LuckyCoinMaxHealthBonus, "0")}")} {DescriptionBlocks.Muted("(1900 → 2000)")}")
                    .Stat("Скорость", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BillyTalents.LuckyCoinMoveSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(330 → 360)")}")
                    .ToString(),
                BillyTalents.SteadyAim => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/billy_skedaddle", "Отскок")
                    .Summary("Продлевает усиление после «Отскока» (E) и дополнительно повышает его бонус к Ловкости.")
                    .Stat("Длительность E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(BillyTalents.SteadyAimBuffDurationBonus, "0.#")}")} {DescriptionBlocks.Muted("(3 → 4.5\u00A0с)")}")
                    .Stat("Бонус Ловкости E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BillyTalents.SteadyAimBonusAgi, "0")}")} {DescriptionBlocks.Muted("(+10 → +20 ЛОВ)")}")
                    .ToString(),
                BillyTalents.Stash => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/billy_reload", "Перезарядка!")
                    .Summary("Ускоряет восстановление всего арсенала и даёт кратковременный рывок скорости при каждом нажатии «Перезарядки!» (F).")
                    .TalentPoints("yellow", "ЗАНАЧКА (F)", "Hud/billy_reload",
                        $"Применение {DescriptionBlocks.Val("F")} сокращает оставшуюся перезарядку всех остальных способностей на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.StashCooldownReduction, "0"))}.",
                        $"Даёт скорость передвижения {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.StashHasteMoveSpeed, "0"))} и невосприимчивость к замедлениям скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.StashHasteDuration, "0"))} {DescriptionBlocks.Muted("(не влияет на замедление времени)")}.")
                    .ToString(),
                BillyTalents.EscapeArt => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/billy_skedaddle", "Отскок")
                    .Summary("Позволяет «Отскоку» (E) перепрыгивать через стены и ослеплять врагов залпом усиленного отскока.")
                    .TalentPoints("yellow", "ИСКУССТВО ПОБЕГА (E)", "Hud/billy_skedaddle",
                        $"«Отскок» ({DescriptionBlocks.Val("E")}) проходит сквозь стены и препятствия.",
                        $"Попадание пулями усиленного отскока ({DescriptionBlocks.Val("E + D")}) ограничивает обзор цели до {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(BillyTalents.EscapeArtVisionCap, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.EscapeArtBlindDuration, "0.#"))}.")
                    .ToString(),
                BillyTalents.Thunderer => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/billy_t", "Громовержец")
                    .Summary("Открывает способность T «Громовержец» — стойку засады, наказывающую любого врага в конусе за попытку применить способность.")
                    .TalentPoints("yellow", "T · ГРОМОВЕРЖЕЦ", "Hud/billy_t",
                        $"Подготовка {DescriptionBlocks.Val("0.3\u00A0с")} · КД {DescriptionBlocks.Val("40\u00A0с")} · {DescriptionBlocks.Val("LVL 2")}: стойка засады на {DescriptionBlocks.Val("6\u00A0с")} (не сбивается оглушением и безмолвием) с конусом {DescriptionBlocks.Val("30°")} до {DescriptionBlocks.Val("2500")}.",
                        $"При применении способности вражеским героем внутри конуса выпускает {DescriptionBlocks.Val("3")} самонаводящихся выстрела сквозь неуязвимость: {DescriptionBlocks.Accent("2.4 × ЛОВ")} {DescriptionBlocks.Muted("(маг.)")} и оглушение {DescriptionBlocks.Ctrl("0.5\u00A0с")} за пулю.",
                        $"Каждая пуля накладывает заряд метки: {DescriptionBlocks.Ctrl("−7.5%")} сопротивления магии за попадание {DescriptionBlocks.Muted("(до −22.5%)")}, раскрытие в тумане войны и замедление {DescriptionBlocks.Ctrl("−100%")} на {DescriptionBlocks.Val("3\u00A0с")}.")
                    .ToString(),
                BillyTalents.Wanted => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/billy_bullets_to_spare", "Запас пуль")
                    .Summary("Назначает награду за голову выбранного врага, периодически выдаёт его положение в тумане войны и щедро награждает команду за поимку.")
                    .TalentPoints("yellow", "ОХОТА ЗА ГОЛОВАМИ", "Hud/billy_bullets_to_spare",
                        $"В начале каждого раунда открывается выбор цели по портрету врага в верхней панели {DescriptionBlocks.Muted($"(вся фаза покупок + {DescriptionBlocks.Sec(BillyTalents.WantedPickDuration, "0")} боя)")}. Непойманная цель остаётся на следующий раунд, если не выбрать другую; при изучении в разгар боя цель назначается случайно.",
                        $"Каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.WantedSenseInterval, "0"))} чутьё подсвечивает скрытую в тумане цель в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.WantedSenseRadius, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.WantedSenseShowDuration, "0"))} {DescriptionBlocks.Muted("(видно только Билли; гаснет при выходе на обзор)")}.",
                        $"Убийство цели с участием Билли (убийство или помощь): {DescriptionBlocks.Val($"+{BillyTalents.WantedGoldBilly}")} золота Билли, {DescriptionBlocks.Val($"+{BillyTalents.WantedGoldAlly}")} золота участвовавшим союзникам, а Билли и живые союзники в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.WantedRewardRadius, "0"))} получают барьер на {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.WantedBarrierAmount, "0"))} урона и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BillyTalents.WantedMoveSpeedPct, "0")}%")} скорости на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.WantedRewardDuration, "0"))}.")
                    .ToString(),
                BillyTalents.FirstPerson => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/billy_trickshot", "Выстрел (ЛКМ)")
                    .AbilityIcon("W", "Hud/billy_triple_shot", "Осколочный выстрел (ПКМ)")
                    .AbilityIcon("E", "Hud/billy_skedaddle", "Отскок (Shift)")
                    .AbilityIcon("F", "Hud/billy_reload", "Перезарядка (R)")
                    .Summary("Навсегда переводит Билли в режим от первого лица без чёрно-белого фильтра от G с отдельным управлением и разделённым интерфейсом (способности слева, инвентарь и лавка справа, мини-карта сверху слева). Переключение D исчезает — все выстрелы всегда усилены пулями.")
                    .TalentPoints("red", "ГЛАЗАМИ СТРЕЛКА", "Hud/billy_bullets_to_spare",
                        $"Выстрел ({DescriptionBlocks.Val("ЛКМ")}, заменяет Q): мгновенный прямой 3D-выстрел точно по прицелу без задержки, остановки и рикошета, фиксированный боевой уровень {DescriptionBlocks.Ctrl("LVL 0")} {DescriptionBlocks.Muted($"(не повышается никакими бонусами уровня, блокируется защитой LVL 1+ и уступает атакам LVL 1+ · КД {DescriptionBlocks.Sec(BillyTalents.FirstPersonQCooldown, "0.##")} · урон −{Mathf.RoundToInt((1f - BillyTalents.FirstPersonQDamageMult) * 100f)}%)")}, тратит {DescriptionBlocks.Val("1")} патрон; попадание в голову наносит {DescriptionBlocks.Accent($"×{DescriptionBlocks.Num(BillyTalents.FirstPersonHeadshotMult, "0.##")}")} урона, бьёт по воздушным целям и вардам.",
                        $"Осколочный выстрел ({DescriptionBlocks.Val("ПКМ")}, слот W): подготовка ускорена до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.FirstPersonWCastTime, "0.##"))}, урон снижен на {DescriptionBlocks.Ctrl("20%")}, общая с Q дальность (показана кругом на земле), не тратит патрон, всегда срабатывает как усиленный и раскалывается при попадании во врага, стену или выбранную точку.",
                        $"Отскок ({DescriptionBlocks.Val("Shift")}, слот E): рывок по направлению WASD (или назад, если стоите на месте), веер из 3 пуль летит в противоположную от рывка сторону.",
                        $"Перезарядка ({DescriptionBlocks.Val("R")}, слот F): КД снижен до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BillyTalents.FirstPersonReloadCooldown, "0"))} {DescriptionBlocks.Muted($"(«Заначка» срабатывает не чаще раза в {DescriptionBlocks.Sec(BillyTalents.FirstPersonStashInternalCooldown, "0")})")}. «Полдень» перенесён на {DescriptionBlocks.Val("E")}, «Громовержец» остаётся на {DescriptionBlocks.Val("T")}, «Шесть выстрелов» — на {DescriptionBlocks.Val("G")}.",
                        $"Нож ({DescriptionBlocks.Val("Q")} — переключение оружия, {DescriptionBlocks.Val("F")} — осмотр и вращение): даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BillyTalents.FirstPersonKnifeMoveSpeedBonus, "0")}")} скорости передвижения, повышает предел скорости распрыжки с {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.FirstPersonBhopMaxMoveSpeed, "0"))} до {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed, "0"))} и открывает удары в ближнем бою: {DescriptionBlocks.Val("ЛКМ")} — быстрый взмах на {DescriptionBlocks.Accent(DescriptionBlocks.Num(BillyTalents.FirstPersonKnifeLightDamage, "0"))} урона {DescriptionBlocks.Muted($"(КД {DescriptionBlocks.Sec(BillyTalents.FirstPersonKnifeLightCooldown, "0.##")})")}, {DescriptionBlocks.Val("ПКМ")} — тяжёлый удар на {DescriptionBlocks.Accent(DescriptionBlocks.Num(BillyTalents.FirstPersonKnifeHeavyDamage, "0"))} урона {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(BillyTalents.FirstPersonKnifeHeavyBackstabDamage, "0")} в спину · КД {DescriptionBlocks.Sec(BillyTalents.FirstPersonKnifeHeavyCooldown, "0.##")})")}. Удары ножом не расходуют патроны и не запускают перезарядку Q и W, но вернуться к револьверу или применить способности нельзя до окончания перезарядки удара ножом.",
                        $"Прыжок ({DescriptionBlocks.Val("Пробел")}) позволяет перепрыгивать низкие предметы и спрыгивать с открытых уступов на доступную площадку. Над препятствием Билли сохраняет разгон, даже если отпустить клавишу движения. Серия своевременных прыжков в движении (распрыжка) плавно разгоняет Билли до {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.FirstPersonBhopMaxMoveSpeed, "0"))} с револьвером и до {DescriptionBlocks.Guard(DescriptionBlocks.Num(BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed, "0"))} с ножом. Получение любого урона полностью сбрасывает набранную скорость распрыжки.",
                        $"Над врагами отображаются здоровье и активные эффекты; прицел меняет вид при наведении на врага за дальностью Q; предметы работают как обычно, кирпичи летят по взгляду. Клавиши, вид прицела, модель ножа, вид от первого лица для Мастера (включая кошку Лен) и перенос мини-карты в нижний левый угол ({DescriptionBlocks.Val("Alt")} — свободный курсор) настраиваются в «Настройки → От 1-го лица».")
                    .ToString(),
                BillyTalents.Quickdraw => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/billy_trickshot", "Коварный выстрел")
                    .AbilityIcon("W", "Hud/billy_triple_shot", "Осколочный выстрел")
                    .AbilityIcon("E", "Hud/billy_skedaddle", "Отскок")
                    .AbilityIcon("R", "Hud/billy_highnoon", "Полдень")
                    .Summary("Превращает Билли в молниеносного стрелка: убирает задержку подготовки Q и W, открывает огневую стойку при отскоке от врага и защищает «Полдень» от обычного оглушения.")
                    .TalentPoints("red", "БЫСТРАЯ РУКА", "Hud/billy_trickshot",
                        $"Коварный выстрел ({DescriptionBlocks.Val("Q")}): время подготовки полностью убрано {DescriptionBlocks.Guard("(0.28 → 0\u00A0с)")}, урон Q и рикошетов снижен на {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt((1f - BillyTalents.QuickdrawQDamageMult) * 100f)}%")}.",
                        $"Осколочный выстрел ({DescriptionBlocks.Val("W")}): время подготовки полностью убрано {DescriptionBlocks.Guard("(0.35 → 0\u00A0с)")}, скорость основной пули повышена на {DescriptionBlocks.Guard($"+{Mathf.RoundToInt((BillyTalents.QuickdrawWSpeedMult - 1f) * 100f)}%")} {DescriptionBlocks.Muted($"(2000 → {Mathf.RoundToInt(2000f * BillyTalents.QuickdrawWSpeedMult)})")}; урон снижен на {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt((1f - BillyTalents.QuickdrawWDamageMult) * 100f)}%")}, а оглушение усиленных дробинок (D) — до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BillyTalents.QuickdrawWDStunPerPellet, "0.##"))} за попадание {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(BillyTalents.QuickdrawWDStunPerPellet * 3f, "0.##")})")}.",
                        $"Отскок ({DescriptionBlocks.Val("E")}): можно применить прямо на врага в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(BillyTalents.QuickdrawETargetRange, "0"))} {DescriptionBlocks.Muted("(область видна кругом, а враг под курсором подсвечивается золотом и прицелом)")} — Билли отскакивает от цели и встаёт в огневую стойку на {DescriptionBlocks.Val($"{BillyTalents.QuickdrawStanceMaxShots} выстрелов")} {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(BillyTalents.QuickdrawStanceMaxDuration, "0.#")} · применение в землю работает как обычный отскок без стойки)")}, мгновенно перезаряжая {DescriptionBlocks.Val("Q")}. В стойке {DescriptionBlocks.Val("Q")} имеет перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(BillyTalents.QuickdrawStanceQCooldown, "0.##"))}, боевой уровень {DescriptionBlocks.Ctrl("LVL 0")}, летит прямо без рикошета, не тратит патроны (D) и наносит {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(BillyTalents.QuickdrawStanceQDamageMult * 100f)}%")} от базового урона Q {DescriptionBlocks.Muted($"(−{Mathf.RoundToInt((1f - BillyTalents.QuickdrawStanceQDamageMult) * 100f)}%)")}. Выход из стойки — после {BillyTalents.QuickdrawStanceMaxShots}-го выстрела (уводит Q на обычную перезарядку), любым движением, остановкой, контролем или применением R / T / G.",
                        $"Полдень ({DescriptionBlocks.Val("R")}): подготовка и удержание прицела не сбиваются обычным оглушением {DescriptionBlocks.Muted("(прерываются только сильным оглушением, безмолвием или гибелью; во время оглушения залп нельзя спустить досрочно, но он выстрелит по завершении)")}.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
