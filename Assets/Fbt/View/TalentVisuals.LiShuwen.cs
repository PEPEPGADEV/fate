using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float LiShuwenLogoSpan = 0.85f;
        const float LiShuwenLogoCenterY = 0.500f;
        const float LiShuwenOuterR = 0.425f;
        const float LiShuwenHalfR = 0.2125f;
        const float LiShuwenDotR = 0.068f;
        const float LiShuwenRingMidR = (LiShuwenHalfR + LiShuwenDotR) * 0.5f;
        const float LiShuwenTailSplitDeg = 32f;

        static readonly Vector2 LiShuwenCenter = new Vector2(0.500f, 0.500f);
        static readonly Vector2 LiShuwenTopEyeCenter = new Vector2(0.500f, 0.500f - LiShuwenHalfR);
        static readonly Vector2 LiShuwenBotEyeCenter = new Vector2(0.500f, 0.500f + LiShuwenHalfR);

        // Procedurally generated exact circular-arc Taijitu geometry (zero seam drift, silky-smooth at any DPI).
        static readonly Vector2[] LiShuwenOuterCircle = BuildCirclePoly(LiShuwenCenter, LiShuwenOuterR, 96);
        static readonly Vector2[] LiShuwenYangUnified = BuildTaijituYangFish();
        static readonly Vector2[] LiShuwenTopEyePoly = BuildCirclePoly(LiShuwenTopEyeCenter, LiShuwenDotR, 40);
        static readonly Vector2[] LiShuwenBotEyePoly = BuildCirclePoly(LiShuwenBotEyeCenter, LiShuwenDotR, 40);

        // White Yang magatama body (0..3: crown, upper back, lower flank, sweeping tail)
        // and exact 180-degree rotated Black Yin magatama body (4..7: tail, upper flank, lower back, crown).
        static readonly Vector2[] LiShuwenYangCrown = BuildYangCrown();
        static readonly Vector2[] LiShuwenYangBack = BuildYangUpperBack();
        static readonly Vector2[] LiShuwenYangFlank = BuildYangLowerFlank();
        static readonly Vector2[] LiShuwenYangTail = BuildYangTail();
        static readonly Vector2[][] LiShuwenBodyPolys =
        {
            LiShuwenYangCrown,
            LiShuwenYangBack,
            LiShuwenYangFlank,
            LiShuwenYangTail,
            RotatePoly180(LiShuwenYangTail),
            RotatePoly180(LiShuwenYangFlank),
            RotatePoly180(LiShuwenYangBack),
            RotatePoly180(LiShuwenYangCrown),
        };

        // Swirling golden S-curve waves hugging the right cheek of the Top Eye (8..9) and left cheek of the Bottom Eye (10..11).
        // Keeps the iconic Yin-Yang S-curve alive even when all 14 talents are unlocked.
        static readonly Vector2[] LiShuwenTopWaveUpper = BuildAnnulusSector(LiShuwenTopEyeCenter, LiShuwenHalfR, LiShuwenDotR, -90f, 0f, 24);
        static readonly Vector2[] LiShuwenTopWaveLower = BuildAnnulusSector(LiShuwenTopEyeCenter, LiShuwenHalfR, LiShuwenDotR, 0f, 90f, 24);
        static readonly Vector2[][] LiShuwenWavePolys =
        {
            LiShuwenTopWaveUpper,
            LiShuwenTopWaveLower,
            RotatePoly180(LiShuwenTopWaveLower),
            RotatePoly180(LiShuwenTopWaveUpper),
        };

        // Classic pure Yin-Yang black & white palette with imperial gold S-wave (Yellow) and hanko vermilion eyes (Red).
        // Opaque fills preserve clean Taijitu duality even when all 14 talents are unlocked.
        static readonly Color LiShuwenYangBase = new Color(0.86f, 0.88f, 0.92f, 1.00f);
        static readonly Color LiShuwenYangHover = new Color(0.96f, 0.98f, 1.00f, 1.00f);
        static readonly Color LiShuwenYangUnlocked = new Color(1.00f, 1.00f, 1.00f, 1.00f);

        static readonly Color LiShuwenYinBase = new Color(0.055f, 0.060f, 0.082f, 1.00f);
        static readonly Color LiShuwenYinHover = new Color(0.16f, 0.19f, 0.26f, 1.00f);
        static readonly Color LiShuwenYinUnlocked = new Color(0.20f, 0.24f, 0.32f, 1.00f);

        static readonly Color LiShuwenGoldYangHover = new Color(0.96f, 0.82f, 0.38f, 1.00f);
        static readonly Color LiShuwenGoldYangUnlocked = new Color(0.92f, 0.74f, 0.24f, 1.00f);
        static readonly Color LiShuwenGoldYinHover = new Color(0.54f, 0.38f, 0.10f, 1.00f);
        static readonly Color LiShuwenGoldYinUnlocked = new Color(0.64f, 0.46f, 0.11f, 1.00f);

        static readonly Color LiShuwenRedDarkHover = new Color(0.76f, 0.17f, 0.21f, 1.00f);
        static readonly Color LiShuwenRedDarkUnlocked = new Color(0.86f, 0.14f, 0.19f, 1.00f);
        static readonly Color LiShuwenRedLightHover = new Color(0.96f, 0.38f, 0.36f, 1.00f);
        static readonly Color LiShuwenRedLightUnlocked = new Color(0.96f, 0.24f, 0.26f, 1.00f);

        static readonly Color LiShuwenExcludedDarkEye = new Color(0.42f, 0.40f, 0.44f, 1.00f);
        static readonly Color LiShuwenExcludedDarkEyeHover = new Color(0.50f, 0.45f, 0.49f, 1.00f);
        static readonly Color LiShuwenExcludedLightEye = new Color(0.15f, 0.13f, 0.16f, 1.00f);
        static readonly Color LiShuwenExcludedLightEyeHover = new Color(0.24f, 0.20f, 0.23f, 1.00f);
        static readonly Color LiShuwenRejectTint = new Color(0.92f, 0.24f, 0.26f, 1.00f);

        static readonly Color LiShuwenAuraSilver = new Color(0.82f, 0.87f, 0.96f, 1.00f);
        static readonly Color LiShuwenGlowIce = new Color(0.64f, 0.84f, 1.00f, 1.00f);
        static readonly Color LiShuwenGlowWhite = new Color(0.92f, 0.96f, 1.00f, 1.00f);
        static readonly Color LiShuwenGlowGold = new Color(0.95f, 0.68f, 0.16f, 1.00f);
        static readonly Color LiShuwenGlowCrimson = new Color(0.94f, 0.22f, 0.24f, 1.00f);

        // Post-factum constellation conduits traced strictly along the Yang/Yin magatama spines and central S-wave.
        static readonly Vector2[] LiShuwenPath0To1 = { new Vector2(0.320f, 0.205f), new Vector2(0.274f, 0.298f), new Vector2(0.252f, 0.402f) };
        static readonly Vector2[] LiShuwenPath1To2 = { new Vector2(0.252f, 0.402f), new Vector2(0.220f, 0.494f), new Vector2(0.214f, 0.586f) };
        static readonly Vector2[] LiShuwenPath2To3 = { new Vector2(0.214f, 0.586f), new Vector2(0.220f, 0.682f), new Vector2(0.254f, 0.768f) };
        static readonly Vector2[] LiShuwenPath0To8 = { new Vector2(0.320f, 0.205f), new Vector2(0.460f, 0.150f), new Vector2(0.599f, 0.188f) };
        static readonly Vector2[] LiShuwenPath8To9 = BuildArcPath(LiShuwenTopEyeCenter, LiShuwenRingMidR, -45f, 45f, 8);
        static readonly Vector2[] LiShuwenPath0To12 = { new Vector2(0.320f, 0.205f), LiShuwenTopEyeCenter };
        static readonly Vector2[] LiShuwenPath1To12 = { new Vector2(0.252f, 0.402f), LiShuwenTopEyeCenter };
        static readonly Vector2[] LiShuwenPath8To12 = { new Vector2(0.599f, 0.188f), LiShuwenTopEyeCenter };
        static readonly Vector2[] LiShuwenPath9To12 = { new Vector2(0.599f, 0.387f), LiShuwenTopEyeCenter };
        static readonly Vector2[] LiShuwenPath9To10 =
        {
            new Vector2(0.599f, 0.387f), new Vector2(0.556f, 0.460f), LiShuwenCenter,
            new Vector2(0.444f, 0.540f), new Vector2(0.401f, 0.613f),
        };

        static readonly EmblemConduit[] LiShuwenConduits =
        {
            // Left Yang magatama spine (0 -> 1 -> 2 -> 3)
            new EmblemConduit(0, 1, LiShuwenPath0To1),
            new EmblemConduit(1, 2, LiShuwenPath1To2),
            new EmblemConduit(2, 3, LiShuwenPath2To3),
            // Right Yin magatama spine (7 -> 6 -> 5 -> 4, exact 180-degree rotation)
            new EmblemConduit(7, 6, RotatePoly180(LiShuwenPath0To1)),
            new EmblemConduit(6, 5, RotatePoly180(LiShuwenPath1To2)),
            new EmblemConduit(5, 4, RotatePoly180(LiShuwenPath2To3)),
            // Upper Yang crown, S-wave & Destruction eye links
            new EmblemConduit(0, 8, LiShuwenPath0To8),
            new EmblemConduit(8, 9, LiShuwenPath8To9),
            new EmblemConduit(0, 12, LiShuwenPath0To12),
            new EmblemConduit(1, 12, LiShuwenPath1To12),
            new EmblemConduit(8, 12, LiShuwenPath8To12),
            new EmblemConduit(9, 12, LiShuwenPath9To12),
            // Lower Yin crown, S-wave & Harmony eye links (exact 180-degree rotation)
            new EmblemConduit(7, 11, RotatePoly180(LiShuwenPath0To8)),
            new EmblemConduit(11, 10, RotatePoly180(LiShuwenPath8To9)),
            new EmblemConduit(7, 13, RotatePoly180(LiShuwenPath0To12)),
            new EmblemConduit(6, 13, RotatePoly180(LiShuwenPath1To12)),
            new EmblemConduit(11, 13, RotatePoly180(LiShuwenPath8To12)),
            new EmblemConduit(10, 13, RotatePoly180(LiShuwenPath9To12)),
            // Central S-curve balance bridge through (0.5, 0.5)
            new EmblemConduit(9, 10, LiShuwenPath9To10),
        };

        static EmblemSpace LiShuwenSpace(float stageW, float stageH)
        {
            float scale = Mathf.Min(stageH * 0.94f, stageW * 0.86f) / LiShuwenLogoSpan;
            return new EmblemSpace(stageW, stageH, scale, scale, LiShuwenLogoCenterY, 500f);
        }

        static int HitTestLiShuwenEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = LiShuwenSpace(rect.width, rect.height).Unmap(localPos);

            float dx = p.x - LiShuwenCenter.x;
            float dy = p.y - LiShuwenCenter.y;
            float outerLimit = LiShuwenOuterR + 0.010f;
            if (dx * dx + dy * dy > outerLimit * outerLimit)
                return HitTestNearestAnchor(p, TalentCatalog.LiShuwenTree, 0.024f);

            // 1. Twin opposing Red eyes checked first with generous circular hit radius.
            float eyeHitR = LiShuwenDotR + 0.008f;
            float topDx = p.x - LiShuwenTopEyeCenter.x;
            float topDy = p.y - LiShuwenTopEyeCenter.y;
            float topD2 = topDx * topDx + topDy * topDy;
            if (topD2 <= eyeHitR * eyeHitR) return LiShuwenTalents.LethalShadow;

            float botDx = p.x - LiShuwenBotEyeCenter.x;
            float botDy = p.y - LiShuwenBotEyeCenter.y;
            float botD2 = botDx * botDx + botDy * botDy;
            if (botD2 <= eyeHitR * eyeHitR) return LiShuwenTalents.GrandmasterFlow;

            // 2. Swirling Yellow S-curve waves hugging the right side of Top Eye (8..9) and left side of Bottom Eye (10..11).
            float halfR2 = LiShuwenHalfR * LiShuwenHalfR;
            if (p.x >= LiShuwenCenter.x && topD2 <= halfR2)
                return p.y < LiShuwenTopEyeCenter.y ? LiShuwenTalents.FlurryOfStrikes : LiShuwenTalents.TwinBarge;
            if (p.x < LiShuwenCenter.x && botD2 <= halfR2)
                return p.y < LiShuwenBotEyeCenter.y ? LiShuwenTalents.PhantomAssault : LiShuwenTalents.GhostLunge;

            // 3. White Yang magatama body (0..3 on left half outside lower S-curve)
            //    and exact 180-degree rotated Black Yin magatama body (4..7 on right half outside upper S-curve).
            if (p.x < LiShuwenCenter.x)
            {
                if (p.y < LiShuwenTopEyeCenter.y) return 0;
                if (p.y < LiShuwenCenter.y) return 1;
                float phi = Mathf.Atan2(-dy, -dx) * Mathf.Rad2Deg;
                return phi >= -LiShuwenTailSplitDeg ? 2 : 3;
            }
            else
            {
                if (p.y > LiShuwenBotEyeCenter.y) return 7;
                if (p.y >= LiShuwenCenter.y) return 6;
                float phi = Mathf.Atan2(-dy, dx) * Mathf.Rad2Deg;
                return phi <= LiShuwenTailSplitDeg ? 5 : 4;
            }
        }

        static void DrawLiShuwenEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = LiShuwenSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.LiShuwen, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Soft silver-white outer halo behind the unified Taijitu disc (lifts the black Yin side cleanly off the dark stage)
            //    plus outward halos behind active outer body segments (0..7).
            DrawEmblemPolygonGlow(p, space, LiShuwenOuterCircle, false, 0.92f, LiShuwenAuraSilver);
            for (int i = 0; i < 8; i++)
                DrawLiShuwenBodyGlow(p, space, LiShuwenBodyPolys[i], isYang: i < 4, states[i]);

            // 2. Seamless opaque base Taijitu: full black disc backed beneath the unified white Yang fish
            //    so the S-curve divider has zero anti-alias background bleed and zero idle cracks.
            FillEmblemPolygon(p, space, LiShuwenOuterCircle, false, LiShuwenYinBase);
            FillEmblemPolygon(p, space, LiShuwenYangUnified, false, LiShuwenYangBase);

            // 3. Active White body overlays (unlocked first, then hovered/rejected on top for crisp rims).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int i = 0; i < 8; i++)
                    DrawLiShuwenBodyOverlay(p, space, LiShuwenBodyPolys[i], isYang: i < 4, states[i], focusPass);
            }

            // 4. Active Yellow swirling S-wave overlays (unlocked first, then hovered/rejected on top).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int k = 0; k < 4; k++)
                    DrawLiShuwenWaveOverlay(p, space, LiShuwenWavePolys[k], isYang: k < 2, states[8 + k], focusPass);
            }

            // 5. Crisp outer circular frame hairline + the twin iconic Red capstone eyes on top.
            StrokeEmblemPolygon(p, space, LiShuwenOuterCircle, false, new Color(0.86f, 0.90f, 0.98f, 0.44f), 1.4f * space.ScaleNorm);
            DrawLiShuwenEye(p, space, LiShuwenTopEyePoly, isDarkEye: true, states[12]);
            DrawLiShuwenEye(p, space, LiShuwenBotEyePoly, isDarkEye: false, states[13]);

            // 6. Post-factum constellation conduits (contrast-backed white lines) & concentric diamond gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.LiShuwen, LiShuwenConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.LiShuwen, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.2f, backingAlpha: 0.88f);
            }
        }

        static void DrawLiShuwenBodyGlow(Painter2D p, in EmblemSpace space, Vector2[] poly, bool isYang, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            Color tint = s.Rejected ? LiShuwenGlowCrimson : isYang ? LiShuwenGlowIce : LiShuwenGlowWhite;
            float boost = s.Rejected ? 1.75f : s.Hovered ? 1.55f : 1.25f;
            DrawEmblemPolygonGlow(p, space, poly, false, boost, tint);
        }

        static void DrawLiShuwenBodyOverlay(
            Painter2D p, in EmblemSpace space, Vector2[] poly, bool isYang, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? LiShuwenRejectTint
                : isYang ? (s.Unlocked ? LiShuwenYangUnlocked : LiShuwenYangHover)
                : (s.Unlocked ? LiShuwenYinUnlocked : LiShuwenYinHover);
            FillEmblemPolygon(p, space, poly, false, fill);

            float scale = space.ScaleNorm;
            if (s.Rejected)
            {
                StrokeEmblemPolygon(p, space, poly, false, new Color(1.00f, 0.48f, 0.46f, 0.98f), 2.2f * scale);
                return;
            }
            if (isYang)
            {
                // Dual ink-bevel + ice-white contour keeps hovered/unlocked Yang segments crisp over the white host fish.
                StrokeEmblemPolygon(p, space, poly, false, new Color(0.16f, 0.24f, 0.38f, s.Hovered ? 0.74f : 0.44f), (s.Hovered ? 3.0f : 2.0f) * scale);
                StrokeEmblemPolygon(p, space, poly, false, s.Hovered ? new Color(0.76f, 0.92f, 1.00f, 0.98f) : new Color(0.68f, 0.85f, 1.00f, 0.84f), (s.Hovered ? 1.6f : 1.1f) * scale);
            }
            else
            {
                Color rim = s.Hovered ? new Color(0.96f, 0.98f, 1.00f, 0.98f) : new Color(0.84f, 0.91f, 0.99f, 0.80f);
                StrokeEmblemPolygon(p, space, poly, false, rim, (s.Hovered ? 2.2f : 1.5f) * scale);
            }
        }

        static void DrawLiShuwenWaveOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, bool isYang, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color glowTint = s.Rejected ? LiShuwenGlowCrimson : LiShuwenGlowGold;
            float glowBoost = s.Rejected ? 1.35f : s.Hovered ? 1.05f : 0.78f;
            DrawEmblemPolygonGlow(p, space, poly, false, glowBoost, glowTint);

            Color fill = s.Rejected ? LiShuwenRejectTint
                : isYang ? (s.Unlocked ? LiShuwenGoldYangUnlocked : LiShuwenGoldYangHover)
                : (s.Unlocked ? LiShuwenGoldYinUnlocked : LiShuwenGoldYinHover);
            FillEmblemPolygon(p, space, poly, false, fill);

            float scale = space.ScaleNorm;
            if (s.Rejected)
            {
                StrokeEmblemPolygon(p, space, poly, false, new Color(1.00f, 0.48f, 0.46f, 0.98f), 2.2f * scale);
                return;
            }
            if (isYang)
            {
                StrokeEmblemPolygon(p, space, poly, false, new Color(0.32f, 0.20f, 0.04f, s.Hovered ? 0.70f : 0.50f), (s.Hovered ? 3.0f : 2.0f) * scale);
                StrokeEmblemPolygon(p, space, poly, false, s.Hovered ? new Color(1.00f, 0.96f, 0.74f, 0.98f) : new Color(1.00f, 0.94f, 0.66f, 0.88f), (s.Hovered ? 1.7f : 1.2f) * scale);
            }
            else
            {
                Color rim = s.Hovered ? new Color(1.00f, 0.94f, 0.64f, 0.98f) : new Color(0.98f, 0.86f, 0.50f, 0.88f);
                StrokeEmblemPolygon(p, space, poly, false, rim, (s.Hovered ? 2.2f : 1.6f) * scale);
            }
        }

        static void DrawLiShuwenEye(Painter2D p, in EmblemSpace space, Vector2[] poly, bool isDarkEye, EmblemPartState s)
        {
            if (s.Unlocked || s.Hovered || s.Rejected)
            {
                float boost = s.Rejected ? 1.85f
                    : s.Excluded ? 0.38f
                    : s.Unlocked ? 1.75f
                    : 1.55f;
                DrawEmblemPolygonGlow(p, space, poly, false, boost, LiShuwenGlowCrimson);
            }

            Color fill = s.Rejected ? LiShuwenRejectTint
                : s.Excluded ? (isDarkEye
                    ? (s.Hovered ? LiShuwenExcludedDarkEyeHover : LiShuwenExcludedDarkEye)
                    : (s.Hovered ? LiShuwenExcludedLightEyeHover : LiShuwenExcludedLightEye))
                : isDarkEye
                    ? (s.Unlocked ? LiShuwenRedDarkUnlocked : s.Hovered ? LiShuwenRedDarkHover : LiShuwenYinBase)
                    : (s.Unlocked ? LiShuwenRedLightUnlocked : s.Hovered ? LiShuwenRedLightHover : LiShuwenYangBase);
            FillEmblemPolygon(p, space, poly, false, fill);

            Color rim = s.Rejected ? new Color(1.00f, 0.48f, 0.46f, 0.98f)
                : s.Excluded ? new Color(0.68f, 0.38f, 0.40f, s.Hovered ? 0.78f : 0.50f)
                : s.Hovered ? new Color(1.00f, 0.86f, 0.80f, 0.98f)
                : s.Unlocked ? new Color(1.00f, 0.66f, 0.64f, 0.92f)
                : isDarkEye ? new Color(0.12f, 0.14f, 0.20f, 0.48f) : new Color(0.96f, 0.98f, 1.00f, 0.52f);
            float rw = (s.Hovered || s.Rejected ? 2.4f : s.Unlocked ? 1.8f : 1.1f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, poly, false, rim, rw);
        }

        // --- Analytic Taijitu polygon & arc-path builders ---

        static Vector2 ArcPt(Vector2 center, float radius, float deg)
        {
            float rad = deg * Mathf.Deg2Rad;
            return new Vector2(center.x + Mathf.Cos(rad) * radius, center.y + Mathf.Sin(rad) * radius);
        }

        static Vector2[] BuildCirclePoly(Vector2 center, float radius, int steps)
        {
            var pts = new Vector2[steps];
            float step = 360f / steps;
            for (int i = 0; i < steps; i++)
                pts[i] = ArcPt(center, radius, i * step);
            return pts;
        }

        static Vector2[] BuildTaijituYangFish()
        {
            const int outerSteps = 48;
            const int sSteps = 24;
            var pts = new List<Vector2>(outerSteps + sSteps * 2);

            // Outer left semicircle: Top Pole (270 deg) down through Left (180 deg) to Bottom Pole (90 deg).
            for (int i = 0; i <= outerSteps; i++)
                pts.Add(ArcPt(LiShuwenCenter, LiShuwenOuterR, Mathf.Lerp(270f, 90f, i / (float)outerSteps)));

            // Lower S-curve: Bottom Pole (90 deg) clockwise around BotEyeCenter through Left (180 deg) to Center (270 deg).
            for (int i = 1; i <= sSteps; i++)
                pts.Add(ArcPt(LiShuwenBotEyeCenter, LiShuwenHalfR, Mathf.Lerp(90f, 270f, i / (float)sSteps)));

            // Upper S-curve: Center (90 deg) counterclockwise around TopEyeCenter through Right (0 deg) to Top Pole (-90 deg).
            for (int i = 1; i < sSteps; i++)
                pts.Add(ArcPt(LiShuwenTopEyeCenter, LiShuwenHalfR, Mathf.Lerp(90f, -90f, i / (float)sSteps)));

            return pts.ToArray();
        }

        // 0: Yang Upper Crown (outer 270 -> 210 deg, straight across y = TopEyeY to eye left, eye arc 180 -> 270 deg, up x = 0.5).
        static Vector2[] BuildYangCrown()
        {
            var pts = new List<Vector2>(42);
            for (int i = 0; i <= 24; i++)
                pts.Add(ArcPt(LiShuwenCenter, LiShuwenOuterR, Mathf.Lerp(270f, 210f, i / 24f)));
            for (int i = 0; i <= 16; i++)
                pts.Add(ArcPt(LiShuwenTopEyeCenter, LiShuwenDotR, Mathf.Lerp(180f, 270f, i / 16f)));
            return pts.ToArray();
        }

        // 1: Yang Upper Back (outer 210 -> 180 deg, along y = 0.5 to Center, up x = 0.5 to eye bottom, eye arc 90 -> 180 deg).
        static Vector2[] BuildYangUpperBack()
        {
            var pts = new List<Vector2>(37);
            for (int i = 0; i <= 18; i++)
                pts.Add(ArcPt(LiShuwenCenter, LiShuwenOuterR, Mathf.Lerp(210f, 180f, i / 18f)));
            pts.Add(LiShuwenCenter);
            for (int i = 0; i <= 16; i++)
                pts.Add(ArcPt(LiShuwenTopEyeCenter, LiShuwenDotR, Mathf.Lerp(90f, 180f, i / 16f)));
            return pts.ToArray();
        }

        // 2: Yang Lower Flank (outer 180 -> 180 - TailSplit, lower S-curve 270 - 2*TailSplit -> 270 deg to Center).
        static Vector2[] BuildYangLowerFlank()
        {
            const int steps = 20;
            var pts = new List<Vector2>(steps * 2 + 2);
            for (int i = 0; i <= steps; i++)
                pts.Add(ArcPt(LiShuwenCenter, LiShuwenOuterR, Mathf.Lerp(180f, 180f - LiShuwenTailSplitDeg, i / (float)steps)));
            float innerStart = 270f - 2f * LiShuwenTailSplitDeg;
            for (int i = 0; i <= steps; i++)
                pts.Add(ArcPt(LiShuwenBotEyeCenter, LiShuwenHalfR, Mathf.Lerp(innerStart, 270f, i / (float)steps)));
            return pts.ToArray();
        }

        // 3: Yang Sweeping Tail (outer 180 - TailSplit -> 90 deg Bottom Pole, lower S-curve 90 -> 270 - 2*TailSplit deg).
        static Vector2[] BuildYangTail()
        {
            const int steps = 28;
            var pts = new List<Vector2>(steps * 2 + 1);
            for (int i = 0; i <= steps; i++)
                pts.Add(ArcPt(LiShuwenCenter, LiShuwenOuterR, Mathf.Lerp(180f - LiShuwenTailSplitDeg, 90f, i / (float)steps)));
            float innerEnd = 270f - 2f * LiShuwenTailSplitDeg;
            for (int i = 1; i <= steps; i++)
                pts.Add(ArcPt(LiShuwenBotEyeCenter, LiShuwenHalfR, Mathf.Lerp(90f, innerEnd, i / (float)steps)));
            return pts.ToArray();
        }

        static Vector2[] BuildAnnulusSector(Vector2 center, float outerR, float innerR, float startDeg, float endDeg, int steps)
        {
            var pts = new Vector2[(steps + 1) * 2];
            int idx = 0;
            for (int i = 0; i <= steps; i++)
                pts[idx++] = ArcPt(center, outerR, Mathf.Lerp(startDeg, endDeg, i / (float)steps));
            for (int i = 0; i <= steps; i++)
                pts[idx++] = ArcPt(center, innerR, Mathf.Lerp(endDeg, startDeg, i / (float)steps));
            return pts;
        }

        static Vector2[] BuildArcPath(Vector2 center, float radius, float startDeg, float endDeg, int steps)
        {
            var pts = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
                pts[i] = ArcPt(center, radius, Mathf.Lerp(startDeg, endDeg, i / (float)steps));
            return pts;
        }

        static Vector2[] RotatePoly180(Vector2[] src)
        {
            var dst = new Vector2[src.Length];
            for (int i = 0; i < src.Length; i++)
                dst[i] = new Vector2(1f - src[i].x, 1f - src[i].y);
            return dst;
        }

        static bool TryGetLiShuwenTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                LiShuwenTalents.IronFist => "Тяжёлый кулак",
                LiShuwenTalents.TemperedBody => "Закалка тела",
                LiShuwenTalents.WallCrusher => "Сокрушение о стену",
                LiShuwenTalents.OneInchPower => "Мощь Цунь Цзинь",
                LiShuwenTalents.SwiftStep => "Стремительный шаг",
                LiShuwenTalents.RelentlessAdvance => "Натиск без пауз",
                LiShuwenTalents.CloseQuarters => "Мастер ближнего боя",
                LiShuwenTalents.YinYangFlow => "Поток Инь-Ян",
                LiShuwenTalents.FlurryOfStrikes => "Шквал бацзи",
                LiShuwenTalents.TwinBarge => "Встречный таран",
                LiShuwenTalents.PhantomAssault => "Фантомный натиск",
                LiShuwenTalents.GhostLunge => "Призрачный выпад",
                LiShuwenTalents.LethalShadow => "Смертельная тень",
                LiShuwenTalents.GrandmasterFlow => "Совершенство ци",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetLiShuwenDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                LiShuwenTalents.IronFist => DescriptionBlocks.Create()
                    .Summary("Повышает базовую Силу Ли Шувэня.")
                    .Stat("Сила", DescriptionBlocks.Val("+12"))
                    .ToString(),
                LiShuwenTalents.TemperedBody => DescriptionBlocks.Create()
                    .Summary("Повышает максимальный запас здоровья.")
                    .Stat("Макс. здоровье", DescriptionBlocks.Guard("+300"))
                    .ToString(),
                LiShuwenTalents.WallCrusher => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/li_shuwen_q", "Без второго удара")
                    .AbilityIcon("W", "Hud/li_shuwen_w_flurry", "Удар плечом")
                    .AbilityIcon("E", "Hud/li_shuwen_e", "Сокрушающее плечо")
                    .Summary("Усиливает столкновение со стеной от способностей Q, W и E (включая «Встречный таран»).")
                    .Stat("Доп. урон", $"{DescriptionBlocks.Accent("+1 × СИЛ")} {DescriptionBlocks.Muted("(1.1 → 2.1)")}")
                    .Stat("Оглушение", $"{DescriptionBlocks.Ctrl("+0.35\u00A0с")} {DescriptionBlocks.Muted("(1.0 → 1.35\u00A0с)")}")
                    .ToString(),
                LiShuwenTalents.OneInchPower => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/li_shuwen_t", "Цунь Цзинь")
                    .Summary("Увеличивает суммарный урон способности «Цунь Цзинь» (T).")
                    .Stat("Урон T", $"{DescriptionBlocks.Accent("+0.72 × (СИЛ + ЛОВ)")} {DescriptionBlocks.Muted("(2.16 → 2.88)")}")
                    .ToString(),
                LiShuwenTalents.SwiftStep => DescriptionBlocks.Create()
                    .Summary("Повышает базовую Ловкость и скорость передвижения.")
                    .Stat("Ловкость", DescriptionBlocks.Val("+12"))
                    .Stat("Скорость", DescriptionBlocks.Guard("+25"))
                    .ToString(),
                LiShuwenTalents.RelentlessAdvance => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/li_shuwen_e", "Сокрушающее плечо")
                    .Summary("Увеличивает дальность рывка способности «Сокрушающее плечо» (E).")
                    .Stat("Дальность E", $"{DescriptionBlocks.Val("+100")} {DescriptionBlocks.Muted("(550 → 650)")}")
                    .ToString(),
                LiShuwenTalents.CloseQuarters => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/li_shuwen_w_flurry", "Удар плечом")
                    .AbilityIcon("R", "Hud/li_shuwen_r", "Удар без второго шанса")
                    .Summary("Увеличивает дальность применения W и R и усиливает каждый удар серии R.")
                    .Stat("Дальность W и R", $"{DescriptionBlocks.Val("+50")} {DescriptionBlocks.Muted("(175 → 225)")}")
                    .Stat("Урон R за удар", $"{DescriptionBlocks.Accent("+0.21 × ЛОВ")} {DescriptionBlocks.Muted("(0.64 → 0.85; итого +1.26 × ЛОВ)")}")
                    .ToString(),
                LiShuwenTalents.YinYangFlow => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/li_shuwen_d", "Медитация")
                    .Summary("Продлевает действие стаков ослабления от Медитации (D) и ускоряет накопление ресурсов.")
                    .Stat("Длительность стаков", $"{DescriptionBlocks.Val("+2\u00A0с")} {DescriptionBlocks.Muted("(10 → 12\u00A0с)")}")
                    .Stat("Набор ресурсов", $"{DescriptionBlocks.Guard("+15%")} {DescriptionBlocks.Muted("Гармонии и Разрушения")}")
                    .ToString(),
                LiShuwenTalents.FlurryOfStrikes => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/li_shuwen_w_flurry", "Удар плечом")
                    .Summary("«Удар плечом» (W) применяется мгновенно и призывает независимого клона, который проводит серию ударов по цели, пока сам Ли Шувэнь свободно действует.")
                    .Stat("Серия (3 удара)", $"{DescriptionBlocks.Accent("0.47 × ЛОВ")} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl("0.22\u00A0с")} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val("40")}")
                    .Stat("Финальный удар", $"{DescriptionBlocks.Accent("1.21 × СИЛ")} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl("0.5\u00A0с")} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val("360")}")
                    .Note("Все удары клона без LVL; финальный удар двумя ладонями толкает врага к Ли Шувэню и может вбить в стену.")
                    .ToString(),
                LiShuwenTalents.TwinBarge => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/li_shuwen_e", "Сокрушающее плечо")
                    .Summary("«Сокрушающее плечо» (E) призывает клона зеркально за ближайшим врагом на линии рывка (или на противоположном конце, сквозь препятствия), который сталкивается с целью одновременно с Ли Шувэнем.")
                    .Stat("Удар клона", $"{DescriptionBlocks.Val("LVL 2")} · {DescriptionBlocks.Accent("1.21 × СИЛ")}")
                    .Stat("Сжатие между ними", $"{DescriptionBlocks.Accent("+1.1 × СИЛ")} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl("1.0\u00A0с")} {DescriptionBlocks.Muted("(удар о стену и в спину)")}")
                    .Note("Клон появляется и проходит сквозь стены; сжатие гасит отбрасывание, засчитывается как удар в спину и усиливается талантом «Сокрушение о стену».")
                    .ToString(),
                LiShuwenTalents.PhantomAssault => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/li_shuwen_r", "Удар без второго шанса")
                    .Summary("«Удар без второго шанса» (R) можно применять в точку: Ли Шувэнь бросает очки и при попадании сразу начинает серию из 6 ударов.")
                    .Stat("Бросок очков", $"снаряд {DescriptionBlocks.Val("LVL 1")} · дальность {DescriptionBlocks.Val("1100")} · быстрее на {DescriptionBlocks.Guard("+35%")}")
                    .Stat("Ослепление", $"{DescriptionBlocks.Ctrl("−30%")} обзора за удар на {DescriptionBlocks.Val("2\u00A0с")} {DescriptionBlocks.Muted("(вплоть до полной слепоты)")}")
                    .Note("Во время серии ударов в Ли Шувэня попадают только направленные в цель способности.")
                    .ToString(),
                LiShuwenTalents.GhostLunge => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/li_shuwen_q", "Без второго удара")
                    .Summary("«Без второго удара» (Q) проходит сквозь стены и здания и оглушает цель, а метка «Шага к цели» (Q2) становится неразвеиваемой и раскрывает врага.")
                    .Stat("Оглушение Q", $"{DescriptionBlocks.Ctrl("0.25–0.9\u00A0с")} {DescriptionBlocks.Muted("(зависит от заряда)")}")
                    .Stat("Окно рекаста Q2", $"{DescriptionBlocks.Val("1.5\u00A0с")} {DescriptionBlocks.Muted("(вместо 1.0\u00A0с) · обзор сквозь стены и невидимость")}")
                    .ToString(),
                LiShuwenTalents.LethalShadow => DescriptionBlocks.Create()
                    .Summary("Переводит Ли Шувэня в агрессивный «Путь разрушения»: чистый урон, удары в спину и мобильность за счёт отказа от защиты и лечения.")
                    .TalentPoints("red", "ПУТЬ РАЗРУШЕНИЯ (D)", "Hud/li_shuwen_d_destruction",
                        $"Убирает шкалу Гармонии, маг. защита снижена до {DescriptionBlocks.Val("0%")}.",
                        $"Разрушение: до {DescriptionBlocks.Val("+15")} ко всем атрибутам, {DescriptionBlocks.Val("+2")} скорости за очко, {DescriptionBlocks.Ctrl("+100%")} входящего урона; ускоряет рывок D и клона F до {DescriptionBlocks.Accent("×2")}.",
                        $"Вместо лечения в медитации — рывок по атаке-перемещению на {DescriptionBlocks.Val("500")} после попадания способностью {DescriptionBlocks.Muted("(кроме G)")} или применения F {DescriptionBlocks.Muted("(при 100% проходит сквозь здания)")}.",
                        $"Ослабление: {DescriptionBlocks.Val("1")} стак за {DescriptionBlocks.Val("2%")} макс. HP {DescriptionBlocks.Muted("(10\u00A0с, до 50; без усиления отбрасывания)")} — {DescriptionBlocks.Accent("+1%")} входящего урона, {DescriptionBlocks.Ctrl("−1%")} бега и поворота {DescriptionBlocks.Muted("(до 50%)")}.")
                    .TalentPoints("red", "ВСЕ СПОСОБНОСТИ", null,
                        $"Способности с уровнем (кроме G) становятся {DescriptionBlocks.Val("LVL 1")} {DescriptionBlocks.Muted("(комбо G сохраняет LVL 3; способности без LVL остаются без уровня)")}.",
                        $"Весь урон становится {DescriptionBlocks.Accent("чистым")}; удары в спину наносят {DescriptionBlocks.Accent("×2")} {DescriptionBlocks.Muted("(T и R — ×1.5)")}.")
                    .TalentPoints("red", "F · ТЕНЕВОЙ ДВОЙНИК", "Hud/li_shuwen_f_destruction",
                        $"Активно: подготовка {DescriptionBlocks.Val("0\u00A0с")} · КД {DescriptionBlocks.Val("20\u00A0с")} · {DescriptionBlocks.Val("LVL 1")} · невидимость {DescriptionBlocks.Guard("3\u00A0с")} {DescriptionBlocks.Muted("(заряжает рывок D)")}.",
                        $"Клон сквозь препятствия до {DescriptionBlocks.Val("950")}: {DescriptionBlocks.Accent("1.1 × ЛОВ")} {DescriptionBlocks.Muted("(чист., не снимает невидимость)")}.",
                        $"Контроль: перемешивание кнопок {DescriptionBlocks.Ctrl("1.5\u00A0с")} · слепота {DescriptionBlocks.Ctrl("2.5\u00A0с")} · замедление до {DescriptionBlocks.Ctrl("90%")} {DescriptionBlocks.Muted("(пробег от 25%, спад 1\u00A0с)")}.")
                    .TalentPoints("red", "Q · БЕЗ ВТОРОГО УДАРА / Q2", "Hud/li_shuwen_q",
                        "Враги не видят область обзора во время зарядки Q.",
                        "Q2 телепортирует прямо за спину цели.")
                    .TalentPoints("red", "T · ЦУНЬ ЦЗИНЬ", "Hud/li_shuwen_t",
                        $"Урон в спину {DescriptionBlocks.Accent("×1.5")}.",
                        "При попадании первым ударом вплотную (≤ 150) вся серия из 4 ударов поражает цель на любой дистанции; на расстоянии срабатывает обычная волна.")
                    .ToString(),
                LiShuwenTalents.GrandmasterFlow => DescriptionBlocks.Create()
                    .Summary("Переводит Ли Шувэня в контролирующий «Путь гармонии»: усиленная медитация, невидимость, сокращение перезарядок и контрстойка.")
                    .TalentPoints("red", "ПУТЬ ГАРМОНИИ (D)", "Hud/li_shuwen_d_harmony",
                        $"Убирает шкалу Разрушения; Гармония даёт до {DescriptionBlocks.Guard("+10%")} маг. защиты и {DescriptionBlocks.Guard("+100%")} эффективности лечения.",
                        $"Медитация вне обзора: {DescriptionBlocks.Guard("+67.5 HP/с")}, {DescriptionBlocks.Guard("+12.5")} Гармонии/с и {DescriptionBlocks.Val("−0.5\u00A0с/с")} КД всем способностям {DescriptionBlocks.Muted("(кроме G)")}.",
                        $"При {DescriptionBlocks.Val("100")} Гармонии: невидимость и {DescriptionBlocks.Guard("+50")} скорости {DescriptionBlocks.Muted("(раскрывается на 0.25\u00A0с при уроне; спадает на 50 или от G)")}.",
                        $"Попадание способностью {DescriptionBlocks.Muted("(включая G)")} режет её КД на {DescriptionBlocks.Val("1%")} от максимума за каждый стак ослабления на цели.",
                        $"Ослабление усилено до {DescriptionBlocks.Val("−1.5")} к статам и {DescriptionBlocks.Val("−0.5%")} маг. защиты {DescriptionBlocks.Muted("(до 100 стаков)")}; Q, Q2, W и E бьют в {DescriptionBlocks.Val("3")} удара.")
                    .TalentPoints("red", "ТЕНЕВОЙ ШАГ (D)", "Hud/li_shuwen_d_harmony",
                        $"Атака по врагу в радиусе {DescriptionBlocks.Val("450")} из медитации или вне его обзора {DescriptionBlocks.Muted("(до 5\u00A0с, КД 15\u00A0с)")} мгновенно переносит за спину.",
                        "Бесшумно ведёт за целью под маскировкой с сохранением медитации (скрыта полоска здоровья, нельзя выделить, защита от способностей по площади).",
                        "Сбивается получением урона; при истинном зрении цель видит Ли Шувэня, а следование замедляется.")
                    .TalentPoints("red", "F · ОТВЕТНЫЙ ПОТОК", "Hud/li_shuwen_f",
                        $"Контрстойка {DescriptionBlocks.Guard("1\u00A0с")} {DescriptionBlocks.Muted($"(подготовка 0\u00A0с, КД 30\u00A0с, LVL 2, порог ≥ 50 за удар или ≥ {DescriptionBlocks.Num(LiShuwenF.DefaultProcAccumulatedDamage, "0")} суммарно)")}: гасит решающий вражеский удар и даёт {DescriptionBlocks.Guard("+100")} Гармонии.",
                        $"Перенос за спину: контрудар {DescriptionBlocks.Accent("1.38 × ЛОВ")} {DescriptionBlocks.Muted("(заморозка 0.6\u00A0с)")}, отталкивание {DescriptionBlocks.Accent("1.92 × ЛОВ")}.",
                        $"Вихревое торнадо на {DescriptionBlocks.Val("1.8\u00A0с")}: {DescriptionBlocks.Accent("2.2 × ЛОВ")}.")
                    .TalentPoints("red", "Q · БЕЗ ВТОРОГО УДАРА", "Hud/li_shuwen_q",
                        "Во время зарядки и рывка защищён от способностей по площади (попадают только направленные в цель).")
                    .TalentPoints("red", "T · ЦУНЬ ЦЗИНЬ", "Hud/li_shuwen_t",
                        "Невосприимчивость к обычным оглушениям на всё время действия.",
                        $"Во время подготовки поле перед героем замедляет врагов на {DescriptionBlocks.Guard("25% + Гармония")} {DescriptionBlocks.Muted("(до 95%)")}.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
