using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        // Post-factum glowing conduits: lower hilt/fuller rail, upper exhaust rail, and clean bay->tube spurs.
        static readonly (int a, int b)[] LeiHengConduits =
        {
            (LeiHengTalents.TheThumb, LeiHengTalents.BiggerWeapons),
            (LeiHengTalents.BiggerWeapons, LeiHengTalents.ReloadMastery),
            (LeiHengTalents.ReloadMastery, LeiHengTalents.BeastlyInstinct),
            (LeiHengTalents.BeastlyInstinct, LeiHengTalents.LetsDance),
            (LeiHengTalents.LetsDance, LeiHengTalents.StaggeringStrength),
            (LeiHengTalents.StaggeringStrength, LeiHengTalents.BladeDeflection),
            (LeiHengTalents.BladeDeflection, LeiHengTalents.PowderChoke),
            (LeiHengTalents.CapoIIII, LeiHengTalents.TiantuiStarsBlade),
            (LeiHengTalents.TiantuiStarsBlade, LeiHengTalents.WingedTiger),
            (LeiHengTalents.WingedTiger, LeiHengTalents.UnrelentingHunt),
            (LeiHengTalents.UnrelentingHunt, LeiHengTalents.LeiHengRed),
            (LeiHengTalents.LeiHengRed, LeiHengTalents.TiantuiStar),
            (LeiHengTalents.ReloadMastery, LeiHengTalents.CapoIIII),
            (LeiHengTalents.BeastlyInstinct, LeiHengTalents.TiantuiStarsBlade),
            (LeiHengTalents.LetsDance, LeiHengTalents.WingedTiger),
            (LeiHengTalents.StaggeringStrength, LeiHengTalents.UnrelentingHunt),
            (LeiHengTalents.BladeDeflection, LeiHengTalents.LeiHengRed),
            (LeiHengTalents.PowderChoke, LeiHengTalents.TiantuiStar),
        };

        // Static sword-local (s, t) silhouettes traced from Lei Heng's Tiantui Star's Blade.
        static readonly Vector2[] LhPommelOuter =
        {
            new Vector2(0.005f, -0.016f), new Vector2(0.022f, -0.025f), new Vector2(0.046f, -0.018f),
            new Vector2(0.046f, 0.018f), new Vector2(0.022f, 0.025f), new Vector2(0.005f, 0.016f),
        };
        static readonly Vector2[] LhPommelInner =
        {
            new Vector2(0.016f, -0.008f), new Vector2(0.025f, -0.013f), new Vector2(0.037f, -0.009f),
            new Vector2(0.037f, 0.009f), new Vector2(0.025f, 0.013f), new Vector2(0.016f, 0.008f),
        };
        static readonly Vector2[] LhHandleBody =
        {
            new Vector2(0.044f, -0.019f), new Vector2(0.258f, -0.018f),
            new Vector2(0.258f, 0.018f), new Vector2(0.044f, 0.019f),
        };
        static readonly Vector2[] LhHandleGlow =
        {
            new Vector2(0.012f, -0.022f), new Vector2(0.258f, -0.019f),
            new Vector2(0.258f, 0.019f), new Vector2(0.012f, 0.022f),
        };
        static readonly Vector2[] LhTriggerGuard =
        {
            new Vector2(0.252f, -0.018f), new Vector2(0.275f, -0.062f), new Vector2(0.336f, -0.064f),
            new Vector2(0.348f, -0.052f), new Vector2(0.348f, -0.036f), new Vector2(0.334f, -0.036f),
            new Vector2(0.326f, -0.051f), new Vector2(0.284f, -0.050f), new Vector2(0.266f, -0.018f),
        };
        static readonly Vector2[] LhTrigger =
        {
            new Vector2(0.295f, -0.024f), new Vector2(0.304f, -0.043f),
            new Vector2(0.313f, -0.041f), new Vector2(0.307f, -0.024f),
        };
        static readonly Vector2[] LhCollar =
        {
            new Vector2(0.256f, -0.022f), new Vector2(0.296f, -0.035f),
            new Vector2(0.296f, 0.035f), new Vector2(0.256f, 0.022f),
        };
        static readonly Vector2[] LhDrumBody =
        {
            new Vector2(0.295f, -0.046f), new Vector2(0.306f, -0.053f), new Vector2(0.404f, -0.053f),
            new Vector2(0.413f, -0.044f), new Vector2(0.413f, 0.044f), new Vector2(0.404f, 0.052f),
            new Vector2(0.306f, 0.052f), new Vector2(0.295f, 0.044f),
        };
        static readonly Vector2[] LhReceiverLatch =
        {
            new Vector2(0.332f, -0.055f), new Vector2(0.414f, -0.055f),
            new Vector2(0.414f, -0.034f), new Vector2(0.332f, -0.034f),
        };
        static readonly Vector2[] LhReceiverPin =
        {
            new Vector2(0.354f, -0.048f), new Vector2(0.376f, -0.048f),
            new Vector2(0.376f, -0.042f), new Vector2(0.354f, -0.042f),
        };
        static readonly Vector2[] LhBolster =
        {
            new Vector2(0.411f, -0.058f), new Vector2(0.428f, -0.058f),
            new Vector2(0.428f, 0.043f), new Vector2(0.411f, 0.043f),
        };
        static readonly Vector2[] LhTipGrain =
        {
            new Vector2(0.922f, 0.046f), new Vector2(0.948f, 0.052f),
            new Vector2(0.962f, 0.072f), new Vector2(0.934f, 0.078f),
        };
        static readonly float[] LhDrumFluteT = { -0.030f, -0.008f, 0.015f, 0.035f };
        static readonly float[] LhVentCols = { -0.50f, 0.00f, 0.50f };

        static readonly Vector2[] LhBladeAuraPoly = BuildLhBladeAuraPoly();
        static readonly Vector2[] LhGoldEdgePoly = BuildLhGoldEdgePoly();
        static readonly Vector2[] LhEdgeBevelLine = BuildLhEdgeBevelLine();
        static readonly Vector2[] LhTipWedgePoly = BuildLhTipWedgePoly();
        static readonly Vector2[][] LhBayPolys = BuildLhBayPolys();
        static readonly Vector2[][] LhBayGrainA = BuildLhBayGrains(upper: false);
        static readonly Vector2[][] LhBayGrainB = BuildLhBayGrains(upper: true);
        static readonly Vector2[][] LhTubeBarrels = BuildLhTubeBarrels();
        static readonly Vector2[][] LhTubeHighlights = BuildLhTubeHighlights();
        static readonly Vector2[][] LhTubeBottomCollars = BuildLhTubeCollars(top: false);
        static readonly Vector2[][] LhTubeTopCollars = BuildLhTubeCollars(top: true);

        // Palette: burnished brass, blood-crimson Damascus steel, burgundy gunmetal, and awakened/tier-lit states.
        static readonly Color LhBgCutout = new Color(0.031f, 0.039f, 0.067f, 1.00f);
        static readonly Color LhGoldBase = new Color(0.76f, 0.66f, 0.33f, 1.00f);
        static readonly Color LhGoldMuted = new Color(0.64f, 0.54f, 0.28f, 1.00f);
        static readonly Color LhGoldAwakened = new Color(0.97f, 0.87f, 0.49f, 1.00f);
        static readonly Color LhGoldHover = new Color(0.99f, 0.91f, 0.57f, 1.00f);
        static readonly Color LhGoldBevel = new Color(0.97f, 0.91f, 0.62f, 0.90f);
        static readonly Color LhRejectFill = new Color(0.90f, 0.24f, 0.26f, 1.00f);
        static readonly Color LhGlowForge = new Color(0.86f, 0.30f, 0.14f, 1.00f);
        static readonly Color LhGlowAwakened = new Color(0.95f, 0.42f, 0.32f, 1.00f);
        static readonly Color LhGlowHoverWarm = new Color(0.98f, 0.86f, 0.68f, 1.00f);
        static readonly Color LhGlowAmber = new Color(0.96f, 0.66f, 0.15f, 1.00f);
        static readonly Color LhGlowCrimson = new Color(0.94f, 0.24f, 0.22f, 1.00f);

        static EmblemPartState LeiHengPart(ushort mask, ushort availMask, int idx, int hoveredIdx, int rejectedIdx) =>
            new EmblemPartState(Loadouts.LeiHeng, mask, availMask, idx, hoveredIdx, rejectedIdx);

        static void DrawLeiHengSwordStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            float w = rect.width, h = rect.height;
            float scaleNorm = Mathf.Clamp(LeiHengStageScale(w, h), 0.72f, 1.30f);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var sHandle = LeiHengPart(mask, availMask, LeiHengTalents.TheThumb, hoveredNodeIndex, rejectedNodeIndex);
            var sDrum = LeiHengPart(mask, availMask, LeiHengTalents.BiggerWeapons, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Ambient forge aura behind the entire sword + active awakened/gold/crimson glows.
            DrawLhPolygonGlow(p, LhBladeAuraPoly, w, h, scaleNorm, 0.85f, LhGlowForge);
            DrawLhPolygonGlow(p, LhDrumBody, w, h, scaleNorm, 0.80f, LhGlowForge);
            DrawLhPolygonGlow(p, LhHandleBody, w, h, scaleNorm, 0.60f, LhGlowForge);
            if (sHandle.Unlocked || sHandle.Hovered || sHandle.Rejected)
                DrawLhPolygonGlow(p, LhHandleGlow, w, h, scaleNorm, sHandle.Hovered ? 1.45f : 1.25f,
                    sHandle.Rejected ? LhGlowCrimson : sHandle.Unlocked ? LhGlowAwakened : LhGlowHoverWarm);
            if (sDrum.Unlocked || sDrum.Hovered || sDrum.Rejected)
                DrawLhPolygonGlow(p, LhDrumBody, w, h, scaleNorm, sDrum.Hovered ? 1.50f : 1.30f,
                    sDrum.Rejected ? LhGlowCrimson : sDrum.Unlocked ? LhGlowAwakened : LhGlowHoverWarm);

            for (int bi = 0; bi < LeiHengBayNodeIndices.Length; bi++)
            {
                var sb = LeiHengPart(mask, availMask, LeiHengBayNodeIndices[bi], hoveredNodeIndex, rejectedNodeIndex);
                if (sb.Unlocked || sb.Hovered || sb.Rejected)
                    DrawLhPolygonGlow(p, LhBayPolys[bi], w, h, scaleNorm, sb.Hovered ? 1.45f : 1.25f,
                        sb.Rejected ? LhGlowCrimson : sb.Unlocked ? LhGlowAwakened : LhGlowHoverWarm);
            }
            for (int ti = 0; ti < LeiHengTubeNodeIndices.Length; ti++)
            {
                var st = LeiHengPart(mask, availMask, LeiHengTubeNodeIndices[ti], hoveredNodeIndex, rejectedNodeIndex);
                if (st.Excluded && !st.Hovered) continue;
                if (st.Unlocked || st.Hovered || st.Rejected)
                {
                    bool isRed = ti >= 4;
                    var tint = st.Rejected || isRed ? LhGlowCrimson : LhGlowAmber;
                    float boost = st.Rejected ? 1.80f : st.Hovered ? (st.Excluded ? 0.40f : 1.85f) : 1.55f;
                    DrawLhPolygonGlow(p, LhTubeBarrels[ti], w, h, scaleNorm, boost, tint);
                }
            }

            // 2. Pommel ring + wrapped handle (White: The Thumb).
            DrawLhHandle(p, w, h, scaleNorm, sHandle);

            // 3. Trigger guard + fluted burgundy revolver drum (White: Bigger Weapons).
            DrawLhDrum(p, w, h, scaleNorm, sDrum);

            // 4. Gold bolster, sweeping curved gold Dadao cutting edge, and decorative blade tip wedge.
            FillLhPoly(p, LhBolster, w, h, LhGoldBase);
            StrokeLhPoly(p, LhBolster, w, h, new Color(0.95f, 0.87f, 0.56f, 0.72f), 0.9f * scaleNorm);
            FillLhPoly(p, LhGoldEdgePoly, w, h, LhGoldBase);
            StrokeLhPath(p, LhEdgeBevelLine, w, h, LhGoldBevel, 1.5f * scaleNorm);

            FillLhPoly(p, LhTipWedgePoly, w, h, new Color(0.18f, 0.055f, 0.075f, 1.00f));
            FillLhPoly(p, LhTipGrain, w, h, new Color(0.36f, 0.09f, 0.12f, 0.80f));
            StrokeLhPoly(p, LhTipWedgePoly, w, h, new Color(0.42f, 0.14f, 0.16f, 0.60f), 0.85f * scaleNorm);

            // 5. Six crimson Damascus blade bays (White: 0, 1, 2, 5, 6, 7).
            for (int bi = 0; bi < LeiHengBayNodeIndices.Length; bi++)
                DrawLhBladeBay(p, bi, w, h, scaleNorm, LeiHengPart(mask, availMask, LeiHengBayNodeIndices[bi], hoveredNodeIndex, rejectedNodeIndex));

            // 6. Six perforated exhaust tubes (4 Yellow: 8..11; 2 Red: 12..13).
            for (int ti = 0; ti < LeiHengTubeNodeIndices.Length; ti++)
                DrawLhTube(p, ti, w, h, scaleNorm, LeiHengPart(mask, availMask, LeiHengTubeNodeIndices[ti], hoveredNodeIndex, rejectedNodeIndex));

            // 7. Post-factum dual-rail glowing conduits + crisp diamond gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawLhConduits(p, w, h, scaleNorm, tree, mask, hoveredNodeIndex);
                p.lineJoin = LineJoin.Miter;
                for (int i = 0; i < tree.Count; i++)
                {
                    var node = tree[i];
                    var s = LeiHengPart(mask, availMask, node.Index, hoveredNodeIndex, rejectedNodeIndex);
                    var center = LeiHengMapPoint(node.LayoutX, node.LayoutY, w, h);
                    DrawEmblemGemMarker(p, center, node.Tier, scaleNorm, s);
                }
                p.lineJoin = LineJoin.Round;
            }
        }

        static void DrawLhHandle(Painter2D p, float w, float h, float scaleNorm, EmblemPartState s)
        {
            Color pomCol = s.Rejected ? LhRejectFill
                : s.Unlocked ? LhGoldAwakened
                : s.Hovered ? LhGoldHover
                : s.Available ? LhGoldBase : LhGoldMuted;
            FillLhPoly(p, LhPommelOuter, w, h, pomCol);
            if (s.Unlocked || s.Hovered || s.Rejected)
                StrokeLhPoly(p, LhPommelOuter, w, h, s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.95f) : new Color(1f, 0.96f, 0.78f, 0.88f), 1.3f * scaleNorm);
            FillLhPoly(p, LhPommelInner, w, h, LhBgCutout);

            Color fill = s.Rejected ? LhRejectFill
                : s.Unlocked ? new Color(0.62f, 0.13f, 0.165f, 1.00f)
                : s.Hovered ? new Color(0.47f, 0.16f, 0.19f, 1.00f)
                : s.Available ? new Color(0.28f, 0.095f, 0.12f, 1.00f)
                : new Color(0.21f, 0.085f, 0.11f, 1.00f);
            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                : s.Hovered ? new Color(1f, 0.96f, 0.84f, 0.95f)
                : s.Unlocked ? new Color(1.00f, 0.88f, 0.74f, 0.88f)
                : new Color(0.42f, 0.21f, 0.23f, 0.72f);
            FillLhPoly(p, LhHandleBody, w, h, fill);

            Color wrapA = new Color(0.10f, 0.03f, 0.04f, 0.94f);
            Color wrapB = new Color(0.10f, 0.03f, 0.04f, 0.62f);
            Color wrapHi = new Color(0.98f, 0.76f, 0.52f, 0.62f);
            for (int k = 0; k < 8; k++)
            {
                float sa = 0.054f + k * 0.024f;
                float sb = sa + 0.016f;
                StrokeLhSeg(p, sa, -0.018f, sb, 0.018f, w, h, wrapA, 2.0f * scaleNorm);
                StrokeLhSeg(p, sb, -0.018f, sa, 0.018f, w, h, wrapB, 1.2f * scaleNorm);
                if (s.Unlocked)
                    StrokeLhSeg(p, sa + 0.004f, -0.016f, sb + 0.004f, 0.016f, w, h, wrapHi, 1.05f * scaleNorm);
            }
            StrokeLhPoly(p, LhHandleBody, w, h, rim, (s.Hovered || s.Rejected ? 1.9f : s.Unlocked ? 1.55f : 0.9f) * scaleNorm);
        }

        static void DrawLhDrum(Painter2D p, float w, float h, float scaleNorm, EmblemPartState s)
        {
            Color tgCol = s.Rejected ? LhRejectFill
                : s.Unlocked ? LhGoldAwakened
                : s.Hovered ? LhGoldHover
                : s.Available ? LhGoldBase : LhGoldMuted;
            FillLhPoly(p, LhTriggerGuard, w, h, tgCol);
            FillLhPoly(p, LhTrigger, w, h, tgCol);

            Color fill = s.Rejected ? LhRejectFill
                : s.Unlocked ? new Color(0.46f, 0.19f, 0.23f, 1.00f)
                : s.Hovered ? new Color(0.43f, 0.26f, 0.29f, 1.00f)
                : s.Available ? new Color(0.24f, 0.135f, 0.16f, 1.00f)
                : new Color(0.18f, 0.115f, 0.14f, 1.00f);
            Color dark = s.Rejected ? new Color(0.62f, 0.14f, 0.16f, 1.00f)
                : s.Unlocked ? new Color(0.23f, 0.08f, 0.105f, 1.00f)
                : s.Hovered ? new Color(0.28f, 0.16f, 0.18f, 1.00f)
                : new Color(0.11f, 0.065f, 0.085f, 1.00f);
            Color spec = s.Unlocked ? new Color(1.00f, 0.87f, 0.72f, 0.92f)
                : s.Hovered ? new Color(0.84f, 0.66f, 0.68f, 0.85f)
                : new Color(0.38f, 0.27f, 0.30f, 0.74f);
            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                : s.Hovered ? new Color(1f, 0.96f, 0.84f, 0.96f)
                : s.Unlocked ? new Color(1.00f, 0.88f, 0.74f, 0.90f)
                : new Color(0.40f, 0.30f, 0.32f, 0.76f);

            FillLhPoly(p, LhCollar, w, h, dark);
            FillLhPoly(p, LhDrumBody, w, h, fill);
            for (int i = 0; i < LhDrumFluteT.Length; i++)
            {
                float ft = LhDrumFluteT[i];
                FillLhRect(p, 0.314f, ft - 0.006f, 0.396f, ft + 0.006f, w, h, dark);
                if (s.Unlocked)
                    StrokeLhSeg(p, 0.316f, ft + 0.0065f, 0.394f, ft + 0.0065f, w, h, new Color(1.00f, 0.84f, 0.66f, 0.52f), 1.0f * scaleNorm);
            }
            StrokeLhSeg(p, 0.306f, 0.004f, 0.404f, 0.004f, w, h, spec, (s.Unlocked ? 2.5f : 1.9f) * scaleNorm);
            FillLhPoly(p, LhReceiverLatch, w, h, dark);
            FillLhPoly(p, LhReceiverPin, w, h, tgCol);
            StrokeLhPoly(p, LhDrumBody, w, h, rim, (s.Hovered || s.Rejected ? 2.0f : s.Unlocked ? 1.65f : 1.0f) * scaleNorm);
        }

        static void DrawLhBladeBay(Painter2D p, int bi, float w, float h, float scaleNorm, EmblemPartState s)
        {
            Color fill = s.Rejected ? LhRejectFill
                : s.Unlocked ? new Color(0.54f, 0.095f, 0.125f, 1.00f)
                : s.Hovered ? new Color(0.40f, 0.13f, 0.155f, 1.00f)
                : s.Available ? new Color(0.21f, 0.06f, 0.08f, 1.00f)
                : new Color(0.15f, 0.055f, 0.075f, 1.00f);
            Color grain = s.Rejected ? new Color(1.00f, 0.46f, 0.44f, 0.65f)
                : s.Unlocked ? new Color(0.90f, 0.25f, 0.22f, 0.92f)
                : s.Hovered ? new Color(0.62f, 0.21f, 0.24f, 0.72f)
                : s.Available ? new Color(0.39f, 0.095f, 0.12f, 0.80f)
                : new Color(0.26f, 0.08f, 0.105f, 0.76f);
            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                : s.Hovered ? new Color(1f, 0.96f, 0.84f, 0.95f)
                : s.Unlocked ? new Color(1.00f, 0.88f, 0.74f, 0.88f)
                : new Color(0.36f, 0.15f, 0.17f, 0.68f);

            FillLhPoly(p, LhBayPolys[bi], w, h, fill);
            FillLhPoly(p, LhBayGrainA[bi], w, h, grain);
            FillLhPoly(p, LhBayGrainB[bi], w, h, grain);
            if (s.Unlocked)
            {
                // Forged ember glint running along the awakened Damascus marbling.
                var glint = new Color(1.00f, 0.78f, 0.56f, 0.74f);
                var ga = LhBayGrainA[bi];
                var gb = LhBayGrainB[bi];
                StrokeLhSeg(p, ga[0].x, ga[0].y, ga[2].x, ga[2].y, w, h, glint, 1.35f * scaleNorm);
                StrokeLhSeg(p, gb[0].x, gb[0].y, gb[2].x, gb[2].y, w, h, glint, 1.35f * scaleNorm);
            }
            StrokeLhPoly(p, LhBayPolys[bi], w, h, rim, (s.Hovered || s.Rejected ? 1.9f : s.Unlocked ? 1.5f : 0.9f) * scaleNorm);
        }

        static void DrawLhTube(Painter2D p, int ti, float w, float h, float scaleNorm, EmblemPartState s)
        {
            bool isRed = ti >= 4;
            Color fill, hiStrip, collar, rim, vent;

            if (s.Rejected)
            {
                fill = LhRejectFill;
                hiStrip = new Color(1.00f, 0.44f, 0.42f, 1.00f);
                collar = new Color(0.98f, 0.36f, 0.36f, 1.00f);
                rim = new Color(1.00f, 0.72f, 0.70f, 0.98f);
                vent = new Color(1.00f, 0.86f, 0.78f, 1.00f);
            }
            else if (s.Excluded)
            {
                fill = new Color(0.20f, 0.16f, 0.17f, 1.00f);
                hiStrip = new Color(0.25f, 0.20f, 0.21f, 1.00f);
                collar = new Color(0.15f, 0.12f, 0.13f, 1.00f);
                rim = s.Hovered ? new Color(0.56f, 0.32f, 0.34f, 0.72f) : new Color(0.30f, 0.22f, 0.23f, 0.72f);
                vent = new Color(0.08f, 0.06f, 0.07f, 0.90f);
            }
            else if (isRed)
            {
                fill = s.Unlocked ? new Color(0.88f, 0.19f, 0.20f, 1.00f)
                    : s.Hovered ? new Color(0.96f, 0.38f, 0.31f, 1.00f)
                    : s.Available ? new Color(0.78f, 0.58f, 0.31f, 1.00f)
                    : new Color(0.71f, 0.53f, 0.27f, 1.00f);
                hiStrip = s.Unlocked ? new Color(1.00f, 0.45f, 0.40f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.58f, 0.49f, 1.00f)
                    : new Color(0.87f, 0.69f, 0.40f, 1.00f);
                collar = s.Unlocked ? new Color(1.00f, 0.49f, 0.44f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.60f, 0.49f, 1.00f)
                    : new Color(0.57f, 0.40f, 0.20f, 1.00f);
                rim = s.Hovered ? new Color(1.00f, 0.84f, 0.80f, 0.98f)
                    : s.Unlocked ? new Color(1.00f, 0.62f, 0.59f, 0.94f)
                    : new Color(0.91f, 0.72f, 0.45f, 0.80f);
                vent = s.Unlocked ? new Color(1.00f, 0.96f, 0.80f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.78f, 0.58f, 0.95f)
                    : new Color(0.23f, 0.055f, 0.065f, 0.94f);
            }
            else
            {
                fill = s.Unlocked ? new Color(0.97f, 0.82f, 0.30f, 1.00f)
                    : s.Hovered ? new Color(0.98f, 0.91f, 0.53f, 1.00f)
                    : s.Available ? new Color(0.78f, 0.68f, 0.34f, 1.00f)
                    : new Color(0.70f, 0.60f, 0.30f, 1.00f);
                hiStrip = s.Unlocked ? new Color(1.00f, 0.94f, 0.57f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.97f, 0.72f, 1.00f)
                    : new Color(0.86f, 0.77f, 0.42f, 1.00f);
                collar = s.Unlocked ? new Color(1.00f, 0.94f, 0.59f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.96f, 0.70f, 1.00f)
                    : new Color(0.56f, 0.48f, 0.22f, 1.00f);
                rim = s.Hovered ? new Color(1.00f, 0.98f, 0.83f, 0.98f)
                    : s.Unlocked ? new Color(1.00f, 0.95f, 0.64f, 0.94f)
                    : new Color(0.91f, 0.82f, 0.48f, 0.80f);
                vent = s.Unlocked ? new Color(1.00f, 0.98f, 0.85f, 1.00f)
                    : s.Hovered ? new Color(1.00f, 0.88f, 0.50f, 0.94f)
                    : new Color(0.16f, 0.12f, 0.06f, 0.94f);
            }

            FillLhPoly(p, LhTubeBarrels[ti], w, h, fill);
            FillLhPoly(p, LhTubeHighlights[ti], w, h, hiStrip);
            StrokeLhPoly(p, LhTubeBarrels[ti], w, h, rim, (s.Hovered || s.Rejected ? 2.1f : s.Unlocked ? 1.65f : 0.95f) * scaleNorm);
            FillLhPoly(p, LhTubeBottomCollars[ti], w, h, collar);
            FillLhPoly(p, LhTubeTopCollars[ti], w, h, collar);

            float sc = LeiHengTubeCenters[ti];
            float tBot = LhBladeEdgeInnerT(sc) - 0.003f;
            float tTop = LhBladeSpineT(sc) + 0.017f;
            float tMid1 = tBot + (tTop - tBot) * 0.24f;
            float tMid2 = tBot + (tTop - tBot) * 0.72f;
            StrokeLhSeg(p, sc - LeiHengTubeHalfWidth, tMid1, sc + LeiHengTubeHalfWidth, tMid1, w, h, collar, 1.4f * scaleNorm);
            StrokeLhSeg(p, sc - LeiHengTubeHalfWidth, tMid2, sc + LeiHengTubeHalfWidth, tMid2, w, h, collar, 1.4f * scaleNorm);

            // 3x3 perforated exhaust vents (ignite incandescently when unlocked/hovered).
            float dotR = 1.65f * scaleNorm;
            p.fillColor = vent;
            for (int r = 0; r < 3; r++)
            {
                float tv = tMid1 + (tMid2 - tMid1) * (0.23f + r * 0.27f);
                for (int c = 0; c < LhVentCols.Length; c++)
                {
                    var vp = LeiHengSwordToStage(sc + LhVentCols[c] * LeiHengTubeHalfWidth, tv, w, h);
                    p.BeginPath();
                    p.Arc(vp, dotR, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();
                }
            }
        }

        static void DrawLhConduits(
            Painter2D p, float w, float h, float scaleNorm,
            IReadOnlyList<TalentNodeDef> tree, ushort mask, int hoveredDefIdx)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < LeiHengConduits.Length; i++)
                {
                    var (aIdx, bIdx) = LeiHengConduits[i];
                    if ((uint)aIdx >= (uint)tree.Count || (uint)bIdx >= (uint)tree.Count) continue;
                    bool aUnlocked = (mask & (1 << aIdx)) != 0;
                    bool bUnlocked = (mask & (1 << bIdx)) != 0;
                    bool bothUnlocked = aUnlocked && bUnlocked;
                    bool hi = hoveredDefIdx == aIdx || hoveredDefIdx == bIdx;

                    TalentTier topTier = tree[aIdx].Tier > tree[bIdx].Tier ? tree[aIdx].Tier : tree[bIdx].Tier;
                    Color tierColor = TierColor(topTier);
                    var posA = LeiHengMapPoint(tree[aIdx].LayoutX, tree[aIdx].LayoutY, w, h);
                    var posB = LeiHengMapPoint(tree[bIdx].LayoutX, tree[bIdx].LayoutY, w, h);

                    if (pass == 0)
                    {
                        if (bothUnlocked || !hi || (!aUnlocked && !bUnlocked)) continue;
                        int unlearnedIdx = aUnlocked ? bIdx : aIdx;
                        if (TalentCatalog.IsExcluded(Loadouts.LeiHeng, mask, unlearnedIdx)) continue;
                        StrokeScreenSeg(p, posA, posB, new Color(tierColor.r, tierColor.g, tierColor.b, 0.24f), 6.2f * scaleNorm);
                        StrokeScreenSeg(p, posA, posB, new Color(tierColor.r, tierColor.g, tierColor.b, 0.72f), 2.2f * scaleNorm);
                    }
                    else
                    {
                        if (!bothUnlocked) continue;
                        var glow = new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.46f : 0.30f);
                        var core = HudTheme.Lighten(tierColor, 0.30f);
                        core.a = 0.96f;
                        StrokeScreenSeg(p, posA, posB, glow, (hi ? 9.0f : 7.0f) * scaleNorm);
                        StrokeScreenSeg(p, posA, posB, core, (hi ? 3.3f : 2.5f) * scaleNorm);
                    }
                }
            }
        }

        static void DrawLhPolygonGlow(Painter2D p, Vector2[] pts, float w, float h, float scaleNorm, float boost, Color tint)
        {
            StrokeLhPoly(p, pts, w, h, new Color(tint.r, tint.g, tint.b, 0.055f * boost), 17f * scaleNorm);
            StrokeLhPoly(p, pts, w, h, new Color(tint.r, tint.g, tint.b, 0.095f * boost), 9.0f * scaleNorm);
            StrokeLhPoly(p, pts, w, h, new Color(tint.r, tint.g, tint.b, 0.135f * boost), 4.0f * scaleNorm);
        }

        static bool TraceLhPath(Painter2D p, Vector2[] pts, float w, float h, int minLen, bool close)
        {
            if (pts == null || pts.Length < minLen) return false;
            p.BeginPath();
            p.MoveTo(LeiHengSwordToStage(pts[0], w, h));
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(LeiHengSwordToStage(pts[i], w, h));
            if (close) p.ClosePath();
            return true;
        }

        static void FillLhPoly(Painter2D p, Vector2[] pts, float w, float h, Color color)
        {
            p.fillColor = color;
            if (TraceLhPath(p, pts, w, h, 3, close: true))
                p.Fill();
        }

        static void FillLhRect(Painter2D p, float s0, float t0, float s1, float t1, float w, float h, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(LeiHengSwordToStage(s0, t0, w, h));
            p.LineTo(LeiHengSwordToStage(s1, t0, w, h));
            p.LineTo(LeiHengSwordToStage(s1, t1, w, h));
            p.LineTo(LeiHengSwordToStage(s0, t1, w, h));
            p.ClosePath();
            p.Fill();
        }

        static void StrokeLhPoly(Painter2D p, Vector2[] pts, float w, float h, Color color, float width) =>
            StrokeLhPath(p, pts, w, h, color, width, close: true);

        static void StrokeLhPath(Painter2D p, Vector2[] pts, float w, float h, Color color, float width, bool close = false)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            if (TraceLhPath(p, pts, w, h, close ? 3 : 2, close))
                p.Stroke();
        }

        static void StrokeLhSeg(Painter2D p, float s0, float t0, float s1, float t1, float w, float h, Color color, float width) =>
            StrokeScreenSeg(p, LeiHengSwordToStage(s0, t0, w, h), LeiHengSwordToStage(s1, t1, w, h), color, width);

        static void StrokeScreenSeg(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static Vector2[] BuildLhBladeAuraPoly()
        {
            const int n = 20;
            var pts = new Vector2[n + 3];
            for (int i = 0; i <= n; i++)
            {
                float s = 0.425f + (1.0f - 0.425f) * i / n;
                pts[i] = new Vector2(s, LhBladeEdgeOuterT(s));
            }
            pts[n + 1] = new Vector2(0.922f, LhBladeSpineT(0.922f));
            pts[n + 2] = new Vector2(0.425f, LhBladeSpineT(0.425f));
            return pts;
        }

        static Vector2[] BuildLhGoldEdgePoly()
        {
            const int n = 24;
            var pts = new Vector2[(n + 1) * 2];
            for (int i = 0; i <= n; i++)
            {
                float s = 0.425f + (1.0f - 0.425f) * i / n;
                pts[i] = new Vector2(s, LhBladeEdgeOuterT(s));
                pts[pts.Length - 1 - i] = new Vector2(s, LhBladeEdgeInnerT(s));
            }
            return pts;
        }

        static Vector2[] BuildLhEdgeBevelLine()
        {
            const int n = 24;
            var pts = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float s = 0.425f + (1.0f - 0.425f) * i / n;
                pts[i] = new Vector2(s, LhBladeEdgeOuterT(s) * 0.68f + LhBladeEdgeInnerT(s) * 0.32f);
            }
            return pts;
        }

        static Vector2[] BuildLhTipWedgePoly()
        {
            float s0 = LeiHengTubeCenters[5] + LeiHengTubeHalfWidth;
            return new[]
            {
                new Vector2(s0, LhBladeEdgeInnerT(s0)),
                new Vector2(0.945f, LhBladeEdgeInnerT(0.945f)),
                new Vector2(0.975f, LhBladeEdgeInnerT(0.975f)),
                new Vector2(0.996f, 0.046f),
                new Vector2(0.922f, LhBladeSpineT(0.922f)),
                new Vector2(s0, LhBladeSpineT(s0)),
            };
        }

        static Vector2[][] BuildLhBayPolys()
        {
            var bays = new Vector2[LeiHengBayNodeIndices.Length][];
            for (int bi = 0; bi < bays.Length; bi++)
            {
                float s0 = LhBayStartS(bi), s1 = LhBayEndS(bi), sm = 0.5f * (s0 + s1);
                bays[bi] = new[]
                {
                    new Vector2(s0, LhBladeEdgeInnerT(s0)),
                    new Vector2(sm, LhBladeEdgeInnerT(sm)),
                    new Vector2(s1, LhBladeEdgeInnerT(s1)),
                    new Vector2(s1, LhBladeSpineT(s1)),
                    new Vector2(sm, LhBladeSpineT(sm)),
                    new Vector2(s0, LhBladeSpineT(s0)),
                };
            }
            return bays;
        }

        static Vector2[][] BuildLhBayGrains(bool upper)
        {
            var grains = new Vector2[LeiHengBayNodeIndices.Length][];
            for (int bi = 0; bi < grains.Length; bi++)
            {
                float s0 = LhBayStartS(bi), s1 = LhBayEndS(bi), sm = 0.5f * (s0 + s1), ds = s1 - s0;
                float ta = LhBladeEdgeInnerT(sm), th = LhBladeSpineT(sm) - ta;
                grains[bi] = upper
                    ? new[]
                    {
                        new Vector2(s0 + ds * 0.26f, ta + th * 0.58f),
                        new Vector2(s0 + ds * 0.82f, ta + th * 0.64f),
                        new Vector2(s0 + ds * 0.88f, ta + th * 0.88f),
                        new Vector2(s0 + ds * 0.42f, ta + th * 0.80f),
                    }
                    : new[]
                    {
                        new Vector2(s0 + ds * 0.14f, ta + th * 0.12f),
                        new Vector2(s0 + ds * 0.58f, ta + th * 0.18f),
                        new Vector2(s0 + ds * 0.74f, ta + th * 0.42f),
                        new Vector2(s0 + ds * 0.36f, ta + th * 0.36f),
                    };
            }
            return grains;
        }

        static Vector2[] LhRectPoly(float s0, float t0, float s1, float t1) => new[]
        {
            new Vector2(s0, t0), new Vector2(s1, t0), new Vector2(s1, t1), new Vector2(s0, t1),
        };

        static Vector2[][] BuildLhTubeBarrels()
        {
            var list = new Vector2[LeiHengTubeCenters.Length][];
            for (int ti = 0; ti < list.Length; ti++)
            {
                float sc = LeiHengTubeCenters[ti];
                list[ti] = LhRectPoly(sc - LeiHengTubeHalfWidth, LhBladeEdgeInnerT(sc) - 0.003f,
                    sc + LeiHengTubeHalfWidth, LhBladeSpineT(sc) + 0.017f);
            }
            return list;
        }

        static Vector2[][] BuildLhTubeHighlights()
        {
            var list = new Vector2[LeiHengTubeCenters.Length][];
            for (int ti = 0; ti < list.Length; ti++)
            {
                float sc = LeiHengTubeCenters[ti];
                list[ti] = LhRectPoly(sc - LeiHengTubeHalfWidth * 0.42f, LhBladeEdgeInnerT(sc) - 0.003f,
                    sc + LeiHengTubeHalfWidth * 0.28f, LhBladeSpineT(sc) + 0.017f);
            }
            return list;
        }

        static Vector2[][] BuildLhTubeCollars(bool top)
        {
            const float collarH = 0.0075f;
            float chw = LeiHengTubeHalfWidth * 1.18f;
            var list = new Vector2[LeiHengTubeCenters.Length][];
            for (int ti = 0; ti < list.Length; ti++)
            {
                float sc = LeiHengTubeCenters[ti];
                float t0 = top ? LhBladeSpineT(sc) + 0.017f - collarH : LhBladeEdgeInnerT(sc) - 0.003f;
                list[ti] = LhRectPoly(sc - chw, t0, sc + chw, t0 + collarH);
            }
            return list;
        }
    }
}
