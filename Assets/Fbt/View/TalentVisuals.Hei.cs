using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float HeiMaskSpan = 0.90f;
        const float HeiMaskCenterY = 0.500f;
        const float HeiMaskH = 0.890f;
        const float HeiMaskTopY = 0.055f;

        // Right-half outer porcelain mask contour in isotropic mask-height units (dx >= 0, dy in 0..1);
        // traced from Hei's Darker than Black mask proportions (smoothly rounded temples and convex oval chin).
        static readonly (float dx, float dy)[] HeiMaskHalfProfile =
        {
            (0.000f, 0.000f),
            (0.092f, 0.005f),
            (0.184f, 0.017f),
            (0.264f, 0.040f),
            (0.324f, 0.078f),
            (0.362f, 0.130f),
            (0.382f, 0.190f),
            (0.391f, 0.258f),
            (0.392f, 0.330f),
            (0.387f, 0.402f),
            (0.378f, 0.474f),
            (0.364f, 0.545f),
            (0.344f, 0.615f),
            (0.316f, 0.682f),
            (0.278f, 0.746f),
            (0.232f, 0.806f),
            (0.180f, 0.862f),
            (0.126f, 0.912f),
            (0.078f, 0.955f),
            (0.044f, 0.984f),
            (0.018f, 0.997f),
            (0.000f, 1.000f),
        };

        // Precomputed seamless unified mask, 3D ceramic shading volumes, iconic cobalt lightning bolt, crimson smile, and almond eyes.
        static readonly Vector2[] HeiMaskUnified = BuildHeiMaskUnified();
        static readonly Vector2[] HeiMaskInnerDome = BuildHeiMaskScaled(0.89f, 0.92f, 0.010f);
        static readonly Vector2[] HeiMaskCenterGlow = BuildHeiMaskScaled(0.68f, 0.74f, 0.028f);
        static readonly Vector2[] HeiMaskLeftRimShadow = BuildHeiMaskSideShadow(left: true);
        static readonly Vector2[] HeiMaskRightRimShadow = BuildHeiMaskSideShadow(left: false);
        static readonly Vector2[] HeiMaskChinShadow = BuildHeiMaskChinShadow();
        static readonly Vector2[] HeiMaskRightGloss = BuildHeiGlossRibbon(new[]
        {
            (-0.275f, 0.075f), (-0.332f, 0.130f), (-0.352f, 0.218f), (-0.342f, 0.312f),
            (-0.302f, 0.306f), (-0.308f, 0.216f), (-0.288f, 0.140f), (-0.236f, 0.090f),
        }, mirrorRight: true);
        static readonly Vector2[] HeiMaskLeftGloss = BuildHeiGlossRibbon(new[]
        {
            (-0.326f, 0.118f), (-0.354f, 0.195f), (-0.356f, 0.286f),
            (-0.336f, 0.282f), (-0.334f, 0.200f), (-0.306f, 0.132f),
        });
        static readonly Vector2[] HeiMaskCheekGlossRight = BuildHeiGlossRibbon(new[]
        {
            (0.282f, 0.492f), (0.328f, 0.506f), (0.306f, 0.625f), (0.242f, 0.714f),
            (0.212f, 0.696f), (0.266f, 0.614f), (0.282f, 0.518f),
        });
        static readonly Vector2[] HeiMaskNoseRidge =
        {
            HeiMaskPt(0.000f, 0.345f),
            HeiMaskPt(0.022f, 0.440f),
            HeiMaskPt(0.026f, 0.565f),
            HeiMaskPt(0.000f, 0.640f),
            HeiMaskPt(-0.026f, 0.565f),
            HeiMaskPt(-0.022f, 0.440f),
        };

        // Six abutting left-half interactive mask plates (exact shared seams, mirrored across x = 0.5 for right half):
        // White 0..3: Upper Temple, Outer Cheekbone, Jawline, Chin (4..7 mirror X).
        // Yellow 8..9: Inner Forehead & Blue Lightning Bolt, Inner Cheek & Blue Fang (10..11 mirror X).
        static readonly Vector2[][] HeiWhitePolysLeft =
        {
            BuildHeiWhiteTempleLeft(),
            BuildHeiWhiteCheekLeft(),
            BuildHeiWhiteJawLeft(),
            BuildHeiWhiteChinLeft(),
        };
        static readonly Vector2[] HeiYellowForeheadLeft = BuildHeiYellowForeheadLeft();
        static readonly Vector2[] HeiYellowCheekLeft = BuildHeiYellowCheekLeft();

        // Iconic cobalt-blue Z-lightning bolt (upper forehead bolt over Yellow 8, lower cheek fang over Yellow 9).
        static readonly Vector2[] HeiBoltUpper =
        {
            HeiMaskPt(-0.145f, HeiMaskCrownY(0.145f)),
            HeiMaskPt(-0.105f, HeiMaskCrownY(0.105f)),
            HeiMaskPt(-0.068f, HeiMaskCrownY(0.068f)),
            HeiMaskPt(-0.062f, 0.215f),
            HeiMaskPt(-0.054f, 0.342f),
            HeiMaskPt(-0.236f, 0.282f),
            HeiMaskPt(-0.228f, 0.372f),
            HeiMaskPt(-0.268f, 0.372f),
            HeiMaskPt(-0.286f, 0.208f),
            HeiMaskPt(-0.118f, 0.256f),
        };
        static readonly Vector2[] HeiBoltUpperBevel =
        {
            HeiMaskPt(-0.078f, HeiMaskCrownY(0.078f) + 0.008f),
            HeiMaskPt(-0.071f, 0.215f),
            HeiMaskPt(-0.064f, 0.326f),
            HeiMaskPt(-0.246f, 0.267f),
            HeiMaskPt(-0.275f, 0.223f),
        };
        static readonly Vector2[] HeiBoltUpperStemSheen =
        {
            HeiMaskPt(-0.106f, HeiMaskCrownY(0.106f) + 0.006f),
            HeiMaskPt(-0.078f, HeiMaskCrownY(0.078f) + 0.006f),
            HeiMaskPt(-0.072f, 0.242f),
            HeiMaskPt(-0.095f, 0.248f),
        };
        static readonly Vector2[] HeiBoltLowerFang =
        {
            HeiMaskPt(-0.248f, 0.436f),
            HeiMaskPt(-0.216f, 0.438f),
            HeiMaskPt(-0.212f, 0.498f),
            HeiMaskPt(-0.205f, 0.564f),
            HeiMaskPt(-0.228f, 0.506f),
        };
        static readonly Vector2[] HeiBoltLowerBevel =
        {
            HeiMaskPt(-0.223f, 0.450f),
            HeiMaskPt(-0.216f, 0.500f),
            HeiMaskPt(-0.208f, 0.550f),
        };

        // Twin slanted obsidian almond eyes (Red 12 Left Eye, Red 13 Right Eye mirrored X).
        static readonly Vector2[] HeiEyeLeft =
        {
            HeiMaskPt(-0.092f, 0.434f),
            HeiMaskPt(-0.126f, 0.398f),
            HeiMaskPt(-0.168f, 0.371f),
            HeiMaskPt(-0.218f, 0.355f),
            HeiMaskPt(-0.272f, 0.349f),
            HeiMaskPt(-0.314f, 0.352f),
            HeiMaskPt(-0.340f, 0.362f),
            HeiMaskPt(-0.330f, 0.392f),
            HeiMaskPt(-0.308f, 0.422f),
            HeiMaskPt(-0.274f, 0.444f),
            HeiMaskPt(-0.228f, 0.456f),
            HeiMaskPt(-0.175f, 0.454f),
            HeiMaskPt(-0.130f, 0.446f),
        };
        static readonly Vector2[] HeiEyeCoreLeft =
        {
            HeiMaskPt(-0.138f, 0.424f),
            HeiMaskPt(-0.178f, 0.390f),
            HeiMaskPt(-0.230f, 0.376f),
            HeiMaskPt(-0.284f, 0.374f),
            HeiMaskPt(-0.306f, 0.382f),
            HeiMaskPt(-0.286f, 0.414f),
            HeiMaskPt(-0.236f, 0.432f),
            HeiMaskPt(-0.176f, 0.433f),
        };
        static readonly Vector2[] HeiEyeSheenLeft =
        {
            HeiMaskPt(-0.296f, 0.362f),
            HeiMaskPt(-0.242f, 0.363f),
            HeiMaskPt(-0.194f, 0.374f),
        };
        static readonly Vector2[] HeiEyeLowerCatchLeft =
        {
            HeiMaskPt(-0.320f, 0.425f),
            HeiMaskPt(-0.274f, 0.452f),
            HeiMaskPt(-0.224f, 0.464f),
            HeiMaskPt(-0.168f, 0.461f),
        };

        // Sleek glossy crimson lacquer smile across the lower mask.
        static readonly Vector2[] HeiSmilePoly =
        {
            HeiMaskPt(-0.216f, 0.764f),
            HeiMaskPt(-0.150f, 0.771f),
            HeiMaskPt(-0.080f, 0.777f),
            HeiMaskPt( 0.000f, 0.779f),
            HeiMaskPt( 0.080f, 0.777f),
            HeiMaskPt( 0.150f, 0.771f),
            HeiMaskPt( 0.216f, 0.764f),
            HeiMaskPt( 0.214f, 0.768f),
            HeiMaskPt( 0.150f, 0.783f),
            HeiMaskPt( 0.080f, 0.794f),
            HeiMaskPt( 0.000f, 0.798f),
            HeiMaskPt(-0.080f, 0.794f),
            HeiMaskPt(-0.150f, 0.783f),
            HeiMaskPt(-0.214f, 0.768f),
        };
        static readonly Vector2[] HeiSmileUpperGroove =
        {
            HeiMaskPt(-0.216f, 0.762f),
            HeiMaskPt(-0.150f, 0.769f),
            HeiMaskPt(-0.080f, 0.775f),
            HeiMaskPt( 0.000f, 0.777f),
            HeiMaskPt( 0.080f, 0.775f),
            HeiMaskPt( 0.150f, 0.769f),
            HeiMaskPt( 0.216f, 0.762f),
        };
        static readonly Vector2[] HeiSmileSheen =
        {
            HeiMaskPt(-0.152f, 0.780f),
            HeiMaskPt(-0.078f, 0.790f),
            HeiMaskPt( 0.000f, 0.793f),
            HeiMaskPt( 0.078f, 0.790f),
            HeiMaskPt( 0.152f, 0.780f),
        };

        // Palette: glossy ivory-white porcelain, electric cobalt-indigo aura & bolt lacquer, imperial gold inner plates,
        // obsidian almond eyes igniting to Contractor crimson, and scarlet smile lacquer.
        static readonly Color HeiAuraCobalt = new Color(0.18f, 0.46f, 0.98f, 1.00f);
        static readonly Color HeiGlowIce = new Color(0.64f, 0.86f, 1.00f, 1.00f);
        static readonly Color HeiGlowGold = new Color(0.96f, 0.72f, 0.18f, 1.00f);
        static readonly Color HeiGlowCrimson = new Color(0.95f, 0.20f, 0.24f, 1.00f);

        static readonly Color HeiPorcelainBase = new Color(0.89f, 0.90f, 0.93f, 1.00f);
        static readonly Color HeiPorcelainDome = new Color(0.95f, 0.96f, 0.98f, 0.72f);
        static readonly Color HeiPorcelainCenter = new Color(0.99f, 0.99f, 1.00f, 0.56f);
        static readonly Color HeiPorcelainRimShadow = new Color(0.62f, 0.65f, 0.74f, 0.34f);
        static readonly Color HeiPorcelainChinShadow = new Color(0.58f, 0.62f, 0.72f, 0.28f);
        static readonly Color HeiPorcelainGloss = new Color(1.00f, 1.00f, 1.00f, 0.50f);

        static readonly Color HeiWhiteHover = new Color(0.97f, 0.99f, 1.00f, 0.96f);
        static readonly Color HeiWhiteUnlocked = new Color(0.92f, 0.97f, 1.00f, 0.86f);
        static readonly Color HeiYellowHover = new Color(0.98f, 0.85f, 0.44f, 0.56f);
        static readonly Color HeiYellowUnlocked = new Color(0.95f, 0.78f, 0.28f, 0.42f);
        static readonly Color HeiRejectTint = new Color(0.92f, 0.24f, 0.26f, 0.82f);

        static readonly Color HeiBoltBase = new Color(0.05f, 0.28f, 0.74f, 1.00f);
        static readonly Color HeiBoltCharged = new Color(0.11f, 0.46f, 0.98f, 1.00f);
        static readonly Color HeiBoltBevelBase = new Color(0.28f, 0.58f, 0.98f, 0.82f);
        static readonly Color HeiBoltBevelCharged = new Color(0.74f, 0.92f, 1.00f, 0.96f);
        static readonly Color HeiBoltGroove = new Color(0.03f, 0.08f, 0.22f, 0.86f);

        static readonly Color HeiEyeObsidian = new Color(0.04f, 0.05f, 0.08f, 1.00f);
        static readonly Color HeiEyeHoverFill = new Color(0.58f, 0.09f, 0.14f, 1.00f);
        static readonly Color HeiEyeUnlockedFill = new Color(0.68f, 0.08f, 0.13f, 1.00f);
        static readonly Color HeiEyeUnlockedCore = new Color(0.98f, 0.28f, 0.26f, 0.90f);
        static readonly Color HeiEyeExcluded = new Color(0.22f, 0.22f, 0.26f, 1.00f);
        static readonly Color HeiEyeExcludedHover = new Color(0.30f, 0.26f, 0.30f, 1.00f);

        static readonly Color HeiSmileBase = new Color(0.78f, 0.08f, 0.12f, 1.00f);
        static readonly Color HeiSmileAwakened = new Color(0.90f, 0.12f, 0.16f, 1.00f);
        static readonly Color HeiSmileSheenColor = new Color(1.00f, 0.46f, 0.48f, 0.65f);

        // Post-factum constellation conduits cleanly woven around the eyes and crimson smile without cutting across them.
        static readonly Vector2[] HeiPath0To1 = { HeiMaskPt(-0.292f, 0.140f), HeiMaskPt(-0.362f, 0.340f), HeiMaskPt(-0.314f, 0.535f) };
        static readonly Vector2[] HeiPath1To2 = { HeiMaskPt(-0.314f, 0.535f), HeiMaskPt(-0.265f, 0.700f) };
        static readonly Vector2[] HeiPath2To3 = { HeiMaskPt(-0.265f, 0.700f), HeiMaskPt(-0.180f, 0.812f), HeiMaskPt(-0.080f, 0.878f) };
        static readonly Vector2[] HeiPath3To7 = { HeiMaskPt(-0.080f, 0.878f), HeiMaskPt(0.000f, 0.896f), HeiMaskPt(0.080f, 0.878f) };
        static readonly Vector2[] HeiPath0To8 = { HeiMaskPt(-0.292f, 0.140f), HeiMaskPt(-0.125f, 0.286f) };
        static readonly Vector2[] HeiPath8To10 = { HeiMaskPt(-0.125f, 0.286f), HeiMaskPt(0.000f, 0.256f), HeiMaskPt(0.125f, 0.286f) };
        static readonly Vector2[] HeiPath8To9 = { HeiMaskPt(-0.125f, 0.286f), HeiMaskPt(-0.056f, 0.440f), HeiMaskPt(-0.125f, 0.608f) };
        static readonly Vector2[] HeiPath9To11 = { HeiMaskPt(-0.125f, 0.608f), HeiMaskPt(0.000f, 0.652f), HeiMaskPt(0.125f, 0.608f) };
        static readonly Vector2[] HeiPath1To9 = { HeiMaskPt(-0.314f, 0.535f), HeiMaskPt(-0.125f, 0.608f) };
        static readonly Vector2[] HeiPath2To9 = { HeiMaskPt(-0.265f, 0.700f), HeiMaskPt(-0.125f, 0.608f) };
        static readonly Vector2[] HeiPath8To12 = { HeiMaskPt(-0.125f, 0.286f), HeiMaskPt(-0.218f, 0.408f) };
        static readonly Vector2[] HeiPath9To12 = { HeiMaskPt(-0.125f, 0.608f), HeiMaskPt(-0.218f, 0.408f) };

        static readonly EmblemConduit[] HeiConduits =
        {
            // Left outer porcelain arc & right symmetric mirror
            new EmblemConduit(0, 1, HeiPath0To1),
            new EmblemConduit(1, 2, HeiPath1To2),
            new EmblemConduit(2, 3, HeiPath2To3),
            new EmblemConduit(4, 5, HeiPath0To1, mirrorX: true),
            new EmblemConduit(5, 6, HeiPath1To2, mirrorX: true),
            new EmblemConduit(6, 7, HeiPath2To3, mirrorX: true),
            new EmblemConduit(3, 7, HeiPath3To7),
            // Inner facial bridges & nose-bridge electric threads (keeping crimson smile uncut)
            new EmblemConduit(0, 8, HeiPath0To8),
            new EmblemConduit(4, 10, HeiPath0To8, mirrorX: true),
            new EmblemConduit(8, 10, HeiPath8To10),
            new EmblemConduit(8, 9, HeiPath8To9),
            new EmblemConduit(10, 11, HeiPath8To9, mirrorX: true),
            new EmblemConduit(9, 11, HeiPath9To11),
            new EmblemConduit(1, 9, HeiPath1To9),
            new EmblemConduit(2, 9, HeiPath2To9),
            new EmblemConduit(5, 11, HeiPath1To9, mirrorX: true),
            new EmblemConduit(6, 11, HeiPath2To9, mirrorX: true),
            // Sleek twin inner-chevron links into Left & Right Red eyes
            new EmblemConduit(8, 12, HeiPath8To12),
            new EmblemConduit(9, 12, HeiPath9To12),
            new EmblemConduit(10, 13, HeiPath8To12, mirrorX: true),
            new EmblemConduit(11, 13, HeiPath9To12, mirrorX: true),
        };

        static EmblemSpace HeiSpace(float stageW, float stageH)
        {
            float scale = Mathf.Min(stageH * 0.94f, stageW * 0.86f) / HeiMaskSpan;
            return new EmblemSpace(stageW, stageH, scale, scale, HeiMaskCenterY, 500f);
        }

        static int HitTestHeiMask(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = HeiSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.12f || p.x > 0.88f || p.y < 0.03f || p.y > 0.97f) return -1;

            bool right = p.x >= 0.500f;

            // 1. Twin slanted almond eyes (Red 12 Left, Red 13 Right) checked first with slight expansion.
            if (PointInPolygonOrNear(p, HeiEyeLeft, right, 0.007f))
                return right ? HeiTalents.SkyReaper : HeiTalents.ShadowInfiltration;

            // 2. Exact polygon containment across all 12 abutting porcelain plates (zero cross-seam bleed).
            if (PointInPolygon(p, HeiYellowForeheadLeft, right))
                return right ? HeiTalents.PhantomStorm : HeiTalents.ShadowDouble;
            if (PointInPolygon(p, HeiYellowCheekLeft, right))
                return right ? HeiTalents.DaggerNetwork : HeiTalents.FakeDeath;
            for (int k = 0; k < HeiWhitePolysLeft.Length; k++)
                if (PointInPolygon(p, HeiWhitePolysLeft[k], right))
                    return right ? 4 + k : k;

            // 3. Slight outer mask contour forgiveness so hovering the outer porcelain edge stays responsive.
            if (PointInPolygonOrNear(p, HeiYellowForeheadLeft, right, 0.008f))
                return right ? HeiTalents.PhantomStorm : HeiTalents.ShadowDouble;
            if (PointInPolygonOrNear(p, HeiYellowCheekLeft, right, 0.008f))
                return right ? HeiTalents.DaggerNetwork : HeiTalents.FakeDeath;
            for (int k = 0; k < HeiWhitePolysLeft.Length; k++)
                if (PointInPolygonOrNear(p, HeiWhitePolysLeft[k], right, 0.009f))
                    return right ? 4 + k : k;

            return HitTestNearestAnchor(p, TalentCatalog.HeiTree, 0.024f);
        }

        static void DrawHeiMaskStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = HeiSpace(rect.width, rect.height);
            float scale = space.ScaleNorm;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.Hei, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Electric cobalt Contractor aura behind the unified porcelain mask + active outer rim glows.
            DrawEmblemPolygonGlow(p, space, HeiMaskUnified, false, 1.10f, HeiAuraCobalt);
            for (int i = 0; i < 8; i++)
            {
                var s = states[i];
                if (!s.Rejected && !s.Unlocked && !s.Hovered) continue;
                Color tint = s.Rejected ? HeiGlowCrimson : HeiGlowIce;
                float boost = s.Rejected ? 1.75f : s.Hovered ? 1.45f : 1.10f;
                DrawEmblemPolygonGlow(p, space, HeiWhitePolysLeft[i & 3], i >= 4, boost, tint);
            }

            // 2. Seamless sculpted 3D glossy white porcelain base shell (zero internal seams when idle).
            FillEmblemPolygon(p, space, HeiMaskUnified, false, HeiPorcelainBase);
            FillEmblemPolygon(p, space, HeiMaskLeftRimShadow, false, HeiPorcelainRimShadow);
            FillEmblemPolygon(p, space, HeiMaskRightRimShadow, false, HeiPorcelainRimShadow);
            FillEmblemPolygon(p, space, HeiMaskChinShadow, false, HeiPorcelainChinShadow);
            FillEmblemPolygon(p, space, HeiMaskInnerDome, false, HeiPorcelainDome);
            FillEmblemPolygon(p, space, HeiMaskCenterGlow, false, HeiPorcelainCenter);
            FillEmblemPolygon(p, space, HeiMaskNoseRidge, false, new Color(1.00f, 1.00f, 1.00f, 0.24f));

            // 3. Active White porcelain plate overlays (unlocked pass, then hovered/rejected focus pass).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int i = 0; i < 8; i++)
                    DrawHeiWhiteOverlay(p, space, HeiWhitePolysLeft[i & 3], i >= 4, states[i], focusPass, scale);
            }

            // 4. Active Yellow inner facial plate overlays (unlocked pass, then focus pass).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                DrawHeiYellowOverlay(p, space, HeiYellowForeheadLeft, false, states[HeiTalents.ShadowDouble], focusPass, scale);
                DrawHeiYellowOverlay(p, space, HeiYellowCheekLeft, false, states[HeiTalents.FakeDeath], focusPass, scale);
                DrawHeiYellowOverlay(p, space, HeiYellowForeheadLeft, true, states[HeiTalents.PhantomStorm], focusPass, scale);
                DrawHeiYellowOverlay(p, space, HeiYellowCheekLeft, true, states[HeiTalents.DaggerNetwork], focusPass, scale);
            }

            // 5. Ceramic gloss specular reflections lightly glazing the curved temples & right cheekbone.
            FillEmblemPolygon(p, space, HeiMaskRightGloss, false, HeiPorcelainGloss);
            FillEmblemPolygon(p, space, HeiMaskLeftGloss, false, new Color(1.00f, 1.00f, 1.00f, 0.36f));
            FillEmblemPolygon(p, space, HeiMaskCheekGlossRight, false, new Color(1.00f, 1.00f, 1.00f, 0.34f));

            // 6. Iconic raised cobalt-blue Z-lightning bolt & lower cheek fang (drawn crisply over porcelain plates).
            DrawHeiBoltSegment(p, space, HeiBoltUpper, HeiBoltUpperBevel, HeiBoltUpperStemSheen, states[HeiTalents.ShadowDouble], scale);
            DrawHeiBoltSegment(p, space, HeiBoltLowerFang, HeiBoltLowerBevel, null, states[HeiTalents.FakeDeath], scale);

            // 7. Sleek glossy crimson lacquer smile across the lower mask.
            bool anyRedUnlocked = states[HeiTalents.ShadowInfiltration].Unlocked || states[HeiTalents.SkyReaper].Unlocked;
            if (anyRedUnlocked)
                DrawEmblemPolygonGlow(p, space, HeiSmilePoly, false, 0.72f, HeiGlowCrimson);
            StrokeEmblemPath(p, space, HeiSmileUpperGroove, false, new Color(0.24f, 0.08f, 0.12f, 0.44f), 1.6f * scale);
            FillEmblemPolygon(p, space, HeiSmilePoly, false, anyRedUnlocked ? HeiSmileAwakened : HeiSmileBase);
            StrokeEmblemPath(p, space, HeiSmileSheen, false, HeiSmileSheenColor, 1.25f * scale);

            // 8. Crisp porcelain outer contour hairline & twin slanted obsidian/crimson almond eyes on top.
            StrokeEmblemPolygon(p, space, HeiMaskUnified, false, new Color(0.86f, 0.91f, 0.99f, 0.56f), 1.55f * scale);
            DrawHeiEye(p, space, false, states[HeiTalents.ShadowInfiltration], scale);
            DrawHeiEye(p, space, true, states[HeiTalents.SkyReaper], scale);

            // 9. Post-factum constellation conduits (contrast-backed over bright porcelain) & diamond gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Hei, HeiConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.Hei, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.2f, backingAlpha: 0.90f);
            }
        }

        static void DrawHeiWhiteOverlay(
            Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, EmblemPartState s, bool focusPass, float scale)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? HeiRejectTint
                : s.Unlocked ? HeiWhiteUnlocked
                : HeiWhiteHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            if (s.Rejected)
            {
                StrokeEmblemPolygon(p, space, poly, mirrorX, new Color(1.00f, 0.48f, 0.46f, 0.98f), 2.2f * scale);
                return;
            }
            // Dual cool-slate bevel + electric ice contour keeps awakened white plates crisp over white porcelain.
            StrokeEmblemPolygon(p, space, poly, mirrorX, new Color(0.14f, 0.24f, 0.44f, s.Hovered ? 0.72f : 0.44f), (s.Hovered ? 3.1f : 2.1f) * scale);
            StrokeEmblemPolygon(p, space, poly, mirrorX, s.Hovered ? new Color(0.76f, 0.92f, 1.00f, 0.98f) : new Color(0.64f, 0.84f, 1.00f, 0.84f), (s.Hovered ? 1.65f : 1.15f) * scale);
        }

        static void DrawHeiYellowOverlay(
            Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, EmblemPartState s, bool focusPass, float scale)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color glowTint = s.Rejected ? HeiGlowCrimson : HeiGlowGold;
            float glowBoost = s.Rejected ? 1.45f : s.Hovered ? 1.15f : 0.85f;
            DrawEmblemPolygonGlow(p, space, poly, mirrorX, glowBoost, glowTint);

            Color fill = s.Rejected ? HeiRejectTint
                : s.Unlocked ? HeiYellowUnlocked
                : HeiYellowHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            if (s.Rejected)
            {
                StrokeEmblemPolygon(p, space, poly, mirrorX, new Color(1.00f, 0.48f, 0.46f, 0.98f), 2.2f * scale);
                return;
            }
            StrokeEmblemPolygon(p, space, poly, mirrorX, new Color(0.56f, 0.36f, 0.06f, s.Hovered ? 0.80f : 0.62f), (s.Hovered ? 3.2f : 2.3f) * scale);
            StrokeEmblemPolygon(p, space, poly, mirrorX, s.Hovered ? new Color(1.00f, 0.94f, 0.64f, 0.98f) : new Color(0.98f, 0.82f, 0.36f, 0.92f), (s.Hovered ? 1.85f : 1.35f) * scale);
        }

        static void DrawHeiBoltSegment(
            Painter2D p, in EmblemSpace space, Vector2[] body, Vector2[] bevelLine, Vector2[] sheenPoly, EmblemPartState s, float scale)
        {
            bool charged = !s.Rejected && (s.Unlocked || s.Hovered);
            if (charged)
                DrawEmblemPolygonGlow(p, space, body, false, s.Hovered ? 1.05f : 0.75f, new Color(0.28f, 0.66f, 1.00f, 1.00f));

            Color fill = s.Rejected ? new Color(0.76f, 0.16f, 0.22f, 1.00f)
                : charged ? HeiBoltCharged
                : HeiBoltBase;
            FillEmblemPolygon(p, space, body, false, fill);
            if (sheenPoly != null)
                FillEmblemPolygon(p, space, sheenPoly, false, new Color(0.36f, 0.68f, 1.00f, charged ? 0.44f : 0.28f));

            Color bevelCol = s.Rejected ? new Color(1.00f, 0.62f, 0.60f, 0.85f)
                : charged ? HeiBoltBevelCharged
                : HeiBoltBevelBase;
            StrokeEmblemPath(p, space, bevelLine, false, bevelCol, (charged ? 2.0f : 1.55f) * scale);

            Color outlineCol = s.Rejected ? new Color(1.00f, 0.54f, 0.52f, 0.96f)
                : s.Hovered ? new Color(1.00f, 0.96f, 0.78f, 0.92f)
                : HeiBoltGroove;
            float outlineW = (s.Hovered || s.Rejected ? 1.9f : 1.45f) * scale;
            StrokeEmblemPolygon(p, space, body, false, outlineCol, outlineW);
        }

        static void DrawHeiEye(Painter2D p, in EmblemSpace space, bool mirrorX, EmblemPartState s, float scale)
        {
            if (s.Unlocked || s.Hovered || s.Rejected)
            {
                float boost = s.Rejected ? 1.90f
                    : s.Excluded ? 0.35f
                    : s.Unlocked ? 1.85f
                    : 1.55f;
                DrawEmblemPolygonGlow(p, space, HeiEyeLeft, mirrorX, boost, HeiGlowCrimson);
            }

            // Subtle recessed porcelain lower-eyelid catchlight + dark socket bevel.
            StrokeEmblemPath(p, space, HeiEyeLowerCatchLeft, mirrorX, new Color(1.00f, 1.00f, 1.00f, 0.58f), 1.6f * scale);
            StrokeEmblemPolygon(p, space, HeiEyeLeft, mirrorX, new Color(0.14f, 0.16f, 0.22f, 0.68f), 3.0f * scale);

            Color fill = s.Rejected ? HeiRejectTint
                : s.Excluded ? (s.Hovered ? HeiEyeExcludedHover : HeiEyeExcluded)
                : s.Unlocked ? HeiEyeUnlockedFill
                : s.Hovered ? HeiEyeHoverFill
                : HeiEyeObsidian;
            FillEmblemPolygon(p, space, HeiEyeLeft, mirrorX, fill);

            if (!s.Excluded && !s.Rejected)
            {
                if (s.Unlocked)
                {
                    FillEmblemPolygon(p, space, HeiEyeCoreLeft, mirrorX, HeiEyeUnlockedCore);
                    StrokeEmblemPath(p, space, HeiEyeSheenLeft, mirrorX, new Color(1.00f, 0.80f, 0.74f, 0.56f), 2.0f * scale);
                }
                else if (s.Hovered)
                {
                    FillEmblemPolygon(p, space, HeiEyeCoreLeft, mirrorX, new Color(0.92f, 0.24f, 0.24f, 0.72f));
                    StrokeEmblemPath(p, space, HeiEyeSheenLeft, mirrorX, new Color(1.00f, 0.76f, 0.72f, 0.42f), 1.9f * scale);
                }
                else
                {
                    // Sleek obsidian glass reflection keeps idle/preview eyes authentically jet-black.
                    StrokeEmblemPath(p, space, HeiEyeSheenLeft, mirrorX, new Color(0.54f, 0.62f, 0.78f, 0.30f), 2.1f * scale);
                }
            }

            Color rim = s.Rejected ? new Color(1.00f, 0.52f, 0.50f, 0.98f)
                : s.Excluded ? new Color(0.56f, 0.34f, 0.36f, s.Hovered ? 0.78f : 0.52f)
                : s.Hovered ? new Color(1.00f, 0.86f, 0.82f, 0.98f)
                : s.Unlocked ? new Color(1.00f, 0.58f, 0.56f, 0.96f)
                : s.Available ? new Color(0.54f, 0.16f, 0.20f, 0.72f)
                : new Color(0.22f, 0.24f, 0.32f, 0.72f);
            float rw = (s.Hovered || s.Rejected ? 2.5f : s.Unlocked ? 2.1f : 1.35f) * scale;
            StrokeEmblemPolygon(p, space, HeiEyeLeft, mirrorX, rim, rw);
        }

        // --- Static Hei mask polygon & profile builders ---

        static Vector2 HeiMaskPt(float dx, float dy) =>
            new Vector2(0.500f + dx * HeiMaskH, HeiMaskTopY + dy * HeiMaskH);

        static float HeiMaskEdgeX(float dy)
        {
            if (dy <= 0f) return 0f;
            if (dy >= 1f) return 0f;
            for (int i = 1; i < HeiMaskHalfProfile.Length; i++)
            {
                var a = HeiMaskHalfProfile[i - 1];
                var b = HeiMaskHalfProfile[i];
                if (dy <= b.dy)
                {
                    float t = (dy - a.dy) / Mathf.Max(1e-5f, b.dy - a.dy);
                    return Mathf.Lerp(a.dx, b.dx, t);
                }
            }
            return 0f;
        }

        static float HeiMaskCrownY(float absDx)
        {
            if (absDx <= 0f) return 0f;
            for (int i = 1; i < HeiMaskHalfProfile.Length; i++)
            {
                var a = HeiMaskHalfProfile[i - 1];
                var b = HeiMaskHalfProfile[i];
                if (absDx <= b.dx)
                {
                    float t = (absDx - a.dx) / Mathf.Max(1e-5f, b.dx - a.dx);
                    return Mathf.Lerp(a.dy, b.dy, t);
                }
                if (b.dx < a.dx) break;
            }
            return 0.260f;
        }

        static void AppendHeiLeftOutlineDown(List<Vector2> pts, float dyStart, float dyEnd)
        {
            pts.Add(HeiMaskPt(-HeiMaskEdgeX(dyStart), dyStart));
            for (int i = 1; i < HeiMaskHalfProfile.Length - 1; i++)
            {
                float py = HeiMaskHalfProfile[i].dy;
                if (py > dyStart + 1e-4f && py < dyEnd - 1e-4f)
                    pts.Add(HeiMaskPt(-HeiMaskHalfProfile[i].dx, py));
            }
            pts.Add(HeiMaskPt(-HeiMaskEdgeX(dyEnd), dyEnd));
        }

        static Vector2[] BuildHeiMaskUnified()
        {
            var pts = new List<Vector2>(HeiMaskHalfProfile.Length * 2 - 2);
            for (int i = 0; i < HeiMaskHalfProfile.Length; i++)
                pts.Add(HeiMaskPt(HeiMaskHalfProfile[i].dx, HeiMaskHalfProfile[i].dy));
            for (int i = HeiMaskHalfProfile.Length - 2; i >= 1; i--)
                pts.Add(HeiMaskPt(-HeiMaskHalfProfile[i].dx, HeiMaskHalfProfile[i].dy));
            return pts.ToArray();
        }

        static Vector2[] BuildHeiMaskScaled(float sx, float sy, float yOffset)
        {
            var pts = new List<Vector2>(HeiMaskHalfProfile.Length * 2 - 2);
            const float cy = 0.46f;
            for (int i = 0; i < HeiMaskHalfProfile.Length; i++)
                pts.Add(HeiMaskPt(HeiMaskHalfProfile[i].dx * sx, cy + (HeiMaskHalfProfile[i].dy - cy) * sy + yOffset));
            for (int i = HeiMaskHalfProfile.Length - 2; i >= 1; i--)
                pts.Add(HeiMaskPt(-HeiMaskHalfProfile[i].dx * sx, cy + (HeiMaskHalfProfile[i].dy - cy) * sy + yOffset));
            return pts.ToArray();
        }

        static Vector2[] BuildHeiMaskSideShadow(bool left)
        {
            float sign = left ? -1f : 1f;
            var pts = new List<Vector2>(32);
            for (int i = 2; i <= HeiMaskHalfProfile.Length - 3; i++)
                pts.Add(HeiMaskPt(sign * HeiMaskHalfProfile[i].dx, HeiMaskHalfProfile[i].dy));
            for (int i = HeiMaskHalfProfile.Length - 3; i >= 2; i--)
                pts.Add(HeiMaskPt(sign * (HeiMaskHalfProfile[i].dx * 0.855f), HeiMaskHalfProfile[i].dy));
            return pts.ToArray();
        }

        static Vector2[] BuildHeiMaskChinShadow()
        {
            var pts = new List<Vector2>(24);
            for (int i = 14; i < HeiMaskHalfProfile.Length; i++)
                pts.Add(HeiMaskPt(HeiMaskHalfProfile[i].dx, HeiMaskHalfProfile[i].dy));
            for (int i = HeiMaskHalfProfile.Length - 2; i >= 14; i--)
                pts.Add(HeiMaskPt(-HeiMaskHalfProfile[i].dx, HeiMaskHalfProfile[i].dy));
            pts.Add(HeiMaskPt(-0.185f, 0.815f));
            pts.Add(HeiMaskPt(-0.085f, 0.885f));
            pts.Add(HeiMaskPt( 0.000f, 0.908f));
            pts.Add(HeiMaskPt( 0.085f, 0.885f));
            pts.Add(HeiMaskPt( 0.185f, 0.815f));
            return pts.ToArray();
        }

        static Vector2[] BuildHeiGlossRibbon((float dx, float dy)[] raw, bool mirrorRight = false)
        {
            var pts = new Vector2[raw.Length];
            float sign = mirrorRight ? -1f : 1f;
            for (int i = 0; i < raw.Length; i++)
                pts[i] = HeiMaskPt(raw[i].dx * sign, raw[i].dy);
            return pts;
        }

        // White 0 (Left Upper Temple): sweeps along the outer crown & temple down to eye-outer cut.
        static Vector2[] BuildHeiWhiteTempleLeft()
        {
            float topSplitY = HeiMaskCrownY(0.185f);
            var pts = new List<Vector2>(20);
            AppendHeiLeftOutlineDown(pts, topSplitY, 0.400f);
            pts.Add(HeiMaskPt(-0.340f, 0.362f));
            pts.Add(HeiMaskPt(-0.308f, 0.290f));
            pts.Add(HeiMaskPt(-0.298f, 0.198f));
            pts.Add(HeiMaskPt(-0.220f, 0.125f));
            return pts.ToArray();
        }

        // White 1 (Outer-Left Cheekbone): hugs outer eye corner down to jawline split at dy = 0.625.
        static Vector2[] BuildHeiWhiteCheekLeft()
        {
            var pts = new List<Vector2>(16);
            AppendHeiLeftOutlineDown(pts, 0.400f, 0.625f);
            pts.Add(HeiMaskPt(-0.248f, 0.625f));
            pts.Add(HeiMaskPt(-0.264f, 0.545f));
            pts.Add(HeiMaskPt(-0.274f, 0.444f));
            pts.Add(HeiMaskPt(-0.220f, 0.408f));
            pts.Add(HeiMaskPt(-0.340f, 0.362f));
            return pts.ToArray();
        }

        // White 2 (Left Jawline): sits cleanly beside the left corner of the crimson smile.
        static Vector2[] BuildHeiWhiteJawLeft()
        {
            var pts = new List<Vector2>(14);
            AppendHeiLeftOutlineDown(pts, 0.625f, 0.790f);
            pts.Add(HeiMaskPt(-0.212f, 0.765f));
            pts.Add(HeiMaskPt(-0.248f, 0.625f));
            return pts.ToArray();
        }

        // White 3 (Left Chin): entire lower-left porcelain chin beneath the crimson smile.
        static Vector2[] BuildHeiWhiteChinLeft()
        {
            var pts = new List<Vector2>(16);
            AppendHeiLeftOutlineDown(pts, 0.790f, 1.000f);
            pts.Add(HeiMaskPt( 0.000f, 0.788f));
            pts.Add(HeiMaskPt(-0.080f, 0.785f));
            pts.Add(HeiMaskPt(-0.150f, 0.776f));
            pts.Add(HeiMaskPt(-0.212f, 0.765f));
            return pts.ToArray();
        }

        // Yellow 8 (Upper-Left Forehead & Cobalt Lightning Bolt): exact abutting crown/forehead panel.
        static Vector2[] BuildHeiYellowForeheadLeft()
        {
            float topSplitY = HeiMaskCrownY(0.185f);
            var pts = new List<Vector2>(16);
            pts.Add(HeiMaskPt(0.000f, 0.000f));
            for (int i = 1; i < HeiMaskHalfProfile.Length; i++)
            {
                if (HeiMaskHalfProfile[i].dy >= topSplitY - 1e-4f) break;
                pts.Add(HeiMaskPt(-HeiMaskHalfProfile[i].dx, HeiMaskHalfProfile[i].dy));
            }
            pts.Add(HeiMaskPt(-0.185f, topSplitY));
            pts.Add(HeiMaskPt(-0.220f, 0.125f));
            pts.Add(HeiMaskPt(-0.298f, 0.198f));
            pts.Add(HeiMaskPt(-0.308f, 0.290f));
            pts.Add(HeiMaskPt(-0.340f, 0.362f));
            pts.Add(HeiMaskPt(-0.220f, 0.408f));
            pts.Add(HeiMaskPt(-0.092f, 0.434f));
            pts.Add(HeiMaskPt( 0.000f, 0.425f));
            return pts.ToArray();
        }

        // Yellow 9 (Inner-Left Cheek & Lower Blue Fang): spans below the left eye down to the crimson smile.
        static Vector2[] BuildHeiYellowCheekLeft()
        {
            return new[]
            {
                HeiMaskPt( 0.000f, 0.425f),
                HeiMaskPt(-0.092f, 0.434f),
                HeiMaskPt(-0.220f, 0.408f),
                HeiMaskPt(-0.274f, 0.444f),
                HeiMaskPt(-0.264f, 0.545f),
                HeiMaskPt(-0.248f, 0.625f),
                HeiMaskPt(-0.212f, 0.765f),
                HeiMaskPt(-0.150f, 0.776f),
                HeiMaskPt(-0.080f, 0.785f),
                HeiMaskPt( 0.000f, 0.788f),
            };
        }

        static bool TryGetHeiTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                HeiTalents.ExtraWireCharge => "Запасная катушка",
                HeiTalents.ContractorAgility => "Хладнокровие жнеца",
                HeiTalents.BulletproofCoat => "Укреплённый плащ",
                HeiTalents.HighVoltageWire => "Высокое напряжение",
                HeiTalents.ShadowStep => "Шаг в тени",
                HeiTalents.ConductiveOverload => "Пробой изоляции",
                HeiTalents.SteelThreadMastery => "Тонкая паутина",
                HeiTalents.NightEyes => "Ночной хищник",
                HeiTalents.ShadowDouble => "Теневой двойник",
                HeiTalents.FakeDeath => "Притворная смерть",
                HeiTalents.PhantomStorm => "Неотвратимый шквал",
                HeiTalents.DaggerNetwork => "Сеть клинков",
                HeiTalents.ShadowInfiltration => "Тень Контрактора",
                HeiTalents.SkyReaper => "ГРОЗА ЧЛЕНОВ",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetHeiDescription(TalentNodeDef node, out string desc)
        {
            int clonePct = UnityEngine.Mathf.RoundToInt(HeiTalents.ShadowDoubleDamageRatio * 100f);
            int msPct = UnityEngine.Mathf.RoundToInt(HeiTalents.FakeDeathMoveSpeedBonusPercent);
            int stormSpeedPct = UnityEngine.Mathf.RoundToInt((HeiTalents.PhantomStormSpeedMultiplier - 1f) * 100f);
            int wireSlowPct = UnityEngine.Mathf.RoundToInt(HeiTalents.DaggerWireSlowPercent);
            int fSpeedPct = UnityEngine.Mathf.RoundToInt((HeiTalents.DaggerNetworkFSpeedMultiplier - 1f) * 100f);
            int nightRDmgPct = UnityEngine.Mathf.RoundToInt((HeiTalents.NightEyesRDamageMultiplier - 1f) * 100f);
            int surgeMs = UnityEngine.Mathf.RoundToInt(HeiTalents.ElectricPropSurgeMoveSpeed);
            float surgeDurBuffed = HeiTalents.ElectricPropSurgeDuration + HeiTalents.ConductiveOverloadPropSurgeDurationBonus;
            desc = node.Index switch
            {
                HeiTalents.ExtraWireCharge => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/hei_w", "Я вижу неотсосанные члены?!")
                    .Summary("Добавляет дополнительный заряд троса для «Я вижу неотсосанные члены?!» (W), расширяя манёвренность в воздухе и на земле.")
                    .Stat("Макс. зарядов W", $"{DescriptionBlocks.Guard($"+{HeiTalents.ExtraWireBonusWCharges}")} {DescriptionBlocks.Muted("(1 → 2 · до 3 с красным талантом W)")}")
                    .ToString(),
                HeiTalents.ContractorAgility => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает Ловкость Хэя, усиливая урон всех его способностей и скорость атак.")
                    .Stat("Ловкость", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ContractorAgilityBonus, "0")}")} {DescriptionBlocks.Muted("(68 → 78)")}")
                    .ToString(),
                HeiTalents.BulletproofCoat => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает максимальное здоровье и базовую скорость передвижения Хэя.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HeiTalents.BulletproofCoatMaxHealthBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2200)")}")
                    .Stat("Скорость передвижения", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HeiTalents.BulletproofCoatMoveSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(330 → 355)")}")
                    .ToString(),
                HeiTalents.HighVoltageWire => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/hei_q", "Стальной трос")
                    .Summary("Увеличивает дальность и силу замедления «Стального троса» (Q), а также усиливает удар брошенного врага о стены и препятствия от «Рывка троса» (Q2).")
                    .Stat("Дальность Q", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQRangeBonus, "0")}")} {DescriptionBlocks.Muted("(1150 → 1350)")}")
                    .Stat("Замедление разрядов Q", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQSlowBonus, "0")}%")} {DescriptionBlocks.Muted("(35% → 50%)")}")
                    .Stat("Удар о стену Q2", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.HighVoltageQ2WallBonusAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(HeiW.TowUnitWallBonusAgiMult, "0.##")} → +{DescriptionBlocks.Num(HeiW.TowUnitWallBonusAgiMult + HeiTalents.HighVoltageQ2WallBonusAgiMult, "0.##")} × ЛОВ)")}")
                    .ToString(),
                HeiTalents.ShadowStep => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/hei_e", "Теневой рывок")
                    .Summary("Увеличивает дистанцию «Теневого рывка» (E), расширяет зону выпада со спины и продлевает невидимость с окном атаки.")
                    .Stat("Дистанция рывка E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowStepDashDistanceBonus, "0")}")} {DescriptionBlocks.Muted("(520 → 650)")}")
                    .Stat("Радиус выпада E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowStepAmbushRadiusBonus, "0")}")} {DescriptionBlocks.Muted("(450 → 550)")}")
                    .Stat("Невидимость и окно E", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowStepDurationBonus, "0.#")}")} {DescriptionBlocks.Muted("(3.5 → 4.5\u00A0с)")}")
                    .ToString(),
                HeiTalents.ConductiveOverload => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/hei_t", "Прикосновение Контрактора")
                    .Summary("Усиливает дополнительный урон «Прикосновения Контрактора» (T) по проводящим целям и продлевает ускорение Хэя от наэлектризованных объектов карты и сети кинжалов.")
                    .Stat("Бонус по проводящей цели T", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.ConductiveOverloadTBonusAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"(+0.55 → +{DescriptionBlocks.Num(0.55f + HeiTalents.ConductiveOverloadTBonusAgiMult, "0.##")} × ЛОВ)")}")
                    .Stat("Импульс от объектов и сети", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ConductiveOverloadPropSurgeDurationBonus, "0.#")}")} к ускорению до {surgeMs} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeDuration, "0.#")} → {DescriptionBlocks.Sec(surgeDurBuffed, "0.#")})")}")
                    .ToString(),
                HeiTalents.SteelThreadMastery => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/hei_f", "Стальная паутина")
                    .Summary("Повышает урон замыкания «Стальной паутины» (F) и защищает Хэя круговым щитом во время плетения сети.")
                    .Stat("Урон замыкания F", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.SteelThreadFLockBonusAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"(1.15 → {DescriptionBlocks.Num(1.15f + HeiTalents.SteelThreadFLockBonusAgiMult, "0.##")} × ЛОВ)")}")
                    .Stat("Щит при плетении F", $"{DescriptionBlocks.Guard("LVL 1")} на {DescriptionBlocks.Val("360°")} {DescriptionBlocks.Muted("(действует до замыкания паутины)")}")
                    .ToString(),
                HeiTalents.NightEyes => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/hei_r", "Шквал Чёрного Жнеца")
                    .Summary("Расширяет базовый радиус обзора Хэя и усиливает урон всех ударов «Шквала Чёрного Жнеца» (R).")
                    .Stat("Радиус обзора", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(HeiTalents.NightEyesVisionBonus, "0")}")} {DescriptionBlocks.Muted("(1100 → 1350)")}")
                    .Stat("Урон R", $"{DescriptionBlocks.Accent($"+{nightRDmgPct}%")} ко всем ударам шквала, финальному разрезу и выходу из тени")
                    .ToString(),
                HeiTalents.ShadowDouble => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/hei_e", "Теневой рывок")
                    .AbilityIcon("Q", "Hud/hei_q", "Стальной трос")
                    .Summary("Усиливает «Теневой рывок» (E) и «Стальной трос» (Q): даёт второй рывок E, 2 заряда и усиление Q, электризует проводящие уличные объекты рядом с Хэем во время бега и рывка под E и добавляет теневого клона при выпаде со спины.")
                    .Stat("Усиление Q", $"{DescriptionBlocks.Guard("2 заряда")} · урон Q и рывка Q2 {DescriptionBlocks.Accent($"+{UnityEngine.Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f)}%")} · длительность троса {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowDoubleQTetherDurationBonus, "0.#")}")} {DescriptionBlocks.Muted("(3.0 → 4.0\u00A0с)")}")
                    .Stat("Электризация объектов", $"при беге и рывке под E · радиус касания {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyRadius, "0"))} · длительность {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyDuration, "0.#")} · разряд {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyAgiMult, "0.##")} × ЛОВ")} и {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyStun, "0.##")}")}")
                    .Stat("Встречный клон", $"{DescriptionBlocks.Accent($"{clonePct}%")} от урона выпада E с противоположной стороны цели")
                    .TalentPoints("yellow", "ТЕНЕВОЙ ДВОЙНИК (E + Q)", "Hud/hei_e",
                        $"Открывает второй рывок {DescriptionBlocks.Val("E")} в течение окна выпада {DescriptionBlocks.Muted("(второй рывок останавливается о здания)")}.",
                        $"Даёт «Стальному тросу» ({DescriptionBlocks.Val("Q")}) {DescriptionBlocks.Guard("2 заряда")}, повышает урон Q и рывка Q2 на {DescriptionBlocks.Accent($"+{UnityEngine.Mathf.RoundToInt((HeiTalents.ShadowDoubleQDamageMult - 1f) * 100f)}%")} и продлевает удержание троса на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ShadowDoubleQTetherDurationBonus, "0.#")}")}.",
                        $"Пока активно {DescriptionBlocks.Val("E")} (во время бега и рывка под E), электризует металлические и электрические объекты карты рядом с Хэем (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyRadius, "0"))}) на {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyDuration, "0.#")}: они бьют ближайших врагов в радиусе {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyShockRange, "0")}")} на {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.ShadowDoubleElectrifyAgiMult, "0.##")} × ЛОВ")} и {DescriptionBlocks.Ctrl($"оглушают на {DescriptionBlocks.Sec(HeiTalents.ShadowDoubleElectrifyStun, "0.##")}")}, а самого Хэя при прохождении мимо разгоняют до {DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения и продлевают активное {DescriptionBlocks.Val("E")} с невидимостью на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEDuration, "0.#")}")} (до {DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(HeiTalents.ElectricPropSurgeExtendEMaxTotal, "0.#")}")}).",
                        $"При телепортации за спину цели от {DescriptionBlocks.Val("E")} с противоположной стороны врага появляется теневой клон и одновременно наносит удар на {DescriptionBlocks.Accent($"{clonePct}%")} от урона выпада {DescriptionBlocks.Muted("(маг. · отдельный направленный удар)")}.")
                    .ToString(),
                HeiTalents.FakeDeath => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/hei_d_active", "Притворная смерть")
                    .Summary("Открывает активное применение на кнопке D (работает даже в оглушении): при получении вражеского урона Хэй инсценирует собственную гибель, снимает ослабления и отпрыгивает под маскировкой хамелеона.")
                    .TalentPoints("yellow", "ПРИТВОРНАЯ СМЕРТЬ (D)", "Hud/hei_d_active",
                        $"Активация {DescriptionBlocks.Val("D")} взводит ловушку на {DescriptionBlocks.Sec(HeiTalents.FakeDeathArmDuration, "0.#")} {DescriptionBlocks.Guard("(можно нажимать в оглушении, включая падение после сбитого W)")} {DescriptionBlocks.Muted($"· перезарядка {DescriptionBlocks.Sec(HeiTalents.FakeDeathCooldown, "0.#")}")}.",
                        "При получении урона от врага удар поглощается, ослабления снимаются, на месте остаётся тело Хэя с анимацией гибели, а противники видят его смерть в ленте убийств и верхней панели.",
                        $"Сам Хэй мгновенно отпрыгивает на {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.FakeDeathLeapDistance, "0"))} от атакующего под {DescriptionBlocks.Guard($"маскировкой хамелеона на {DescriptionBlocks.Sec(HeiTalents.FakeDeathInvisDuration, "0.#")}")} (преломление силуэта) с бонусом {DescriptionBlocks.Accent($"+{msPct}%")} скорости передвижения; маскировка прерывается при получении или нанесении любого урона.")
                    .ToString(),
                HeiTalents.PhantomStorm => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/hei_r", "Шквал Чёрного Жнеца")
                    .Summary("Ускоряет «Шквал Чёрного Жнеца» (R), защищает подготовку от оглушения и позволяет направить весь шквал в выбранного врага.")
                    .Stat("Подготовка R", $"время применения {DescriptionBlocks.Val("1.0")} → {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.PhantomStormCastTime, "0.#"))} · {DescriptionBlocks.Guard("невосприимчивость к оглушению")}")
                    .Stat("Ускорение и цель", $"скорость шквала {DescriptionBlocks.Accent($"+{stormSpeedPct}%")} · применение по цели до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.PhantomStormTargetRange, "0"))}")
                    .TalentPoints("yellow", "НЕОТВРАТИМЫЙ ШКВАЛ (R)", "Hud/hei_r",
                        $"Сокращает время применения {DescriptionBlocks.Val("R")} с {DescriptionBlocks.Val("1.0\u00A0с")} до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(HeiTalents.PhantomStormCastTime, "0.#"))} и даёт {DescriptionBlocks.Guard("невосприимчивость к оглушению")} во время подготовки.",
                        $"{DescriptionBlocks.Val("R")} можно применить по выбранному врагу на расстоянии до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.PhantomStormTargetRange, "0"))}: все удары шквала и финальный разрез преследуют эту цель (при выборе врага дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.PhantomStormTargetRange, "0"))} без «Тени Контрактора» Хэй автоматически подходит на дистанцию применения и запускает направленный {DescriptionBlocks.Val("R")}); {DescriptionBlocks.Ctrl("сбрасывается лёгким развеиванием цели")}.",
                        $"Ускоряет удары и общую длительность {DescriptionBlocks.Val("R")} на {DescriptionBlocks.Accent($"{stormSpeedPct}%")}.")
                    .ToString(),
                HeiTalents.DaggerNetwork => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/hei_f", "Стальная паутина")
                    .AbilityIcon("W", "Hud/hei_w", "Я вижу неотсосанные члены?!")
                    .Summary("Усиливает базовые электрические кинжалы Хэя (A + ЛКМ), открывает по нажатию F в полёте W быстрый последовательный залп всех оставшихся кинжалов при замедленном падении с телепортом и усиленным электрическим падением SS, а также улучшает «Стальную паутину» (F).")
                    .Stat("Усиление кинжалов", $"заряды {DescriptionBlocks.Val($"{HeiTalents.DaggerBaseMaxCharges} → {HeiTalents.DaggerMaxCharges}")} · восстановление {DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.DaggerChargeRestoreTime, "0.#")} → {DescriptionBlocks.Sec(HeiTalents.DaggerTalentChargeRestoreTime, "0.#")}")} · дальность {DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.DaggerThrowRange, "0")} → {DescriptionBlocks.Num(HeiTalents.DaggerThrowRange + HeiTalents.DaggerTalentRangeBonus, "0")}")}")
                    .Stat("Урон электросети", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.DaggerWireShockAgiMult, "0.##")} → {DescriptionBlocks.Num(HeiTalents.DaggerWireShockAgiMult + HeiTalents.DaggerTalentShockBonusAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"(маг. каждые {HeiTalents.DaggerWireShockInterval:0.##}\u00A0с · замедление {wireSlowPct}% сохраняется)")}")
                    .Stat("Залп в полёте W", $"нажатие {DescriptionBlocks.Val("F")} в полёте {DescriptionBlocks.Val("W")}: последовательный бросок всех зарядов при замедленном падении → телепорт и {DescriptionBlocks.Val("SS")} (радиус {DescriptionBlocks.Val("310")} · {DescriptionBlocks.Val($"LVL {HeiTalents.DaggerVolleySlamCombatLevel}")} · {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger, "0.##")} × ЛОВ")} за кинжал)")
                    .Stat("Усиление F", $"дальность {DescriptionBlocks.Val("760")} → {DescriptionBlocks.Accent("1000")} ({DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.DaggerNetworkFRangeBonus, "0")}")}) · скорость полёта {DescriptionBlocks.Accent($"+{fSpeedPct}%")} · длительность паутины {DescriptionBlocks.Val("1.25")} → {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.DaggerNetworkFWebDuration, "0.#"))}")
                    .TalentPoints("yellow", "СЕТЬ КЛИНКОВ (A + W + F)", "Hud/hei_f",
                        $"Улучшает базовые электрические кинжалы ({DescriptionBlocks.Val("A + ЛКМ")}, бросок на ходу без прерывания движения и приказов, а также одиночный бросок в полёте {DescriptionBlocks.Val("W")}; прохождение через кинжалы и провода разгоняет Хэя до {DescriptionBlocks.Guard(surgeMs.ToString())} скорости передвижения): максимум зарядов {DescriptionBlocks.Val($"{HeiTalents.DaggerBaseMaxCharges} → {HeiTalents.DaggerMaxCharges}")} ({DescriptionBlocks.Guard($"+{HeiTalents.DaggerTalentBonusCharges}")}), восстановление {DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.DaggerChargeRestoreTime, "0.#")} → {DescriptionBlocks.Sec(HeiTalents.DaggerTalentChargeRestoreTime, "0.#")}")}, дальность броска {DescriptionBlocks.Val($"{DescriptionBlocks.Num(HeiTalents.DaggerThrowRange, "0")} → {DescriptionBlocks.Num(HeiTalents.DaggerThrowRange + HeiTalents.DaggerTalentRangeBonus, "0")}")} и периодический урон сети {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.DaggerWireShockAgiMult, "0.##")} → {DescriptionBlocks.Num(HeiTalents.DaggerWireShockAgiMult + HeiTalents.DaggerTalentShockBonusAgiMult, "0.##")} × ЛОВ")}.",
                        $"Нажатие {DescriptionBlocks.Val("F")} в полёте {DescriptionBlocks.Val("W")} быстро и последовательно обрушивает в выбранную точку все оставшиеся заряды кинжалов при замедленном падении, после чего Хэй телепортируется над центром и срывается вниз усиленным электрическим падением {DescriptionBlocks.Val("SS")} (радиус {DescriptionBlocks.Val("310")}, {DescriptionBlocks.Val($"LVL {HeiTalents.DaggerVolleySlamCombatLevel}")}, {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger, "0.##")} × ЛОВ")} за каждый брошенный кинжал).",
                        $"Увеличивает дальность броска кинжала {DescriptionBlocks.Val("F")} на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.DaggerNetworkFRangeBonus, "0")}")} ({DescriptionBlocks.Val("760 → 1000")}), скорость полёта на {DescriptionBlocks.Accent($"+{fSpeedPct}%")} и продлевает «Стальную паутину» с {DescriptionBlocks.Val("1.25\u00A0с")} до {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.DaggerNetworkFWebDuration, "0.#"))}.")
                    .ToString(),
                HeiTalents.ShadowInfiltration => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/hei_r", "Шквал Чёрного Жнеца")
                    .Summary("Позволяет Хэю уходить в тень видимого вражеского героя в фазе закупок, в бою (пока Хэя не видят враги) или в полёте W (растворяется прямо в воздухе, тень до 5 с). Любая версия R (по площади, направленная и выход из тени) раскидывает круг из 6 электрических кинжалов вокруг цели; в тени вокруг носителя заряжается поле до радиуса 2000, стягивающее все металлические и электрические объекты карты на старте выхода.")
                    .Stat("Электрический заряд", $"до радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowChargeMaxRadius, "0"))} за {DescriptionBlocks.Sec(HeiTalents.ShadowChargeDuration, "0.#")} {DescriptionBlocks.Muted("(виден только Хэю и союзникам)")} · круг из {DescriptionBlocks.Val(HeiTalents.AoERDaggerRingCount.ToString())} кинжалов на любой R · объекты: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.ShadowPropHeavyAgiMult, "0.##")} / {DescriptionBlocks.Num(HeiTalents.ShadowPropLightAgiMult, "0.##")} × ЛОВ")} и {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.ShadowPropHeavyStun, "0.##")} / {DescriptionBlocks.Sec(HeiTalents.ShadowPropLightStun, "0.##")}")}")
                    .Stat("Серия накопления", $"{DescriptionBlocks.Val(HeiTalents.ShadowExitStrikeCount.ToString())} ударов вокруг носителя в темпе R {DescriptionBlocks.Muted("(0.2 с, +30% с жёлтым R)")} · {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(HeiTalents.ShadowExitStrikeAgiMult, "0.##")} × ЛОВ")} за удар {DescriptionBlocks.Muted("(наносится одним тиком в финале)")}")
                    .Stat("Единый разряд и рывок", $"удар по площади {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitOriginRadius, "0"))} · рывок {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitDashDistance, "0"))} (ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowExitHitRadius * 2f, "0"))}) · база {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.ShadowExitAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"(всего до {DescriptionBlocks.Num(HeiTalents.ShadowExitStrikeCount * HeiTalents.ShadowExitStrikeAgiMult + HeiTalents.ShadowExitAgiMult, "0.##")} × ЛОВ, маг., LVL 2)")} · {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(HeiTalents.ShadowExitStun, "0.##")}")}")
                    .Stat("Ускорение", $"{DescriptionBlocks.Guard(DescriptionBlocks.Num(HeiTalents.ShadowExitMoveSpeed, "0"))} скорости передвижения на {DescriptionBlocks.Sec(HeiTalents.ShadowExitHasteDuration, "0.#")}")
                    .TalentPoints("red", "ТЕНЬ КОНТРАКТОРА (R)", "Hud/hei_r",
                        $"Любая версия {DescriptionBlocks.Val("R")} (по площади, направленная в цель и серия выхода из тени) раскидывает вокруг центра {DescriptionBlocks.Val(HeiTalents.AoERDaggerRingCount.ToString())} электрических кинжалов по периметру ({DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.AoERDaggerRingRadius, "0"))}), смыкающих электрический круг.",
                        $"В фазе закупок {DescriptionBlocks.Val("R")} открывает выбор вражеского героя, а в бою применяется по любому видимому вражескому герою (дальше {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.PhantomStormTargetRange, "0"))} при взятом жёлтом {DescriptionBlocks.Val("R")} или на любой дистанции без него; на земле нельзя уйти в тень, если Хэя видят враги).",
                        $"При нажатии {DescriptionBlocks.Val("R")} в полёте {DescriptionBlocks.Val("W")} Хэй {DescriptionBlocks.Guard("растворяется в тени прямо в воздухе")} (даже на виду у врагов и на любой дистанции), но такая тень держится не дольше {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.ShadowFromWMaxDuration, "0.#"))}; заряды кинжалов мгновенно восполняются.",
                        $"Пока Хэй скрыт в тени в бою, вокруг носителя расширяется электрический заряд до радиуса {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.ShadowChargeMaxRadius, "0"))} (полный заряд за {DescriptionBlocks.Sec(HeiTalents.ShadowChargeDuration, "0.#")}). С началом ударов выхода все металлические и электрические объекты карты в заряженном радиусе (фонари, машины, автоматы, урны, гидранты, люки) электризуются и устремляются во врага, оставаясь наэлектризованными после падения.",
                        $"Повторное {DescriptionBlocks.Val("R")} в бою сперва проводит {DescriptionBlocks.Val(HeiTalents.ShadowExitStrikeCount.ToString())} накапливающих ударов вокруг носителя в темпе обычного R (ускоряется на {DescriptionBlocks.Accent($"+{stormSpeedPct}%")} жёлтым талантом R; {DescriptionBlocks.Ctrl("прерывается лёгким развеиванием носителя до финального разряда")}), после чего {DescriptionBlocks.Accent("одним мощным ударом")} наносит весь накопленный урон, вырывается рывком к курсору и получает {DescriptionBlocks.Guard(DescriptionBlocks.Num(HeiTalents.ShadowExitMoveSpeed, "0"))} скорости передвижения на {DescriptionBlocks.Sec(HeiTalents.ShadowExitHasteDuration, "0.#")}.")
                    .ToString(),
                HeiTalents.SkyReaper => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/hei_w", "Я вижу неотсосанные члены?!")
                    .Summary("Расширяет манёвренность W дополнительным зарядом и зацепом за союзных героев, а пролёт сквозь врага превращает в захват с подбросом высоко в небо, серией воздушных разрезов и совместным обрушением на землю.")
                    .Stat("Заряды W", $"{DescriptionBlocks.Guard($"+{HeiTalents.SkyReaperBonusWCharges}")} макс. заряд {DescriptionBlocks.Muted("(1 → 2 · до 3 с «Запасной катушкой»)")}")
                    .Stat("Воздушная серия", $"подброс на высоту {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperPeakHeight, "0"))} · {DescriptionBlocks.Val(HeiTalents.SkyReaperSlashCount.ToString())} × {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.SkyReaperSlashAgiMult, "0.##")} × ЛОВ")} + обрушение {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(HeiTalents.SkyReaperSlamVictimAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(маг., LVL 2)")} · {DescriptionBlocks.Ctrl("оглушение 0.65\u00A0с")} · повтор на цель через {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.SkyReaperTargetCooldown, "0.#"))}")
                    .TalentPoints("red", "ГРОЗА ЧЛЕНОВ (W)", "Hud/hei_w",
                        $"Даёт {DescriptionBlocks.Guard($"+{HeiTalents.SkyReaperBonusWCharges}")} максимальный заряд {DescriptionBlocks.Val("W")} и позволяет цепляться тросом за союзных героев.",
                        $"Пролёт на {DescriptionBlocks.Val("W")} рядом с врагом (радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperGrabRadius, "0"))}, высота до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperMaxGrabHeight, "0"))}) хватает цель, взмывает с ней вверх и подбрасывает ещё выше в открытое небо (до {DescriptionBlocks.Val(DescriptionBlocks.Num(HeiTalents.SkyReaperPeakHeight, "0"))}).",
                        $"В верхней точке Хэй наносит {DescriptionBlocks.Val(HeiTalents.SkyReaperSlashCount.ToString())} быстрых воздушных разреза по цели, после чего обрушивается вместе с ней на землю с ударом и оглушением по площади (радиус {DescriptionBlocks.Val("260")}); не срабатывает повторно на того же врага в течение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(HeiTalents.SkyReaperTargetCooldown, "0.#"))}.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
