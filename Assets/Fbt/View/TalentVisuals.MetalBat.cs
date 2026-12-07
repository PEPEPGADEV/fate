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
                MetalBatTalents.HeavyAlloy =>
                    $"Увеличивает максимальное здоровье на +{MetalBatTalents.HeavyAlloyMaxHealthBonus:0} и Силу на +{MetalBatTalents.HeavyAlloyStrengthBonus:0}.",
                MetalBatTalents.TemperedBat =>
                    $"Дальность отбрасывания Q и E увеличена на +{MetalBatTalents.TemperedBatKnockbackBonus:0} u; впечатанные в стену враги замедляются на −{MetalBatTalents.TemperedBatSlowPct:0}% на {MetalBatTalents.TemperedBatCrippleDuration:0.#} с.",
                MetalBatTalents.CurbRicochet =>
                    $"Запущенные объекты улицы 1 раз рикошетят от стен и после отскока наносят на +{Mathf.RoundToInt(MetalBatTalents.CurbRicochetBankDamageBonus * 100f)}% больше урона.",
                MetalBatTalents.UrbanArsenal =>
                    $"Запущенные объекты улицы летят на +{Mathf.RoundToInt((MetalBatTalents.UrbanArsenalSpeedScale - 1f) * 100f)}% быстрее и при столкновении с врагом разлетаются шрапнелью по остальным врагам в радиусе {MetalBatTalents.UrbanArsenalShrapnelRadius:0} u ({Mathf.RoundToInt(MetalBatTalents.UrbanArsenalShrapnelDamageRatio * 100f)}% урона и стан {MetalBatTalents.UrbanArsenalShrapnelStun:0.##} с).",
                MetalBatTalents.RecklessCharge =>
                    $"Дальность рывка «Наскок» (E) увеличена на +{MetalBatTalents.RecklessChargeEDashBonus:0} u; попадание по вражескому герою или запуск объекта во время E даёт барьер на {MetalBatTalents.RecklessChargeBarrierPct * 100f:0}% макс. HP на {MetalBatTalents.RecklessChargeBarrierDuration:0.#} с.",
                MetalBatTalents.StreetTough =>
                    $"Прирост Боевого Духа от получаемого урона увеличен на +{Mathf.RoundToInt((MetalBatTalents.StreetToughSpiritTakenScale - 1f) * 100f)}%, а задержка до его спада вне боя увеличена на +{MetalBatTalents.StreetToughDecayDelayBonus:0.#} с.",
                MetalBatTalents.PitchKing =>
                    $"«Использование окружения» (W) получает +{MetalBatTalents.PitchKingBonusCharges} макс. заряд (2 → 3), а подброшенные в воздух объекты от W и R повышаются до щитов LVL 2.",
                MetalBatTalents.SpiritGrip =>
                    $"Отбитые вражеские снаряды наносят на +{Mathf.RoundToInt(MetalBatTalents.SpiritGripBattedDamageBonus * 100f)}% больше урона; отбивание вражеского снаряда или попадание запущенным объектом по врагу даёт +{MetalBatTalents.SpiritGripBatSpirit:0} Духа (вместо +8), а отбивание любого снаряда или объекта даёт +{MetalBatTalents.SpiritGripHastePct:0}% скорости бега на {MetalBatTalents.SpiritGripHasteDuration:0.#} с.",
                MetalBatTalents.Baseball =>
                    $"Отбивание подброшенного W или R объекта мгновенно откатывает перезарядку «Хоум-рана» (Q) (при 2 зарядах Q срабатывает, когда зарядов не осталось). Каждый последующий такой снаряд, выпущенный в течение {MetalBatTalents.BaseballChainWindow:0.#} с после предыдущего, наносит на −{Mathf.RoundToInt(MetalBatTalents.BaseballDamagePenaltyStep * 100f)}% меньше урона (до −{Mathf.RoundToInt(MetalBatTalents.BaseballDamagePenaltyStep * MetalBatTalents.BaseballMaxPenaltySteps * 100f)}%).",
                MetalBatTalents.HeavyBall =>
                    $"• Открывает активную D — «Тяжёлый мяч»: таргетный апперкот (дальность 350 u, LVL 2), подбрасывающий врага вверх на {MetalBatTalents.HeavyBallLaunchDuration:0.##} с.\n" +
                    $"• Сверх-удар Q: удар «Хоум-раном» (Q) по подброшенной цели бьёт её как объект (+1 LVL, доп. урон, полёт на {MetalBatTalents.HeavyBallQKnockbackDistance:0} u) — все враги, задетые на пути, летят вместе с ней!",
                MetalBatTalents.HurricaneTornado =>
                    $"• Длительность и защита (F): «Дикий Торнадо» длится на +{MetalBatTalents.HurricaneTornadoDurationBonus:0.#} с дольше и повышает уровень защиты и отражения снарядов на +{MetalBatTalents.HurricaneTornadoDeflectLevelBonus} LVL (до LVL 3).\n" +
                    $"• Напор: во время вращения даёт дополнительно +{MetalBatTalents.HurricaneTornadoMoveSpeedBonusPct:0}% скорости бега и невосприимчивость к замедлениям скорости передвижения (не влияет на замедление времени).",
                MetalBatTalents.ProAthlete =>
                    "• Точность удара: отбрасывание снарядов, уличных объектов и вражеских героев летит точно в ту точку, куда нажал Стальная Бита.\n" +
                    $"• Второй заряд Q: «Хоум-ран» (Q) получает +{MetalBatTalents.ProAthleteBonusQCharges} заряд (1 → 2 заряда).\n" +
                    $"• Быстрый замах: ускоряет каст «Хоум-рана» (Q) на +{Mathf.RoundToInt((MetalBatTalents.ProAthleteQCastSpeedScale - 1f) * 100f)}%.",
                MetalBatTalents.UnbrokenSpirit =>
                    $"• Предел Боевого Духа: повышает максимум Духа со 100 до {MetalBatTalents.UnbrokenSpiritMaxSpirit:0}, ускоряет его набор на +{Mathf.RoundToInt((MetalBatTalents.UnbrokenSpiritGainScale - 1f) * 100f)}% и даёт дополнительно +{MetalBatTalents.UnbrokenSpiritExtraStrengthPer10:0.#} Силы за каждые 10 Духа.\n" +
                    $"• Стойкость и лечение: Дух даёт до +{Mathf.RoundToInt(MetalBatTalents.UnbrokenSpiritMaxMagicResist * 100f)}% маг. сопротивления (при {MetalBatTalents.UnbrokenSpiritMaxSpirit:0} Духа) и при <50% HP лечит вплоть до 49% HP ({MetalBatTalents.UnbrokenHealBasePctPerSec * 100f:0.#}%–{(MetalBatTalents.UnbrokenHealBasePctPerSec + MetalBatTalents.UnbrokenHealSpiritPctPerSec) * 100f:0.#}% макс. HP/с). Лимит лечения за раунд: {MetalBatTalents.UnbrokenHealBaseRoundCapFraction * 100f:0}% макс. HP + {MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 100f:0.##}% макс. HP за 1 ед. набранного за раунд Духа (+{MetalBatTalents.UnbrokenHealCapFractionPerSpirit * 10000f:0.#}% за 100 Духа, потолок {MetalBatTalents.UnbrokenHealMaxRoundCapFraction * 100f:0}% макс. HP; остаток виден на баффе).\n" +
                    $"• Бессмертие при смерти: остаётся на 1 HP, пока есть Дух ({MetalBatTalents.UnbrokenUndyingDrainEarly:0}/с первые 5 с, {MetalBatTalents.UnbrokenUndyingDrainLate:0}/с после 5 с; гарантированная смерть при 0 Духа или спустя {MetalBatTalents.UnbrokenUndyingMaxDuration:0} с).\n" +
                    "• Открывает T — «НЕ УПАЛ» (КД 20 с): мгновенная стойка контратаки (1.0 с, доступна в бессмертии или при <50% HP). Блокирует вражеский урон, телепортируется за спину атакующего, заряжает удар (0.58 с, защита LVL 3, иммунитет к станам и отбрасыванию) и полностью тратит Боевой Дух ради сокрушительного удара (+0.75% урона за каждую единицу потраченного Духа, LVL 3).",
                MetalBatTalents.Technicality =>
                    "• Открывает T — «ЛОВЛЮ!» (КД 15 с): после удара по герою, объекту или снаряду позволяет мгновенно переместиться к нему (пока летит или сразу после попадания). На снаряде/объекте — слэм по земле; на герое — отбивает его обратно и даёт повторное нажатие для слэма!\n" +
                    $"• Мастерство биты (Q): уменьшает перезарядку Q на −{MetalBatTalents.TechnicalityQCooldownReduction:0.#} с и увеличивает урон Q до {MetalBatTalents.TechnicalityQDamageMultiplier:0.#}× СИЛ.\n" +
                    $"• Больше объектов (E и R): «Наскок» (E, {MetalBatE.MaxPropsPerDash} → {MetalBatE.MaxPropsPerDash + MetalBatTalents.TechnicalityBonusProps}) и «Избиение Дракона» (R, {MetalBatR.MaxPropsLaunched} → {MetalBatR.MaxPropsLaunched + MetalBatTalents.TechnicalityBonusProps}) запускают на +{MetalBatTalents.TechnicalityBonusProps} объект больше; R подбрасывает вверх 3 объекта-щита вместо 2.\n" +
                    "• Глаз Бэттера (D): пассивное замедление чужих снарядов работает на все 360° вокруг Стальной Биты.",
                _ => null,
            };
            return desc != null;
        }
    }
}
