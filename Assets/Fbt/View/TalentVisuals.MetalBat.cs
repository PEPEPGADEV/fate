using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float MetalBatAspect = 1.44f;
        const float MetalBatCenterY = 0.500f;

        // Left steel baseball bat spine vertices (rising from bottom-inner pommel/grip up-left to wide rounded barrel).
        // Shared seam pairs ensure abutting segments tile seamlessly with zero gaps or drift; Right bat mirrors X.
        static readonly Vector2 MbKnobBL = new Vector2(0.416f, 0.917f);
        static readonly Vector2 MbKnobBR = new Vector2(0.451f, 0.896f);
        static readonly Vector2 MbKnobFL = new Vector2(0.395f, 0.900f);
        static readonly Vector2 MbKnobFR = new Vector2(0.457f, 0.864f);
        static readonly Vector2 MbGripBL = new Vector2(0.400f, 0.869f);
        static readonly Vector2 MbGripBR = new Vector2(0.438f, 0.846f);

        static readonly Vector2 MbS1L = new Vector2(0.354f, 0.714f);
        static readonly Vector2 MbS1R = new Vector2(0.395f, 0.690f);
        static readonly Vector2 MbS2L = new Vector2(0.291f, 0.546f);
        static readonly Vector2 MbS2R = new Vector2(0.355f, 0.507f);
        static readonly Vector2 MbS3L = new Vector2(0.228f, 0.365f);
        static readonly Vector2 MbS3R = new Vector2(0.311f, 0.315f);

        static readonly Vector2 MbTopShL = new Vector2(0.178f, 0.189f);
        static readonly Vector2 MbTopShR = new Vector2(0.260f, 0.140f);
        static readonly Vector2 MbCapBevelL = new Vector2(0.176f, 0.142f);
        static readonly Vector2 MbCapBevelR = new Vector2(0.238f, 0.106f);
        static readonly Vector2 MbCapTopL = new Vector2(0.187f, 0.112f);
        static readonly Vector2 MbCapTopR = new Vector2(0.215f, 0.095f);

        // Unified seamless silhouette for Left Bat idle steel body & chrome-ice outer aura.
        static readonly Vector2[] MetalBatUnifiedLeft =
        {
            MbCapTopL, MbCapTopR, MbCapBevelR, MbTopShR, MbS3R, MbS2R, MbS1R,
            MbGripBR, MbKnobFR, MbKnobBR, MbKnobBL, MbKnobFL, MbGripBL,
            MbS1L, MbS2L, MbS3L, MbTopShL, MbCapBevelL,
        };

        // Four abutting non-overlapping White segments inside Left Bat (0 grip+pommel, 1 neck, 2 lower barrel, 3 upper barrel).
        // Right Bat (4..7) mirrors across x = 0.500.
        static readonly Vector2[][] MetalBatSegsLeft =
        {
            new[] { MbS1L, MbS1R, MbGripBR, MbKnobFR, MbKnobBR, MbKnobBL, MbKnobFL, MbGripBL },
            new[] { MbS2L, MbS2R, MbS1R, MbS1L },
            new[] { MbS3L, MbS3R, MbS2R, MbS2L },
            new[] { MbCapTopL, MbCapTopR, MbCapBevelR, MbTopShR, MbS3R, MbS3L, MbTopShL, MbCapBevelL },
        };

        // Subtle brushed-steel specular highlight & grip-wrap accent lines drawn over idle bats.
        static readonly Vector2[] MetalBatChromeSheenLeft =
        {
            new Vector2(0.235f, 0.172f),
            new Vector2(0.328f, 0.495f),
            new Vector2(0.380f, 0.680f),
        };
        static readonly Vector2[] MetalBatGripTapeA = { new Vector2(0.371f, 0.774f), new Vector2(0.415f, 0.748f) };
        static readonly Vector2[] MetalBatGripTapeB = { new Vector2(0.386f, 0.824f), new Vector2(0.428f, 0.799f) };

        // Outer jagged silver-steel shockwave fins (8 upper-left, 9 lower-left; 10/11 mirror X), strictly clear of the bats.
        static readonly Vector2[] MetalBatFinUpperLeft =
        {
            new Vector2(0.168f, 0.218f),
            new Vector2(0.210f, 0.376f),
            new Vector2(0.132f, 0.402f),
            new Vector2(0.056f, 0.270f),
            new Vector2(0.108f, 0.244f),
        };

        static readonly Vector2[] MetalBatFinLowerLeft =
        {
            new Vector2(0.224f, 0.436f),
            new Vector2(0.278f, 0.614f),
            new Vector2(0.194f, 0.636f),
            new Vector2(0.094f, 0.514f),
            new Vector2(0.156f, 0.470f),
        };

        // Central Red capstones nestled inside the V between the twin steel bats (12 upper Fighting Spirit crown, 13 lower Grand Slam home plate).
        static readonly Vector2[] MetalBatRedCrown =
        {
            new Vector2(0.500f, 0.130f),
            new Vector2(0.534f, 0.242f),
            new Vector2(0.630f, 0.285f),
            new Vector2(0.548f, 0.348f),
            new Vector2(0.500f, 0.422f),
            new Vector2(0.452f, 0.348f),
            new Vector2(0.370f, 0.285f),
            new Vector2(0.466f, 0.242f),
        };

        static readonly Vector2[] MetalBatRedHomePlate =
        {
            new Vector2(0.418f, 0.468f),
            new Vector2(0.582f, 0.468f),
            new Vector2(0.582f, 0.582f),
            new Vector2(0.500f, 0.678f),
            new Vector2(0.418f, 0.582f),
        };

        // Brushed silver-steel & cold chrome palette with molten gold fins and Fighting-Spirit crimson capstones.
        static readonly Color MetalBatSteelBase = HudTheme.Hex(0x8A9BB2);
        static readonly Color MetalBatFinBase = HudTheme.Hex(0x74859E);
        static readonly Color MetalBatCoreIdle = HudTheme.Hex(0x6C4D58);
        static readonly Color MetalBatIdleRim = new Color(0.86f, 0.92f, 0.98f, 0.54f);
        static readonly Color MetalBatCoreIdleRim = new Color(0.91f, 0.38f, 0.44f, 0.52f);
        static readonly Color MetalBatSheenColor = new Color(0.92f, 0.96f, 1.00f, 0.24f);
        static readonly Color MetalBatGripLineColor = new Color(0.24f, 0.30f, 0.38f, 0.48f);

        static readonly Color MetalBatWhiteUnlocked = HudTheme.Hex(0xDCE8F8);
        static readonly Color MetalBatWhiteHover = new Color(0.92f, 0.96f, 1.00f, 1.00f);
        static readonly Color MetalBatYellowUnlocked = HudTheme.Hex(0xF2C65E);
        static readonly Color MetalBatYellowHover = new Color(0.99f, 0.87f, 0.52f, 1.00f);
        static readonly Color MetalBatRedUnlocked = HudTheme.Hex(0xE83E4C);
        static readonly Color MetalBatRedHover = new Color(0.97f, 0.44f, 0.48f, 1.00f);
        static readonly Color MetalBatRedExcluded = new Color(0.18f, 0.16f, 0.20f, 1.00f);
        static readonly Color MetalBatRedExcludedHover = new Color(0.28f, 0.23f, 0.27f, 1.00f);
        static readonly Color MetalBatRejectTint = new Color(0.92f, 0.24f, 0.26f, 1.00f);

        static readonly Color MetalBatChromeAura = HudTheme.Hex(0xA8C8F0);
        static readonly Color MetalBatGlowChrome = HudTheme.Hex(0xDCE8F8);
        static readonly Color MetalBatGlowGold = HudTheme.Hex(0xF2C65E);
        static readonly Color MetalBatGlowCrimson = HudTheme.Hex(0xE83E4C);

        // Post-factum steel-spirit conduits connecting each bat, linking shockwave fins to barrels, and uniting both bats with the central cores.
        static readonly Vector2[] MbPath0To1 = { new Vector2(0.398f, 0.785f), new Vector2(0.352f, 0.618f) };
        static readonly Vector2[] MbPath1To2 = { new Vector2(0.352f, 0.618f), new Vector2(0.296f, 0.435f) };
        static readonly Vector2[] MbPath2To3 = { new Vector2(0.296f, 0.435f), new Vector2(0.242f, 0.245f) };
        static readonly Vector2[] MbPath3To8 = { new Vector2(0.242f, 0.245f), new Vector2(0.194f, 0.280f), new Vector2(0.145f, 0.315f) };
        static readonly Vector2[] MbPath2To8 = { new Vector2(0.296f, 0.435f), new Vector2(0.218f, 0.376f), new Vector2(0.145f, 0.315f) };
        static readonly Vector2[] MbPath2To9 = { new Vector2(0.296f, 0.435f), new Vector2(0.242f, 0.488f), new Vector2(0.188f, 0.540f) };
        static readonly Vector2[] MbPath1To9 = { new Vector2(0.352f, 0.618f), new Vector2(0.270f, 0.579f), new Vector2(0.188f, 0.540f) };
        static readonly Vector2[] MbPath8To9 = { new Vector2(0.145f, 0.315f), new Vector2(0.158f, 0.428f), new Vector2(0.188f, 0.540f) };
        static readonly Vector2[] MbPath3To12 = { new Vector2(0.242f, 0.245f), new Vector2(0.372f, 0.272f), new Vector2(0.500f, 0.295f) };
        static readonly Vector2[] MbPath2To12 = { new Vector2(0.296f, 0.435f), new Vector2(0.398f, 0.365f), new Vector2(0.500f, 0.295f) };
        static readonly Vector2[] MbPath2To13 = { new Vector2(0.296f, 0.435f), new Vector2(0.398f, 0.498f), new Vector2(0.500f, 0.560f) };
        static readonly Vector2[] MbPath1To13 = { new Vector2(0.352f, 0.618f), new Vector2(0.426f, 0.589f), new Vector2(0.500f, 0.560f) };
        static readonly Vector2[] MbPath0To4 = { new Vector2(0.398f, 0.785f), new Vector2(0.500f, 0.742f), new Vector2(0.602f, 0.785f) };

        static readonly EmblemConduit[] MetalBatConduits =
        {
            // Left steel bat + shockwave fins
            new EmblemConduit(0, 1, MbPath0To1),
            new EmblemConduit(1, 2, MbPath1To2),
            new EmblemConduit(2, 3, MbPath2To3),
            new EmblemConduit(3, 8, MbPath3To8),
            new EmblemConduit(2, 8, MbPath2To8),
            new EmblemConduit(2, 9, MbPath2To9),
            new EmblemConduit(1, 9, MbPath1To9),
            new EmblemConduit(8, 9, MbPath8To9),
            // Right steel bat + shockwave fins (mirrored)
            new EmblemConduit(4, 5, MbPath0To1, mirrorX: true),
            new EmblemConduit(5, 6, MbPath1To2, mirrorX: true),
            new EmblemConduit(6, 7, MbPath2To3, mirrorX: true),
            new EmblemConduit(7, 10, MbPath3To8, mirrorX: true),
            new EmblemConduit(6, 10, MbPath2To8, mirrorX: true),
            new EmblemConduit(6, 11, MbPath2To9, mirrorX: true),
            new EmblemConduit(5, 11, MbPath1To9, mirrorX: true),
            new EmblemConduit(10, 11, MbPath8To9, mirrorX: true),
            // Links from twin barrels into central Fighting Spirit capstones & across base grips
            new EmblemConduit(3, 12, MbPath3To12),
            new EmblemConduit(2, 12, MbPath2To12),
            new EmblemConduit(7, 12, MbPath3To12, mirrorX: true),
            new EmblemConduit(6, 12, MbPath2To12, mirrorX: true),
            new EmblemConduit(2, 13, MbPath2To13),
            new EmblemConduit(1, 13, MbPath1To13),
            new EmblemConduit(6, 13, MbPath2To13, mirrorX: true),
            new EmblemConduit(5, 13, MbPath1To13, mirrorX: true),
            new EmblemConduit(0, 4, MbPath0To4),
        };

        static EmblemSpace MetalBatSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.92f, (stageW * 0.92f) / MetalBatAspect);
            return new EmblemSpace(stageW, stageH, unit * MetalBatAspect, unit, MetalBatCenterY, 414f);
        }

        static int HitTestMetalBatEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = MetalBatSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.03f || p.x > 0.97f || p.y < 0.04f || p.y > 0.96f) return -1;

            // Exact polygon containment first (central Red cores, then mirrored bats & outer shockwave fins).
            if (PointInPolygon(p, MetalBatRedCrown, false))
                return MetalBatTalents.UnbrokenSpirit;
            if (PointInPolygon(p, MetalBatRedHomePlate, false))
                return MetalBatTalents.Technicality;

            bool right = p.x >= 0.500f;
            if (PointInPolygon(p, MetalBatFinUpperLeft, right))
                return right ? MetalBatTalents.HurricaneTornado : MetalBatTalents.Baseball;
            if (PointInPolygon(p, MetalBatFinLowerLeft, right))
                return right ? MetalBatTalents.ProAthlete : MetalBatTalents.HeavyBall;
            for (int k = 0; k < MetalBatSegsLeft.Length; k++)
                if (PointInPolygon(p, MetalBatSegsLeft[k], right))
                    return right ? 4 + k : k;

            // Slight outer edge forgiveness for sharp shockwave tips, crown points & barrel corners.
            if (PointInPolygonOrNear(p, MetalBatRedCrown, false, 0.008f, MetalBatAspect))
                return MetalBatTalents.UnbrokenSpirit;
            if (PointInPolygonOrNear(p, MetalBatRedHomePlate, false, 0.008f, MetalBatAspect))
                return MetalBatTalents.Technicality;
            if (PointInPolygonOrNear(p, MetalBatFinUpperLeft, right, 0.008f, MetalBatAspect))
                return right ? MetalBatTalents.HurricaneTornado : MetalBatTalents.Baseball;
            if (PointInPolygonOrNear(p, MetalBatFinLowerLeft, right, 0.008f, MetalBatAspect))
                return right ? MetalBatTalents.ProAthlete : MetalBatTalents.HeavyBall;
            for (int k = 0; k < MetalBatSegsLeft.Length; k++)
                if (PointInPolygonOrNear(p, MetalBatSegsLeft[k], right, 0.007f, MetalBatAspect))
                    return right ? 4 + k : k;

            return HitTestNearestAnchor(p, TalentCatalog.MetalBatTree, 0.025f, MetalBatAspect);
        }

        static void DrawMetalBatEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = MetalBatSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.MetalBat, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Cool chrome-ice outer aura behind twin bats, fins & central Spirit cores + active per-part radiance.
            DrawEmblemPolygonGlow(p, space, MetalBatUnifiedLeft, false, 1.20f, MetalBatChromeAura);
            DrawEmblemPolygonGlow(p, space, MetalBatUnifiedLeft, true, 1.20f, MetalBatChromeAura);
            DrawEmblemPolygonGlow(p, space, MetalBatFinUpperLeft, false, 0.85f, MetalBatChromeAura);
            DrawEmblemPolygonGlow(p, space, MetalBatFinLowerLeft, false, 0.85f, MetalBatChromeAura);
            DrawEmblemPolygonGlow(p, space, MetalBatFinUpperLeft, true, 0.85f, MetalBatChromeAura);
            DrawEmblemPolygonGlow(p, space, MetalBatFinLowerLeft, true, 0.85f, MetalBatChromeAura);
            DrawEmblemPolygonGlow(p, space, MetalBatRedCrown, false, 0.90f, MetalBatGlowCrimson);
            DrawEmblemPolygonGlow(p, space, MetalBatRedHomePlate, false, 0.85f, MetalBatGlowCrimson);

            for (int i = 0; i < 8; i++)
                DrawMetalBatActiveGlow(p, space, MetalBatSegsLeft[i & 3], mirrorX: i >= 4, TalentTier.White, states[i]);
            DrawMetalBatActiveGlow(p, space, MetalBatFinUpperLeft, false, TalentTier.Yellow, states[8]);
            DrawMetalBatActiveGlow(p, space, MetalBatFinLowerLeft, false, TalentTier.Yellow, states[9]);
            DrawMetalBatActiveGlow(p, space, MetalBatFinUpperLeft, true, TalentTier.Yellow, states[10]);
            DrawMetalBatActiveGlow(p, space, MetalBatFinLowerLeft, true, TalentTier.Yellow, states[11]);
            DrawMetalBatActiveGlow(p, space, MetalBatRedCrown, false, TalentTier.Red, states[12]);
            DrawMetalBatActiveGlow(p, space, MetalBatRedHomePlate, false, TalentTier.Red, states[13]);

            // 2. Seamless brushed silver-steel base silhouettes (zero internal cracks in idle/preview).
            FillEmblemPolygon(p, space, MetalBatFinUpperLeft, false, MetalBatFinBase);
            FillEmblemPolygon(p, space, MetalBatFinLowerLeft, false, MetalBatFinBase);
            FillEmblemPolygon(p, space, MetalBatFinUpperLeft, true, MetalBatFinBase);
            FillEmblemPolygon(p, space, MetalBatFinLowerLeft, true, MetalBatFinBase);
            StrokeEmblemPolygon(p, space, MetalBatFinUpperLeft, false, MetalBatIdleRim, 1.3f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, MetalBatFinLowerLeft, false, MetalBatIdleRim, 1.3f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, MetalBatFinUpperLeft, true, MetalBatIdleRim, 1.3f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, MetalBatFinLowerLeft, true, MetalBatIdleRim, 1.3f * space.ScaleNorm);

            FillEmblemPolygon(p, space, MetalBatUnifiedLeft, false, MetalBatSteelBase);
            FillEmblemPolygon(p, space, MetalBatUnifiedLeft, true, MetalBatSteelBase);
            StrokeEmblemPath(p, space, MetalBatChromeSheenLeft, false, MetalBatSheenColor, 3.2f * space.ScaleNorm);
            StrokeEmblemPath(p, space, MetalBatChromeSheenLeft, true, MetalBatSheenColor, 3.2f * space.ScaleNorm);
            StrokeEmblemPath(p, space, MetalBatGripTapeA, false, MetalBatGripLineColor, 1.6f * space.ScaleNorm);
            StrokeEmblemPath(p, space, MetalBatGripTapeB, false, MetalBatGripLineColor, 1.6f * space.ScaleNorm);
            StrokeEmblemPath(p, space, MetalBatGripTapeA, true, MetalBatGripLineColor, 1.6f * space.ScaleNorm);
            StrokeEmblemPath(p, space, MetalBatGripTapeB, true, MetalBatGripLineColor, 1.6f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, MetalBatUnifiedLeft, false, MetalBatIdleRim, 1.5f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, MetalBatUnifiedLeft, true, MetalBatIdleRim, 1.5f * space.ScaleNorm);

            FillEmblemPolygon(p, space, MetalBatRedCrown, false, MetalBatCoreIdle);
            FillEmblemPolygon(p, space, MetalBatRedHomePlate, false, MetalBatCoreIdle);
            StrokeEmblemPolygon(p, space, MetalBatRedCrown, false, MetalBatCoreIdleRim, 1.4f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, MetalBatRedHomePlate, false, MetalBatCoreIdleRim, 1.4f * space.ScaleNorm);

            // 3. Active overlays (unlocked/excluded first, hovered/rejected on top for crisp chrome/gold/crimson rims).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int i = 0; i < 8; i++)
                    DrawMetalBatShaftOverlay(p, space, MetalBatSegsLeft[i & 3], mirrorX: i >= 4, states[i], focusPass);
                DrawMetalBatFinOverlay(p, space, MetalBatFinUpperLeft, false, states[8], focusPass);
                DrawMetalBatFinOverlay(p, space, MetalBatFinLowerLeft, false, states[9], focusPass);
                DrawMetalBatFinOverlay(p, space, MetalBatFinUpperLeft, true, states[10], focusPass);
                DrawMetalBatFinOverlay(p, space, MetalBatFinLowerLeft, true, states[11], focusPass);
                DrawMetalBatCoreOverlay(p, space, MetalBatRedCrown, states[12], focusPass);
                DrawMetalBatCoreOverlay(p, space, MetalBatRedHomePlate, states[13], focusPass);
            }

            // 4. Post-factum conduits & concentric diamond gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.MetalBat, MetalBatConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.MetalBat, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.86f);
            }
        }

        static void DrawMetalBatActiveGlow(Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, TalentTier tier, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            if (s.Excluded && !s.Hovered && !s.Rejected) return;
            Color tint = s.Rejected ? MetalBatGlowCrimson
                : tier == TalentTier.Red ? MetalBatGlowCrimson
                : tier == TalentTier.Yellow ? MetalBatGlowGold
                : MetalBatGlowChrome;
            float boost = s.Rejected ? 1.85f
                : s.Excluded ? 0.35f
                : s.Hovered ? 1.85f
                : tier == TalentTier.White ? 1.35f
                : 1.55f;
            DrawEmblemPolygonGlow(p, space, poly, mirrorX, boost, tint);
        }

        static void DrawMetalBatShaftOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? MetalBatRejectTint
                : s.Unlocked ? MetalBatWhiteUnlocked
                : MetalBatWhiteHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            Color rim = s.Rejected ? new Color(1.00f, 0.46f, 0.46f, 0.98f)
                : s.Unlocked ? new Color(0.66f, 0.78f, 0.94f, s.Hovered ? 0.98f : 0.90f)
                : new Color(1.00f, 1.00f, 1.00f, 0.98f);
            float rw = (isFocus ? 2.3f : 1.5f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, poly, mirrorX, rim, rw);
        }

        static void DrawMetalBatFinOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? MetalBatRejectTint
                : s.Unlocked ? MetalBatYellowUnlocked
                : MetalBatYellowHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            Color rim = s.Rejected ? new Color(1.00f, 0.46f, 0.46f, 0.98f)
                : s.Hovered ? new Color(1.00f, 0.97f, 0.80f, 0.98f)
                : new Color(1.00f, 0.92f, 0.62f, 0.90f);
            float rw = (isFocus ? 2.3f : 1.6f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, poly, mirrorX, rim, rw);
        }

        static void DrawMetalBatCoreOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Excluded && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? MetalBatRejectTint
                : s.Excluded ? (s.Hovered ? MetalBatRedExcludedHover : MetalBatRedExcluded)
                : s.Unlocked ? MetalBatRedUnlocked
                : MetalBatRedHover;
            FillEmblemPolygon(p, space, poly, false, fill);

            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                Color rim = s.Rejected ? new Color(1.00f, 0.46f, 0.46f, 0.98f)
                    : s.Excluded ? new Color(0.70f, 0.40f, 0.44f, 0.60f)
                    : s.Hovered ? new Color(1.00f, 0.86f, 0.84f, 0.98f)
                    : new Color(1.00f, 0.66f, 0.68f, 0.90f);
                float rw = (isFocus ? 2.3f : 1.6f) * space.ScaleNorm;
                StrokeEmblemPolygon(p, space, poly, false, rim, rw);
            }
        }

        static bool TryGetMetalBatTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                MetalBatTalents.HeavyAlloy => "Тяжёлый сплав",
                MetalBatTalents.TemperedBat => "Закалённая бита",
                MetalBatTalents.CurbRicochet => "Отскок от бровки",
                MetalBatTalents.UrbanArsenal => "Городской арсенал",
                MetalBatTalents.RecklessCharge => "Лихой разбег",
                MetalBatTalents.StreetTough => "Уличная закалка",
                MetalBatTalents.PitchKing => "Король подачи",
                MetalBatTalents.SpiritGrip => "Сила духа",
                MetalBatTalents.Baseball => "Бейсбол",
                MetalBatTalents.HeavyBall => "Тяжёлый мяч",
                MetalBatTalents.HurricaneTornado => "Ураганный торнадо",
                MetalBatTalents.ProAthlete => "Профессиональный спортсмен",
                MetalBatTalents.UnbrokenSpirit => "Несломленный дух",
                MetalBatTalents.Technicality => "Техничность",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetMetalBatDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                MetalBatTalents.HeavyAlloy => DescriptionBlocks.Create()
                    .Summary("Повышает максимальное здоровье и базовую Силу Стальной Биты.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(MetalBatTalents.HeavyAlloyMaxHealthBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2150)")}")
                    .Stat("Сила", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.HeavyAlloyStrengthBonus, "0")}")} {DescriptionBlocks.Muted("(72 → 82)")}")
                    .ToString(),
                MetalBatTalents.TemperedBat => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/metal_bat_q", "Хоум-ран")
                    .AbilityIcon("E", "Hud/metal_bat_e", "Наскок")
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Увеличивает дальность отбрасывания Q и E и замедляет врагов, впечатанных в стену.")
                    .Stat("Отбрасывание Q", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.TemperedBatKnockbackBonus, "0")}")} {DescriptionBlocks.Muted("(280 → 350)")}")
                    .Stat("Отбрасывание E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.TemperedBatKnockbackBonus, "0")}")} {DescriptionBlocks.Muted("(320 → 390)")}")
                    .Stat("Удар о стену", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(MetalBatTalents.TemperedBatSlowPct, "0")}%")} скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.TemperedBatCrippleDuration, "0.#"))}")
                    .Note("Усиливает также дальность полёта цели «Тяжёлого мяча» от Q (680 → 750).")
                    .ToString(),
                MetalBatTalents.CurbRicochet => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Запущенные уличные объекты рикошетят от стен и бьют сильнее после отскока.")
                    .Stat("Отскоки", $"{DescriptionBlocks.Val("+1")} от стены {DescriptionBlocks.Muted("(0 → 1 · дальность после отскока ≥ 950)")}")
                    .Stat("Урон отскока", $"{DescriptionBlocks.Accent($"+{Mathf.RoundToInt(MetalBatTalents.CurbRicochetBankDamageBonus * 100f)}%")} {DescriptionBlocks.Muted("(×1 → ×1.2)")}")
                    .ToString(),
                MetalBatTalents.UrbanArsenal => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Ускоряет полёт запущенных уличных объектов и добавляет взрыв шрапнели при попадании во врага.")
                    .Stat("Скорость", $"{DescriptionBlocks.Guard($"+{Mathf.RoundToInt((MetalBatTalents.UrbanArsenalSpeedScale - 1f) * 100f)}%")} полёта объектов {DescriptionBlocks.Muted("(×1 → ×1.25)")}")
                    .Stat("Шрапнель", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(MetalBatTalents.UrbanArsenalShrapnelRadius, "0"))} · {DescriptionBlocks.Accent($"{Mathf.RoundToInt(MetalBatTalents.UrbanArsenalShrapnelDamageRatio * 100f)}%")} урона")
                    .Note("Шрапнель поражает остальных врагов вокруг цели; у машин уже есть усиленный всплеск (радиус 260, 65% урона).")
                    .ToString(),
                MetalBatTalents.RecklessCharge => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/metal_bat_e", "Наскок")
                    .Summary("Увеличивает дальность «Наскока» (E) и даёт защитный барьер при попадании по герою или запуске объекта.")
                    .Stat("Дальность E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.RecklessChargeEDashBonus, "0")}")} {DescriptionBlocks.Muted("(900 → 1100)")}")
                    .Stat("Барьер", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(MetalBatTalents.RecklessChargeBarrierPct * 100f, "0")}%")} макс. HP на {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.RecklessChargeBarrierDuration, "0.#"))}")
                    .ToString(),
                MetalBatTalents.StreetTough => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Ускоряет набор Боевого Духа от получаемого урона и дольше удерживает его вне боя.")
                    .Stat("Дух от урона", $"{DescriptionBlocks.Val($"+{Mathf.RoundToInt((MetalBatTalents.StreetToughSpiritTakenScale - 1f) * 100f)}%")} {DescriptionBlocks.Muted("(1 → 1.25 за 20 урона)")}")
                    .Stat("Задержка спада", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(MetalBatTalents.StreetToughDecayDelayBonus, "0.#")}")} {DescriptionBlocks.Muted("(5 → 8.5\u00A0с)")}")
                    .ToString(),
                MetalBatTalents.PitchKing => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/metal_bat_w", "Использование окружения")
                    .AbilityIcon("R", "Hud/metal_bat_r", "Избиение Дракона")
                    .Summary("Даёт дополнительный заряд W и наделяет подброшенные от W и R объекты защитой в воздухе.")
                    .Stat("Заряды W", $"{DescriptionBlocks.Val($"+{MetalBatTalents.PitchKingBonusCharges}")} {DescriptionBlocks.Muted("(2 → 3)")}")
                    .Stat("Щиты W и R", $"{DescriptionBlocks.Guard($"LVL {MetalBatTalents.PitchKingShieldLevel}")} {DescriptionBlocks.Muted("(нет → LVL 1 · останавливают снаряды, рывки и способности)")}")
                    .ToString(),
                MetalBatTalents.SpiritGrip => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Усиливает урон отбитых вражеских снарядов, повышает набор Боевого Духа и ускоряет после каждого отбивания.")
                    .Stat("Отбитый урон", $"{DescriptionBlocks.Accent($"+{Mathf.RoundToInt(MetalBatTalents.SpiritGripBattedDamageBonus * 100f)}%")} по вражеским снарядам {DescriptionBlocks.Muted("(×1 → ×1.3)")}")
                    .Stat("Бонус Духа", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.SpiritGripBatSpirit, "0")}")} за отбивание / попадание объектом {DescriptionBlocks.Muted("(+8 → +12)")}")
                    .Stat("Ускорение", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(MetalBatTalents.SpiritGripHastePct, "0.#")}%")} скорости передвижения на {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.SpiritGripHasteDuration, "0.#"))}")
                    .ToString(),
                MetalBatTalents.Baseball => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/metal_bat_q", "Хоум-ран")
                    .AbilityIcon("W", "Hud/metal_bat_w", "Использование окружения")
                    .AbilityIcon("R", "Hud/metal_bat_r", "Избиение Дракона")
                    .Summary("Превращает подброшенные объекты W и R в серию мгновенных подач «Хоум-рана» (Q).")
                    .TalentPoints("yellow", "БЕЙСБОЛ (Q / W / R)", "Hud/metal_bat_q",
                        $"Отбивание подброшенного W или R объекта мгновенно сбрасывает перезарядку {DescriptionBlocks.Val("Q")} {DescriptionBlocks.Muted("(при 2 зарядах Q возвращает 1 заряд, когда зарядов не осталось)")}.",
                        $"Каждый последующий такой бросок в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(MetalBatTalents.BaseballChainWindow, "0.#"))} наносит на {DescriptionBlocks.Ctrl($"−{Mathf.RoundToInt(MetalBatTalents.BaseballDamagePenaltyStep * 100f)}%")} меньше урона {DescriptionBlocks.Muted($"(до −{Mathf.RoundToInt(MetalBatTalents.BaseballDamagePenaltyStep * MetalBatTalents.BaseballMaxPenaltySteps * 100f)}%)")}.")
                    .ToString(),
                MetalBatTalents.HeavyBall => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/metal_bat_d2", "Тяжёлый мяч")
                    .AbilityIcon("Q", "Hud/metal_bat_q", "Хоум-ран")
                    .Summary("Открывает активную способность D, сбрасывающую перезарядку «Хоум-рана» (Q), и позволяет отбивать подброшенного врага как тяжёлый снаряд.")
                    .TalentPoints("yellow", "D · ТЯЖЁЛЫЙ МЯЧ", "Hud/metal_bat_d2",
                        $"Направленный в цель апперкот: дальность {DescriptionBlocks.Val("350")} · подготовка {DescriptionBlocks.Val("0.26\u00A0с")} · КД {DescriptionBlocks.Val("15\u00A0с")} · {DescriptionBlocks.Val("LVL 2")}.",
                        $"Наносит {DescriptionBlocks.Accent("1.2 × СИЛ")} {DescriptionBlocks.Muted("(маг.)")}, подбрасывает врага высоко в воздух на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.HeavyBallLaunchDuration))} {DescriptionBlocks.Muted("(обездвиживание без оглушения)")} и мгновенно откатывает {DescriptionBlocks.Val("Q")} {DescriptionBlocks.Muted("(+1 заряд при 2 зарядах Q)")}.")
                    .TalentPoints("yellow", "СВЕРХ-УДАР Q ПО ПОДБРОШЕННОЙ ЦЕЛИ", "Hud/metal_bat_q",
                        $"«Хоум-ран» (Q) бьёт цель как объект: {DescriptionBlocks.Guard("+1 LVL")} {DescriptionBlocks.Muted("(LVL 2)")}, доп. урон {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(MetalBatTalents.HeavyBallQBonusDamageMult, "0.##")} × СИЛ")} и оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.HeavyBallQStunDuration))}.",
                        $"Отправляет цель в полёт на {DescriptionBlocks.Val(DescriptionBlocks.Num(MetalBatTalents.HeavyBallQKnockbackDistance, "0"))} {DescriptionBlocks.Muted("(750 с «Закалённой битой»)")} и сметает всех врагов на пути, заставляя их лететь вместе.")
                    .ToString(),
                MetalBatTalents.HurricaneTornado => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/metal_bat_f", "Дикий Торнадо")
                    .Summary("Усиливает длительность, уровень защиты и подвижность «Дикого Торнадо» (F).")
                    .TalentPoints("yellow", "УРАГАННЫЙ ТОРНАДО (F)", "Hud/metal_bat_f",
                        $"Длительность вращения увеличена на {DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(MetalBatTalents.HurricaneTornadoDurationBonus, "0.#")}")} {DescriptionBlocks.Muted("(2.4 → 3.2\u00A0с)")}.",
                        $"Уровень защиты и отражения ненаправленных снарядов повышен на {DescriptionBlocks.Guard($"+{MetalBatTalents.HurricaneTornadoDeflectLevelBonus} LVL")} {DescriptionBlocks.Muted("(LVL 2 → LVL 3)")}.",
                        $"Дополнительно {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(MetalBatTalents.HurricaneTornadoMoveSpeedBonusPct, "0.#")}%")} скорости передвижения {DescriptionBlocks.Muted("(+10% → +17.5%)")} и невосприимчивость к замедлениям скорости передвижения {DescriptionBlocks.Muted("(не влияет на замедление времени)")}.")
                    .ToString(),
                MetalBatTalents.ProAthlete => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/metal_bat_q", "Хоум-ран")
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Даёт точный прицел для всех отбиваний и ускоряет работу «Хоум-рана» (Q).")
                    .TalentPoints("yellow", "ПРОФЕССИОНАЛЬНЫЙ СПОРТСМЕН", "Hud/metal_bat_q",
                        $"{DescriptionBlocks.Val("Точность удара:")} отбитые снаряды, запущенные уличные объекты и отброшенные враги летят точно в точку клика.",
                        $"{DescriptionBlocks.Val("Второй заряд Q:")} «Хоум-ран» (Q) получает {DescriptionBlocks.Val($"+{MetalBatTalents.ProAthleteBonusQCharges}")} заряд {DescriptionBlocks.Muted("(1 → 2 заряда)")}.",
                        $"{DescriptionBlocks.Guard("Быстрый замах:")} подготовка «Хоум-рана» (Q) ускорена на {DescriptionBlocks.Guard($"+{Mathf.RoundToInt((MetalBatTalents.ProAthleteQCastSpeedScale - 1f) * 100f)}%")} {DescriptionBlocks.Muted("(0.28 → 0.23\u00A0с базово)")}.")
                    .ToString(),
                MetalBatTalents.UnbrokenSpirit => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .AbilityIcon("T", "Hud/metal_bat_t", "НЕ УПАЛ")
                    .Summary("Раскрывает предельную стойкость Боевого Духа: бессмертие при смертельном уроне, лечение при низком здоровье и контратаку T «НЕ УПАЛ».")
                    .TalentPoints("red", "БОЕВОЙ ДУХ (D)", "Hud/metal_bat_d",
                        $"Максимум Духа повышен до {DescriptionBlocks.Val(DescriptionBlocks.Num(MetalBatTalents.UnbrokenSpiritMaxSpirit, "0"))} {DescriptionBlocks.Muted("(100 → 150)")}, набор ускорен на {DescriptionBlocks.Val($"+{Mathf.RoundToInt((MetalBatTalents.UnbrokenSpiritGainScale - 1f) * 100f)}%")}, бонус Силы увеличен на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(MetalBatTalents.UnbrokenSpiritExtraStrengthPer10, "0.#")}")} за 10 Духа {DescriptionBlocks.Muted($"(1.5 → {DescriptionBlocks.Num(1.5f + MetalBatTalents.UnbrokenSpiritExtraStrengthPer10, "0.#")} · до +{DescriptionBlocks.Num((MetalBatTalents.UnbrokenSpiritMaxSpirit / 10f) * (1.5f + MetalBatTalents.UnbrokenSpiritExtraStrengthPer10), "0.#")} СИЛ)")}, предел скорости передвижения до {DescriptionBlocks.Guard("+70")} и скорости подготовки до {DescriptionBlocks.Val("+20%")}.",
                        $"Даёт до {DescriptionBlocks.Guard($"+{Mathf.RoundToInt(MetalBatTalents.UnbrokenSpiritMaxMagicResist * 100f)}%")} маг. сопротивления {DescriptionBlocks.Muted($"(при {DescriptionBlocks.Num(MetalBatTalents.UnbrokenSpiritMaxSpirit, "0")} Духа)")}.",
                        $"При {DescriptionBlocks.Val("<50% HP")} лечит до {DescriptionBlocks.Guard("49% HP")} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealBasePctPerSec * 100f, "0.##")}%–{DescriptionBlocks.Num((MetalBatTalents.UnbrokenHealBasePctPerSec + MetalBatTalents.UnbrokenHealSpiritPctPerSec) * 100f, "0.##")}% макс. HP/с)")}; предел за раунд — {DescriptionBlocks.Val($"{DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealBaseRoundCapFraction * 100f, "0.#")}%")} + {DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 100f, "0.##")}% макс. HP за 1 ед. набранного Духа {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 10000f, "0.#")}% за 100 Духа, максимум {DescriptionBlocks.Num(MetalBatTalents.UnbrokenHealMaxRoundCapFraction * 100f, "0")}% · остаток виден на индикаторе эффекта)")}.",
                        $"При смертельном уроне {DescriptionBlocks.Muted("(1 раз за раунд, пока есть Дух)")} остаётся на {DescriptionBlocks.Guard("1 HP")}: Дух расходуется по {DescriptionBlocks.Val($"{DescriptionBlocks.Num(MetalBatTalents.UnbrokenUndyingDrainEarly, "0")}/с")} первые {DescriptionBlocks.Sec(MetalBatTalents.UnbrokenUndyingEscalationTime, "0")} и по {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(MetalBatTalents.UnbrokenUndyingDrainLate, "0")}/с")} после {DescriptionBlocks.Sec(MetalBatTalents.UnbrokenUndyingEscalationTime, "0")} {DescriptionBlocks.Muted($"(гарантированная смерть при 0 Духа или через {DescriptionBlocks.Sec(MetalBatTalents.UnbrokenUndyingMaxDuration, "0")}; Часы Данте не воскрешают после этой смерти)")}.")
                    .TalentPoints("red", "T · НЕ УПАЛ", "Hud/metal_bat_t",
                        $"Мгновенная стойка контратаки {DescriptionBlocks.Guard("1\u00A0с")} {DescriptionBlocks.Muted("(КД 25\u00A0с, LVL 3)")}: доступна только в бессмертии или при {DescriptionBlocks.Val("<50% HP")}.",
                        $"При вражеском ударе от {DescriptionBlocks.Val(DescriptionBlocks.Num(MetalBatTUnbroken.DefaultCounterMinDamage, "0"))} или накоплении {DescriptionBlocks.Val(DescriptionBlocks.Num(MetalBatTUnbroken.DefaultCounterAccumulatedDamage, "0"))} урона за время стойки блокирует решающий удар, обрывает рывок и подготовку атакующего, оглушает его на {DescriptionBlocks.Ctrl("0.66\u00A0с")} и переносит Стальную Биту за спину цели.",
                        $"Замах {DescriptionBlocks.Val("0.58\u00A0с")} {DescriptionBlocks.Muted("(защита LVL 3 на 360°, иммунитет к отбрасыванию; расход Духа в бессмертии приостановлен)")}, тратит весь Дух: {DescriptionBlocks.Accent("1.65–3.9 × СИЛ")} {DescriptionBlocks.Muted("(маг., от недостающего HP · +0.75% за 1 Духа)")}, радиус {DescriptionBlocks.Val("310")}, оглушение {DescriptionBlocks.Ctrl("1.05\u00A0с")}, отбрасывание {DescriptionBlocks.Val("220")}.")
                    .ToString(),
                MetalBatTalents.Technicality => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/metal_bat_e2", "ЛОВЛЮ!")
                    .AbilityIcon("Q", "Hud/metal_bat_q", "Хоум-ран")
                    .AbilityIcon("E", "Hud/metal_bat_e", "Наскок")
                    .AbilityIcon("R", "Hud/metal_bat_r", "Избиение Дракона")
                    .AbilityIcon("D", "Hud/metal_bat_d", "Боевой Дух и Глаз Бэттера")
                    .Summary("Открывает перехват T «ЛОВЛЮ!», усиливает «Хоум-ран» (Q), увеличивает число объектов E и R и расширяет «Глаз Бэттера» (D).")
                    .TalentPoints("red", "T · ЛОВЛЮ!", "Hud/metal_bat_e2",
                        $"Подготовка {DescriptionBlocks.Val("0.14\u00A0с")} · КД {DescriptionBlocks.Val("18.75\u00A0с")} · дальность {DescriptionBlocks.Val("1650")} · {DescriptionBlocks.Val("LVL 2")}: мгновенный перенос к последнему отброшенному герою, запущенному объекту или отбитому снаряду {DescriptionBlocks.Muted("(в полёте или в течение 0.75\u00A0с после удара)")}.",
                        $"По снаряду или объекту: удар по земле в радиусе {DescriptionBlocks.Val("280")} на {DescriptionBlocks.Accent("1.35 × СИЛ")} {DescriptionBlocks.Muted("(маг.)")}, оглушение {DescriptionBlocks.Ctrl("0.65\u00A0с")}, отбрасывание {DescriptionBlocks.Val("210")}.",
                        $"По герою: 1-е нажатие отбивает врага обратно ({DescriptionBlocks.Accent("0.9 × СИЛ")}, оглушение {DescriptionBlocks.Ctrl("0.3\u00A0с")}, отбрасывание {DescriptionBlocks.Val("420")}) и открывает 2-е нажатие {DescriptionBlocks.Muted($"(до {DescriptionBlocks.Sec(MetalBatTCatch.Stage1MaxDuration, "0.#")})")} для удара по земле.")
                    .TalentPoints("red", "МАСТЕРСТВО БИТЫ (Q / E / R / D)", "Hud/metal_bat_q",
                        $"«Хоум-ран» (Q): перезарядка {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(MetalBatTalents.TechnicalityQCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(6 → 4.5\u00A0с)")}, урон увеличен до {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(MetalBatTalents.TechnicalityQDamageMultiplier, "0.##")} × СИЛ")} {DescriptionBlocks.Muted("(1.38 → 1.73 × СИЛ)")}.",
                        $"«Наскок» (E, {DescriptionBlocks.Val($"{MetalBatE.MaxPropsPerDash} → {MetalBatE.MaxPropsPerDash + MetalBatTalents.TechnicalityBonusProps}")}) и «Избиение Дракона» (R, {DescriptionBlocks.Val($"{MetalBatR.MaxPropsLaunched} → {MetalBatR.MaxPropsLaunched + MetalBatTalents.TechnicalityBonusProps}")}) запускают на {DescriptionBlocks.Val($"+{MetalBatTalents.TechnicalityBonusProps}")} объект больше; R подбрасывает {DescriptionBlocks.Val("3")} объекта вместо {DescriptionBlocks.Val("2")}.",
                        $"Запущенные объекты (Q / E / R / G): прямое попадание по врагу оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(MetalBatTalents.TechnicalityPropStunDuration))}.",
                        $"«Глаз Бэттера» (D): замедление чужих снарядов действует на все {DescriptionBlocks.Val("360°")} вокруг Стальной Биты {DescriptionBlocks.Muted("(160° → 360°)")}.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
