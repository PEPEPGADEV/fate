using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Tohno Shiki &amp; Nanaya Shiki custom vector emblems for the 6-node evolution talent tree:
    /// <list type="bullet">
    /// <item>Variant 0 (Base / Preview): Tohno's Mystic Eye Killer glasses on the left (2 Yellow lenses + 1 Red frame/bridge)
    /// and Nanaya's Nanatsu-Yoru folding knife on the right (2 Yellow blade segments + 1 Red mahogany 3-rivet handle).</item>
    /// <item>Variant 1 (<see cref="TohnoShikiTalents.TreeVariantTrueTohno"/>): centered showcase of Tohno's Glasses only.</item>
    /// <item>Variant 2 (<see cref="TohnoShikiTalents.TreeVariantPureNanaya"/>): centered showcase of Nanaya's Knife only.</item>
    /// </list>
    /// </summary>
    public static partial class TalentVisual
    {
        const float TnAspect = 1.56f;

        readonly struct TnGlassesPose
        {
            public readonly float Cx, Cy, Scale;
            public TnGlassesPose(float cx, float cy, float scale) { Cx = cx; Cy = cy; Scale = scale; }
            public Vector2 Map(float gx, float gy) => new Vector2(Cx + (gx * Scale) / TnAspect, Cy + gy * Scale);
            public Vector2[] MapPoly(Vector2[] local)
            {
                var pts = new Vector2[local.Length];
                for (int i = 0; i < local.Length; i++) pts[i] = Map(local[i].x, local[i].y);
                return pts;
            }
        }

        readonly struct TnKnifePose
        {
            public readonly float BaseX, BaseY, Length, WidthScale, CosA, SinA;
            public TnKnifePose(float baseX, float baseY, float tipX, float tipY, float widthScale = 1f)
            {
                BaseX = baseX;
                BaseY = baseY;
                float dxIso = (tipX - baseX) * TnAspect;
                float dyIso = tipY - baseY;
                Length = Mathf.Sqrt(dxIso * dxIso + dyIso * dyIso);
                CosA = Length > 1e-5f ? dxIso / Length : 1f;
                SinA = Length > 1e-5f ? dyIso / Length : 0f;
                WidthScale = widthScale;
            }
            public Vector2 Map(float u, float t)
            {
                float along = u * Length;
                float across = t * Length * WidthScale;
                float xIso = along * CosA - across * SinA;
                float yIso = along * SinA + across * CosA;
                return new Vector2(BaseX + xIso / TnAspect, BaseY + yIso);
            }
            public Vector2[] MapPoly(params float[] ut)
            {
                var pts = new Vector2[ut.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = Map(ut[i * 2], ut[i * 2 + 1]);
                return pts;
            }
        }

        // --- Placement poses across Dual (variant 0), True Tohno solo (variant 1), and Pure Nanaya solo (variant 2) ---
        static readonly TnGlassesPose TnGlassesDual = new TnGlassesPose(0.264f, 0.555f, 0.365f);
        static readonly TnGlassesPose TnGlassesSolo = new TnGlassesPose(0.500f, 0.565f, 0.625f);

        static readonly TnKnifePose TnKnifeDual = new TnKnifePose(0.576f, 0.862f, 0.916f, 0.138f, widthScale: 1.00f);
        static readonly TnKnifePose TnKnifeSolo = new TnKnifePose(0.145f, 0.800f, 0.865f, 0.200f, widthScale: 1.00f);

        // =========================================================================
        // TOHNO SHIKI — MYSTIC EYE KILLER GLASSES GEOMETRY (isotropic local coords)
        // =========================================================================

        // Sculpted matte-black acetate temple arms folded gracefully behind the brow in 3/4 view.
        static readonly Vector2[] TnArmLeft =
        {
            new Vector2(-0.962f, -0.178f), new Vector2(-0.952f, -0.232f),
            new Vector2(-0.796f, -0.448f), new Vector2(-0.684f, -0.512f),
            new Vector2(-0.532f, -0.520f), new Vector2(-0.442f, -0.478f),
            new Vector2(-0.456f, -0.412f), new Vector2(-0.548f, -0.444f),
            new Vector2(-0.662f, -0.432f), new Vector2(-0.736f, -0.372f),
            new Vector2(-0.876f, -0.168f), new Vector2(-0.935f, -0.125f),
        };
        static readonly Vector2[] TnArmRight = MirrorX(TnArmLeft);

        static readonly Vector2[] TnArmHighlightLeft =
        {
            new Vector2(-0.922f, -0.218f), new Vector2(-0.785f, -0.416f),
            new Vector2(-0.678f, -0.478f), new Vector2(-0.542f, -0.488f),
        };
        static readonly Vector2[] TnArmHighlightRight = MirrorX(TnArmHighlightLeft);

        // Single seamless unified front frame contour (left rim + arched nose bridge + right rim — zero inner seams!).
        static readonly Vector2[] TnFrameUnified =
        {
            // Top brow left-to-right across the central bridge
            new Vector2(-0.972f, -0.184f), new Vector2(-0.926f, -0.222f),
            new Vector2(-0.660f, -0.238f), new Vector2(-0.310f, -0.228f),
            new Vector2(-0.150f, -0.204f), new Vector2( 0.000f, -0.214f),
            new Vector2( 0.150f, -0.204f), new Vector2( 0.310f, -0.228f),
            new Vector2( 0.660f, -0.238f), new Vector2( 0.926f, -0.222f),
            new Vector2( 0.972f, -0.184f),
            // Right outer & lower rim sweeping to right inner nose slope
            new Vector2( 0.952f, -0.106f), new Vector2( 0.926f,  0.032f),
            new Vector2( 0.884f,  0.148f), new Vector2( 0.786f,  0.210f),
            new Vector2( 0.560f,  0.224f), new Vector2( 0.312f,  0.216f),
            new Vector2( 0.202f,  0.164f), new Vector2( 0.144f,  0.042f),
            new Vector2( 0.130f, -0.068f),
            // Sculpted central nasal arch underneath the bridge
            new Vector2( 0.086f, -0.102f), new Vector2( 0.000f, -0.112f),
            new Vector2(-0.086f, -0.102f),
            // Left inner nose slope sweeping out around left lower & outer rim
            new Vector2(-0.130f, -0.068f), new Vector2(-0.144f,  0.042f),
            new Vector2(-0.202f,  0.164f), new Vector2(-0.312f,  0.216f),
            new Vector2(-0.560f,  0.224f), new Vector2(-0.786f,  0.210f),
            new Vector2(-0.884f,  0.148f), new Vector2(-0.926f,  0.032f),
            new Vector2(-0.952f, -0.106f),
        };

        // Nose pads tucked subtly beneath the inner bridge shoulders.
        static readonly Vector2[] TnNosePadLeft =
        {
            new Vector2(-0.138f, -0.048f), new Vector2(-0.104f, -0.016f),
            new Vector2(-0.108f,  0.060f), new Vector2(-0.144f,  0.042f),
        };
        static readonly Vector2[] TnNosePadRight = MirrorX(TnNosePadLeft);

        // Brushed-silver horizontal hinge pins on the upper-outer temples.
        static readonly Vector2[] TnHingePinLeft =
        {
            new Vector2(-0.944f, -0.166f), new Vector2(-0.880f, -0.170f),
            new Vector2(-0.880f, -0.138f), new Vector2(-0.944f, -0.136f),
        };
        static readonly Vector2[] TnHingePinRight = MirrorX(TnHingePinLeft);

        // Inner glass lens cavities (Yellow 0 left, Yellow 1 right).
        static readonly Vector2[] TnLensLeft =
        {
            new Vector2(-0.868f, -0.132f), new Vector2(-0.640f, -0.150f),
            new Vector2(-0.335f, -0.146f), new Vector2(-0.204f, -0.118f),
            new Vector2(-0.190f, -0.050f), new Vector2(-0.212f,  0.070f),
            new Vector2(-0.264f,  0.142f), new Vector2(-0.365f,  0.170f),
            new Vector2(-0.565f,  0.176f), new Vector2(-0.746f,  0.162f),
            new Vector2(-0.830f,  0.106f), new Vector2(-0.864f,  0.004f),
        };
        static readonly Vector2[] TnLensRight = MirrorX(TnLensLeft);

        // Diagonal optical glass specular sheen ribbons inside each lens.
        static readonly Vector2[] TnLensSheenLeftA =
        {
            new Vector2(-0.766f, -0.132f), new Vector2(-0.664f, -0.138f),
            new Vector2(-0.754f,  0.146f), new Vector2(-0.826f,  0.096f),
        };
        static readonly Vector2[] TnLensSheenLeftB =
        {
            new Vector2(-0.606f, -0.138f), new Vector2(-0.560f, -0.138f),
            new Vector2(-0.666f,  0.160f), new Vector2(-0.708f,  0.154f),
        };
        static readonly Vector2[] TnLensSheenRightA = ShiftX(TnLensSheenLeftA, 1.08f);
        static readonly Vector2[] TnLensSheenRightB = ShiftX(TnLensSheenLeftB, 1.08f);

        // Delicate crimson Lines of Death shimmering inside the lenses.
        static readonly Vector2[] TnDeathLineLeft1 =
        {
            new Vector2(-0.820f,  0.065f), new Vector2(-0.675f,  0.015f),
            new Vector2(-0.530f, -0.042f), new Vector2(-0.375f, -0.025f),
            new Vector2(-0.232f, -0.095f),
        };
        static readonly Vector2[] TnDeathLineLeft2 =
        {
            new Vector2(-0.630f, -0.135f), new Vector2(-0.585f, -0.025f),
            new Vector2(-0.460f,  0.065f), new Vector2(-0.315f,  0.150f),
        };
        static readonly Vector2[] TnDeathLineRight1 =
        {
            new Vector2(0.228f,  0.082f), new Vector2(0.390f,  0.020f),
            new Vector2(0.550f, -0.036f), new Vector2(0.715f, -0.010f),
            new Vector2(0.836f, -0.085f),
        };
        static readonly Vector2[] TnDeathLineRight2 =
        {
            new Vector2(0.340f, -0.135f), new Vector2(0.455f, -0.015f),
            new Vector2(0.610f,  0.055f), new Vector2(0.745f,  0.148f),
        };

        // Continuous top brow highlight line.
        static readonly Vector2[] TnBrowSheen =
        {
            new Vector2(-0.916f, -0.214f), new Vector2(-0.650f, -0.228f),
            new Vector2(-0.312f, -0.218f), new Vector2(-0.150f, -0.194f),
            new Vector2( 0.000f, -0.204f), new Vector2( 0.150f, -0.194f),
            new Vector2( 0.312f, -0.218f), new Vector2( 0.650f, -0.228f),
            new Vector2( 0.916f, -0.214f),
        };

        static readonly Vector2 TnGlassesAnchorLeft = new Vector2(-0.535f, 0.012f);
        static readonly Vector2 TnGlassesAnchorRight = new Vector2(0.535f, 0.012f);
        static readonly Vector2 TnGlassesAnchorBridge = new Vector2(0.000f, -0.160f);

        // =========================================================================
        // NANAYA SHIKI — NANATSU-YORU FOLDING KNIFE GEOMETRY (sleek, 1:1 photo ratio)
        // =========================================================================

        // Handle (u = 0.00..0.492): slender straight black grip (~0.048 half-width), silver pommel & top bolster,
        // mahogany double-grooved center inlay with trefoil 3-rivet collar, and brass collar (u = 0.492..0.520).
        static readonly float[] TnKnifeHandleZoneUT =
        {
            0.000f, -0.040f, 0.022f, -0.049f, 0.456f, -0.052f, 0.484f, -0.057f,
            0.492f, -0.042f, 0.520f, -0.040f, 0.520f,  0.040f, 0.492f,  0.042f,
            0.484f,  0.057f, 0.456f,  0.052f, 0.022f,  0.049f, 0.000f,  0.040f,
        };
        static readonly float[] TnKnifePommelUT =
        {
            0.000f, -0.028f, 0.007f, -0.044f, 0.022f, -0.049f, 0.048f, -0.049f,
            0.048f, -0.036f, 0.028f, -0.034f, 0.020f,  0.000f, 0.028f,  0.034f,
            0.048f,  0.036f, 0.048f,  0.049f, 0.022f,  0.049f, 0.007f,  0.044f,
            0.000f,  0.028f,
        };
        static readonly float[] TnKnifeGripBodyUT =
        {
            0.024f, -0.045f, 0.042f, -0.048f, 0.456f, -0.051f, 0.468f, -0.044f,
            0.468f,  0.044f, 0.456f,  0.051f, 0.042f,  0.048f, 0.024f,  0.045f,
        };
        // Mahogany center inlay matching reference photo: bottom notch arch, recessed dual grooves, trefoil 3-rivet upper head.
        static readonly float[] TnKnifeInlayUT =
        {
            0.038f, -0.023f, 0.054f, -0.026f, 0.378f, -0.025f, 0.392f, -0.032f,
            0.412f, -0.031f, 0.422f, -0.016f, 0.438f, -0.014f, 0.450f,  0.000f,
            0.438f,  0.014f, 0.422f,  0.016f, 0.412f,  0.031f, 0.392f,  0.032f,
            0.378f,  0.025f, 0.054f,  0.026f, 0.038f,  0.023f, 0.049f,  0.011f,
            0.056f,  0.000f, 0.049f, -0.011f,
        };
        static readonly float[] TnKnifeInlayCenterRidgeUT =
        {
            0.072f, -0.0085f, 0.368f, -0.0085f, 0.368f, 0.0085f, 0.072f, 0.0085f,
        };
        // Sleek curved brushed-silver top bolster wrapping the top shoulders of the handle.
        static readonly float[] TnKnifeTopBolsterUT =
        {
            0.448f, -0.051f, 0.468f, -0.056f, 0.484f, -0.053f, 0.491f, -0.040f,
            0.491f,  0.040f, 0.484f,  0.053f, 0.468f,  0.056f, 0.448f,  0.051f,
            0.452f,  0.038f, 0.469f,  0.038f, 0.473f,  0.000f, 0.469f, -0.038f,
            0.452f, -0.038f,
        };
        // Gold / brass bolster collar directly between silver bolster and blade base.
        static readonly float[] TnKnifeBrassCollarUT =
        {
            0.491f, -0.038f, 0.518f, -0.037f, 0.518f, 0.037f, 0.491f, 0.038f,
        };
        static readonly float[] TnKnifeBrassCollarSheenUT =
        {
            0.494f, -0.014f, 0.515f, -0.014f, 0.515f, 0.016f, 0.494f, 0.016f,
        };

        // Slender straight spear-point blade (u = 0.520..1.000, halfW = 0.034 -> sharp diamond spear point).
        static readonly float[] TnKnifeBladeFullUT =
        {
            0.520f, -0.035f, 0.876f, -0.032f, 0.946f, -0.020f, 1.000f, 0.000f,
            0.946f,  0.020f, 0.876f,  0.032f, 0.520f,  0.035f,
        };

        // Lower blade cell (Yellow 2: NanayaFollowUps Q2/E2) — split at crisp chevron seam u = 0.742..0.756.
        static readonly float[] TnBladeLowerUT =
        {
            0.524f, -0.034f, 0.742f, -0.033f, 0.756f, 0.000f, 0.742f, 0.033f, 0.524f, 0.034f,
        };
        static readonly float[] TnBladeLowerSpineUT =
        {
            0.524f, -0.034f, 0.742f, -0.033f, 0.756f, 0.000f, 0.750f, 0.004f, 0.614f, 0.004f, 0.578f, -0.008f, 0.524f, -0.008f,
        };
        static readonly float[] TnBladeLowerBevelUT =
        {
            0.524f,  0.006f, 0.578f,  0.006f, 0.614f,  0.012f, 0.748f,  0.011f,
            0.742f,  0.033f, 0.524f,  0.034f,
        };

        // Upper blade & spear-point cell (Yellow 3: NanayaSensa F).
        static readonly float[] TnBladeUpperUT =
        {
            0.748f, -0.033f, 0.876f, -0.032f, 0.946f, -0.020f, 1.000f, 0.000f,
            0.946f,  0.020f, 0.876f,  0.032f, 0.748f,  0.033f, 0.762f,  0.000f,
        };
        static readonly float[] TnBladeUpperSpineUT =
        {
            0.748f, -0.033f, 0.876f, -0.032f, 0.946f, -0.020f, 0.996f, 0.000f,
            0.940f,  0.003f, 0.762f,  0.003f,
        };
        static readonly float[] TnBladeUpperBevelUT =
        {
            0.758f,  0.011f, 0.878f,  0.010f, 0.944f,  0.006f, 0.998f, 0.000f,
            0.946f,  0.020f, 0.876f,  0.032f, 0.748f,  0.033f,
        };

        // =========================================================================
        // PALETTE (Tsukihime midnight indigo, crimson Death Lines, antique brass, steel & mahogany)
        // =========================================================================

        static readonly Color TnDeathRed = HudTheme.Hex(0xE82436);
        static readonly Color TnDeathRedGlow = HudTheme.Hex(0xFF3E4D);
        static readonly Color TnMysticBlue = HudTheme.Hex(0x3B72EE);
        static readonly Color TnNanayaIce = HudTheme.Hex(0x64B8FF);
        static readonly Color TnGoldGlow = HudTheme.Hex(0xFFC84A);

        // Glasses frame & lenses
        static readonly Color TnFrameIdle = HudTheme.Hex(0x161922);
        static readonly Color TnFrameHover = HudTheme.Hex(0x281D26);
        static readonly Color TnFrameUnlocked = HudTheme.Hex(0x26131A);
        static readonly Color TnFrameExcluded = HudTheme.Hex(0x121216);
        static readonly Color TnFrameRimIdle = new Color(0.56f, 0.66f, 0.86f, 0.65f);
        static readonly Color TnFrameRimHover = new Color(1.00f, 0.62f, 0.64f, 0.96f);
        static readonly Color TnFrameRimUnlocked = new Color(1.00f, 0.34f, 0.40f, 0.98f);
        static readonly Color TnFrameRimExcluded = new Color(0.32f, 0.30f, 0.34f, 0.45f);

        static readonly Color TnLensIdle = new Color(0.09f, 0.14f, 0.24f, 0.92f);
        static readonly Color TnLensHover = new Color(0.34f, 0.27f, 0.12f, 0.94f);
        static readonly Color TnLensUnlocked = new Color(0.46f, 0.34f, 0.10f, 0.94f);
        static readonly Color TnLensExcluded = new Color(0.08f, 0.08f, 0.11f, 0.72f);
        static readonly Color TnLensBorderIdle = new Color(0.86f, 0.70f, 0.32f, 0.62f);
        static readonly Color TnLensBorderHover = new Color(1.00f, 0.92f, 0.64f, 0.98f);
        static readonly Color TnLensBorderUnlocked = new Color(1.00f, 0.84f, 0.38f, 0.98f);

        // Nanatsu-Yoru knife palette (matching the 2 user-uploaded reference photos)
        static readonly Color TnGripBlackIdle = HudTheme.Hex(0x14171F);
        static readonly Color TnGripBlackLit = HudTheme.Hex(0x22151C);
        static readonly Color TnMahoganyIdle = HudTheme.Hex(0x633B37);
        static readonly Color TnMahoganyHover = HudTheme.Hex(0x8D4542);
        static readonly Color TnMahoganyUnlocked = HudTheme.Hex(0x9E2F3A);
        static readonly Color TnMahoganyDark = HudTheme.Hex(0x361C1B);
        static readonly Color TnSilverIdle = HudTheme.Hex(0xB8C2D2);
        static readonly Color TnSilverLit = HudTheme.Hex(0xDCE4F2);
        static readonly Color TnBrassIdle = HudTheme.Hex(0xC69A42);
        static readonly Color TnBrassLit = HudTheme.Hex(0xF0C860);
        static readonly Color TnSteelBed = HudTheme.Hex(0x0E1420);
        static readonly Color TnSpineIdle = HudTheme.Hex(0x1E2A3D);
        static readonly Color TnSpineHover = HudTheme.Hex(0x3B3420);
        static readonly Color TnSpineUnlocked = HudTheme.Hex(0x4E3A16);
        static readonly Color TnEdgeIdle = HudTheme.Hex(0xB8CBE0);
        static readonly Color TnEdgeHover = HudTheme.Hex(0xF6D67E);
        static readonly Color TnEdgeUnlocked = HudTheme.Hex(0xFFE07D);
        static readonly Color TnBladeRimIdle = new Color(0.92f, 0.80f, 0.44f, 0.62f);
        static readonly Color TnBladeRimLit = new Color(1.00f, 0.92f, 0.60f, 0.98f);
        static readonly Color TnBladeExcluded = HudTheme.Hex(0x22252C);

        // --- Space & anchor mapping ---

        static bool IsDualTohnoVariant(int variant) =>
            variant == TohnoShikiTalents.TreeVariantDual || variant == TohnoShikiTalents.TreeVariantSatsujinki;

        static EmblemSpace TohnoShikiSpace(float stageW, float stageH, int variant)
        {
            float scaleH = IsDualTohnoVariant(variant) ? 0.90f : 0.92f;
            float unit = Mathf.Min(stageH * scaleH, (stageW * 0.94f) / TnAspect);
            return new EmblemSpace(stageW, stageH, unit * TnAspect, unit, 0.50f, 412f);
        }

        static Vector2 TohnoShikiAnchorNormalized(int nodeIndex, int variant)
        {
            var gPose = variant == TohnoShikiTalents.TreeVariantTrueTohno ? TnGlassesSolo : TnGlassesDual;
            var kPose = variant == TohnoShikiTalents.TreeVariantPureNanaya ? TnKnifeSolo : TnKnifeDual;
            return nodeIndex switch
            {
                TohnoShikiTalents.DeathFissure => gPose.Map(TnGlassesAnchorLeft.x, TnGlassesAnchorLeft.y),
                TohnoShikiTalents.MysticEyesMastery => gPose.Map(TnGlassesAnchorRight.x, TnGlassesAnchorRight.y),
                TohnoShikiTalents.TrueTohnoForm => gPose.Map(TnGlassesAnchorBridge.x, TnGlassesAnchorBridge.y),
                TohnoShikiTalents.NanayaFollowUps => kPose.Map(0.640f, 0.000f),
                TohnoShikiTalents.NanayaSensa => kPose.Map(0.848f, 0.000f),
                TohnoShikiTalents.PureNanayaForm => kPose.Map(0.245f, 0.000f),
                _ => new Vector2(0.5f, 0.5f),
            };
        }

        static Vector2 TohnoShikiMapNode(int nodeIndex, float stageW, float stageH, int variant) =>
            TohnoShikiSpace(stageW, stageH, variant).Map(TohnoShikiAnchorNormalized(nodeIndex, variant));

        // --- Hit testing ---

        static int HitTestTohnoShikiEmblem(Rect rect, Vector2 localPos, int variant)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var space = TohnoShikiSpace(rect.width, rect.height, variant);
            var p = space.Unmap(localPos);

            bool showGlasses = variant != TohnoShikiTalents.TreeVariantPureNanaya;
            bool showKnife = variant != TohnoShikiTalents.TreeVariantTrueTohno;

            if (showGlasses)
            {
                int hitG = HitTestTohnoGlasses(p, variant == TohnoShikiTalents.TreeVariantTrueTohno ? TnGlassesSolo : TnGlassesDual);
                if (hitG >= 0) return hitG;
            }
            if (showKnife)
            {
                int hitK = HitTestNanayaKnife(p, variant == TohnoShikiTalents.TreeVariantPureNanaya ? TnKnifeSolo : TnKnifeDual);
                if (hitK >= 0) return hitK;
            }
            return -1;
        }

        static int HitTestTohnoGlasses(Vector2 p, in TnGlassesPose pose)
        {
            var bridgeCenter = pose.Map(TnGlassesAnchorBridge.x, TnGlassesAnchorBridge.y);
            float bdx = (p.x - bridgeCenter.x) * TnAspect;
            float bdy = p.y - bridgeCenter.y;
            float bridgeR = 0.095f * pose.Scale;
            if (bdx * bdx + bdy * bdy <= bridgeR * bridgeR)
                return TohnoShikiTalents.TrueTohnoForm;

            if (PointInPolygon(p, pose.MapPoly(TnLensLeft), false)) return TohnoShikiTalents.DeathFissure;
            if (PointInPolygon(p, pose.MapPoly(TnLensRight), false)) return TohnoShikiTalents.MysticEyesMastery;

            float frameMargin = 0.022f * pose.Scale;
            if (PointInPolygonOrNear(p, pose.MapPoly(TnFrameUnified), false, frameMargin, TnAspect)
                || PointInPolygonOrNear(p, pose.MapPoly(TnArmLeft), false, frameMargin, TnAspect)
                || PointInPolygonOrNear(p, pose.MapPoly(TnArmRight), false, frameMargin, TnAspect))
                return TohnoShikiTalents.TrueTohnoForm;

            return -1;
        }

        static int HitTestNanayaKnife(Vector2 p, in TnKnifePose pose)
        {
            var upperBlade = pose.MapPoly(TnBladeUpperUT);
            var lowerBlade = pose.MapPoly(TnBladeLowerUT);
            var handleZone = pose.MapPoly(TnKnifeHandleZoneUT);

            for (int pass = 0; pass < 2; pass++)
            {
                float margin = pass == 0 ? 0f : 0.020f;
                if (PointInPolygonOrNear(p, upperBlade, false, margin, TnAspect)) return TohnoShikiTalents.NanayaSensa;
                if (PointInPolygonOrNear(p, lowerBlade, false, margin, TnAspect)) return TohnoShikiTalents.NanayaFollowUps;
                if (PointInPolygonOrNear(p, handleZone, false, margin, TnAspect)) return TohnoShikiTalents.PureNanayaForm;
            }
            return -1;
        }

        // --- Drawing ---

        static void DrawTohnoShikiEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex, int variant)
        {
            var space = TohnoShikiSpace(rect.width, rect.height, variant);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            int count = TalentCatalog.TohnoShikiTree.Length;
            var states = new EmblemPartState[count];
            for (int i = 0; i < count; i++)
                states[i] = new EmblemPartState(Loadouts.TohnoShiki, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            bool showGlasses = variant != TohnoShikiTalents.TreeVariantPureNanaya;
            bool showKnife = variant != TohnoShikiTalents.TreeVariantTrueTohno;

            if (IsDualTohnoVariant(variant))
                DrawTnDualDivider(p, space);

            if (showGlasses)
            {
                var gPose = variant == TohnoShikiTalents.TreeVariantTrueTohno ? TnGlassesSolo : TnGlassesDual;
                DrawTnGlassesEmblem(p, space, gPose, states, isSolo: variant == TohnoShikiTalents.TreeVariantTrueTohno);
            }

            if (showKnife)
            {
                var kPose = variant == TohnoShikiTalents.TreeVariantPureNanaya ? TnKnifeSolo : TnKnifeDual;
                DrawTnKnifeEmblem(p, space, kPose, states, isSolo: variant == TohnoShikiTalents.TreeVariantPureNanaya);
            }

            if (tree != null && tree.Count > 0)
            {
                DrawTnConduits(p, space, tree, mask, hoveredNodeIndex, variant);
                DrawTnGemMarkers(p, space, tree, states, variant);
            }
        }

        static void DrawTnDualDivider(Painter2D p, in EmblemSpace space)
        {
            float k = space.ScaleNorm;
            var top = space.Map(0.514f, 0.10f);
            var mid = space.Map(0.514f, 0.50f);
            var bot = space.Map(0.514f, 0.90f);

            p.strokeColor = new Color(TnDeathRed.r, TnDeathRed.g, TnDeathRed.b, 0.14f);
            p.lineWidth = 4.0f * k;
            p.BeginPath();
            p.MoveTo(top);
            p.LineTo(bot);
            p.Stroke();

            p.strokeColor = new Color(0.70f, 0.76f, 0.88f, 0.24f);
            p.lineWidth = 1.1f * k;
            p.BeginPath();
            p.MoveTo(top);
            p.LineTo(bot);
            p.Stroke();

            FillDiamond(p, mid, 5.0f * k, new Color(TnDeathRed.r, TnDeathRed.g, TnDeathRed.b, 0.60f));
            StrokeDiamond(p, mid, 5.0f * k, new Color(1.00f, 0.86f, 0.86f, 0.72f), 1.0f * k);
        }

        static void DrawTnGlassesEmblem(
            Painter2D p, in EmblemSpace space, in TnGlassesPose pose, EmblemPartState[] states, bool isSolo)
        {
            float k = space.ScaleNorm;
            var sRed = states[TohnoShikiTalents.TrueTohnoForm];
            var sLeft = states[TohnoShikiTalents.DeathFissure];
            var sRight = states[TohnoShikiTalents.MysticEyesMastery];

            var armL = pose.MapPoly(TnArmLeft);
            var armR = pose.MapPoly(TnArmRight);
            var frame = pose.MapPoly(TnFrameUnified);
            var lensL = pose.MapPoly(TnLensLeft);
            var lensR = pose.MapPoly(TnLensRight);

            // Ambient Mystic Eyes sapphire + crimson Death Line halo behind the glasses.
            float auraPower = sRed.Unlocked ? 1.32f : sRed.Hovered ? 1.12f : sRed.Excluded ? 0.22f : 0.78f;
            var outerAura = sRed.Unlocked ? TnDeathRedGlow : TnMysticBlue;
            for (int i = 0; i < 6; i++)
            {
                var c = new Color(outerAura.r, outerAura.g, outerAura.b, (0.028f + 0.024f * i) * auraPower);
                float w = (isSolo ? 42f : 30f) * (1f - i * 0.14f) * k;
                StrokeEmblemPolygon(p, space, frame, false, c, w);
            }

            // Sculpted temple arms (rendered behind the front frame for authentic 3/4 depth).
            Color armFill = sRed.Excluded ? TnFrameExcluded
                : sRed.Unlocked ? Color.Lerp(TnFrameUnlocked, Color.black, 0.22f)
                : sRed.Hovered ? Color.Lerp(TnFrameHover, Color.black, 0.18f)
                : Color.Lerp(TnFrameIdle, Color.black, 0.22f);
            Color frameRim = sRed.Excluded ? TnFrameRimExcluded
                : sRed.Unlocked ? TnFrameRimUnlocked
                : sRed.Hovered ? TnFrameRimHover
                : TnFrameRimIdle;
            float frameStroke = (sRed.Hovered ? 2.2f : sRed.Unlocked ? 1.9f : 1.35f) * k;

            FillEmblemPolygon(p, space, armL, false, armFill);
            FillEmblemPolygon(p, space, armR, false, armFill);
            StrokeEmblemPolygon(p, space, armL, false, new Color(frameRim.r, frameRim.g, frameRim.b, frameRim.a * 0.78f), frameStroke * 0.85f);
            StrokeEmblemPolygon(p, space, armR, false, new Color(frameRim.r, frameRim.g, frameRim.b, frameRim.a * 0.78f), frameStroke * 0.85f);
            StrokeEmblemPath(p, space, pose.MapPoly(TnArmHighlightLeft), false, new Color(0.86f, 0.90f, 1f, sRed.Excluded ? 0.10f : 0.28f), 1.4f * k);
            StrokeEmblemPath(p, space, pose.MapPoly(TnArmHighlightRight), false, new Color(0.86f, 0.90f, 1f, sRed.Excluded ? 0.10f : 0.28f), 1.4f * k);

            // Nose pads tucked beneath the bridge.
            Color padFill = sRed.Excluded ? new Color(0.28f, 0.30f, 0.34f, 0.45f) : new Color(0.76f, 0.82f, 0.92f, 0.68f);
            FillEmblemPolygon(p, space, pose.MapPoly(TnNosePadLeft), false, padFill);
            FillEmblemPolygon(p, space, pose.MapPoly(TnNosePadRight), false, padFill);

            // Seamless unified matte-black acetate front frame & nose bridge.
            Color frameFill = sRed.Excluded ? TnFrameExcluded
                : sRed.Unlocked ? TnFrameUnlocked
                : sRed.Hovered ? TnFrameHover
                : TnFrameIdle;
            FillEmblemPolygon(p, space, frame, false, frameFill);

            if (sRed.Unlocked || sRed.Hovered)
                DrawEmblemPolygonGlow(p, space, frame, false, sRed.Hovered ? 1.80f : 1.30f, TnDeathRedGlow);

            StrokeEmblemPolygon(p, space, frame, false, frameRim, frameStroke);

            // Continuous brow specular highlight & silver temple hinge pins.
            Color browSheen = sRed.Unlocked ? new Color(1.00f, 0.66f, 0.68f, 0.62f) : new Color(0.82f, 0.88f, 0.98f, sRed.Excluded ? 0.12f : 0.42f);
            StrokeEmblemPath(p, space, pose.MapPoly(TnBrowSheen), false, browSheen, 1.7f * k);

            Color pinColor = sRed.Excluded ? new Color(0.40f, 0.42f, 0.48f, 0.55f) : (sRed.Unlocked || sRed.Hovered ? TnSilverLit : TnSilverIdle);
            FillEmblemPolygon(p, space, pose.MapPoly(TnHingePinLeft), false, pinColor);
            FillEmblemPolygon(p, space, pose.MapPoly(TnHingePinRight), false, pinColor);

            // Left & right glass lenses (Yellow 0 & Yellow 1).
            DrawTnLens(p, space, pose, lensL, TnLensSheenLeftA, TnLensSheenLeftB, TnDeathLineLeft1, TnDeathLineLeft2, sLeft, k);
            DrawTnLens(p, space, pose, lensR, TnLensSheenRightA, TnLensSheenRightB, TnDeathLineRight1, TnDeathLineRight2, sRight, k);
        }

        static void DrawTnLens(
            Painter2D p, in EmblemSpace space, in TnGlassesPose pose, Vector2[] lensPoly,
            Vector2[] sheenA, Vector2[] sheenB, Vector2[] death1, Vector2[] death2,
            EmblemPartState s, float k)
        {
            if ((s.Unlocked || s.Hovered) && !s.Excluded)
                DrawEmblemPolygonGlow(p, space, lensPoly, false, s.Hovered ? 2.2f : 1.55f, TnGoldGlow);

            Color fill = s.Excluded ? TnLensExcluded
                : s.Unlocked ? TnLensUnlocked
                : s.Hovered ? TnLensHover
                : TnLensIdle;
            FillEmblemPolygon(p, space, lensPoly, false, fill);

            if (!s.Excluded)
            {
                Color tint = s.Unlocked || s.Hovered
                    ? new Color(1.00f, 0.86f, 0.44f, s.Hovered ? 0.22f : 0.16f)
                    : new Color(0.54f, 0.78f, 1.00f, 0.14f);
                FillEmblemPolygon(p, space, pose.MapPoly(sheenA), false, tint);
                FillEmblemPolygon(p, space, pose.MapPoly(sheenB), false, new Color(tint.r, tint.g, tint.b, tint.a * 0.78f));

                float lineA = s.Unlocked ? 0.68f : s.Hovered ? 0.56f : 0.22f;
                var lineCol = new Color(TnDeathRedGlow.r, TnDeathRedGlow.g, TnDeathRedGlow.b, lineA);
                StrokeEmblemPath(p, space, pose.MapPoly(death1), false, lineCol, (s.Unlocked ? 1.6f : 1.1f) * k);
                StrokeEmblemPath(p, space, pose.MapPoly(death2), false, new Color(lineCol.r, lineCol.g, lineCol.b, lineA * 0.82f), 1.1f * k);
            }

            Color border = s.Excluded ? new Color(0.32f, 0.30f, 0.35f, 0.46f)
                : s.Hovered ? TnLensBorderHover
                : s.Unlocked ? TnLensBorderUnlocked
                : TnLensBorderIdle;
            StrokeEmblemPolygon(p, space, lensPoly, false, border, (s.Hovered ? 2.4f : s.Unlocked ? 2.0f : 1.4f) * k);
        }

        // =========================================================================
        // NANAYA SHIKI — NANATSU-YORU FOLDING KNIFE RENDERER
        // =========================================================================

        static void DrawTnKnifeEmblem(
            Painter2D p, in EmblemSpace space, in TnKnifePose pose, EmblemPartState[] states, bool isSolo)
        {
            float k = space.ScaleNorm;
            var sRed = states[TohnoShikiTalents.PureNanayaForm];
            var sLow = states[TohnoShikiTalents.NanayaFollowUps];
            var sTop = states[TohnoShikiTalents.NanayaSensa];

            var handleZone = pose.MapPoly(TnKnifeHandleZoneUT);
            var bladeFull = pose.MapPoly(TnKnifeBladeFullUT);
            var bladeLow = pose.MapPoly(TnBladeLowerUT);
            var bladeTop = pose.MapPoly(TnBladeUpperUT);

            // Atmospheric killing-intent aura behind the knife.
            float auraPower = sRed.Unlocked ? 1.34f : sRed.Hovered ? 1.12f : sRed.Excluded ? 0.22f : 0.78f;
            var auraCol = sRed.Unlocked ? TnDeathRedGlow : TnNanayaIce;
            for (int i = 0; i < 6; i++)
            {
                var c = new Color(auraCol.r, auraCol.g, auraCol.b, (0.028f + 0.024f * i) * auraPower);
                float w = (isSolo ? 42f : 30f) * (1f - i * 0.14f) * k;
                StrokeEmblemPolygon(p, space, handleZone, false, c, w);
                StrokeEmblemPolygon(p, space, bladeFull, false, c, w);
            }

            // Blade backing bed (dark gunmetal core separating the two blade cells cleanly).
            FillEmblemPolygon(p, space, bladeFull, false, TnSteelBed);
            StrokeEmblemPolygon(p, space, bladeFull, false, new Color(0.75f, 0.86f, 0.98f, sRed.Excluded ? 0.18f : 0.42f), 1.3f * k);

            // Draw blade cells (non-focused first, hovered cell last so its bright rim stays uncut).
            for (int pass = 0; pass < 2; pass++)
            {
                if (sLow.Hovered == (pass == 1))
                    DrawTnKnifeBladeCell(p, space, pose, bladeLow, TnBladeLowerSpineUT, TnBladeLowerBevelUT, sLow, isUpper: false, k);
                if (sTop.Hovered == (pass == 1))
                    DrawTnKnifeBladeCell(p, space, pose, bladeTop, TnBladeUpperSpineUT, TnBladeUpperBevelUT, sTop, isUpper: true, k);
            }

            // Handle (Red capstone: Pure Nanaya) — faithful to the 2 user-uploaded Nanatsu-Yoru reference photos.
            DrawTnKnifeHandle(p, space, pose, handleZone, sRed, k);
        }

        static void DrawTnKnifeBladeCell(
            Painter2D p, in EmblemSpace space, in TnKnifePose pose,
            Vector2[] cellPoly, float[] spineUT, float[] bevelUT,
            EmblemPartState s, bool isUpper, float k)
        {
            if ((s.Unlocked || s.Hovered) && !s.Excluded)
                DrawEmblemPolygonGlow(p, space, cellPoly, false, s.Hovered ? 2.25f : 1.55f, TnGoldGlow);

            Color spineCol = s.Excluded ? TnBladeExcluded
                : s.Unlocked ? TnSpineUnlocked
                : s.Hovered ? TnSpineHover
                : TnSpineIdle;
            Color edgeCol = s.Excluded ? HudTheme.Hex(0x363A44)
                : s.Unlocked ? TnEdgeUnlocked
                : s.Hovered ? TnEdgeHover
                : TnEdgeIdle;

            FillEmblemPolygon(p, space, cellPoly, false, Color.Lerp(spineCol, edgeCol, 0.42f));
            FillEmblemPolygon(p, space, pose.MapPoly(spineUT), false, spineCol);
            FillEmblemPolygon(p, space, pose.MapPoly(bevelUT), false, edgeCol);

            if (!s.Excluded)
            {
                float u0 = isUpper ? 0.764f : 0.540f;
                float u1 = isUpper ? 0.972f : 0.736f;
                int segs = isUpper ? 11 : 12;
                var hamon = new Vector2[segs];
                for (int i = 0; i < segs; i++)
                {
                    float frac = i / (segs - 1f);
                    float u = Mathf.Lerp(u0, u1, frac);
                    float edgeHalf = u > 0.876f ? Mathf.Lerp(0.032f, 0.003f, Mathf.InverseLerp(0.876f, 0.990f, u)) : 0.033f;
                    float wave = Mathf.Sin(frac * Mathf.PI * 5.0f) * 0.0034f;
                    hamon[i] = pose.Map(u, edgeHalf * 0.56f + wave);
                }
                Color hamonCol = s.Unlocked || s.Hovered
                    ? new Color(1.00f, 0.97f, 0.82f, 0.85f)
                    : new Color(0.92f, 0.97f, 1.00f, 0.68f);
                StrokeEmblemPath(p, space, hamon, false, hamonCol, 1.35f * k);

                var ridge = isUpper
                    ? new[] { pose.Map(0.766f, 0.003f), pose.Map(0.955f, 0.0015f) }
                    : new[] { pose.Map(0.584f, 0.004f), pose.Map(0.750f, 0.004f) };
                StrokeEmblemPath(p, space, ridge, false, new Color(0.06f, 0.09f, 0.14f, 0.72f), 1.2f * k);
            }

            Color rim = s.Excluded ? new Color(0.34f, 0.34f, 0.38f, 0.50f)
                : s.Hovered || s.Unlocked ? TnBladeRimLit
                : TnBladeRimIdle;
            StrokeEmblemPolygon(p, space, cellPoly, false, rim, (s.Hovered ? 2.2f : s.Unlocked ? 1.85f : 1.3f) * k);
        }

        static void DrawTnKnifeHandle(
            Painter2D p, in EmblemSpace space, in TnKnifePose pose, Vector2[] handleZone, EmblemPartState s, float k)
        {
            if ((s.Unlocked || s.Hovered) && !s.Excluded)
                DrawEmblemPolygonGlow(p, space, handleZone, false, s.Hovered ? 2.15f : 1.55f, TnDeathRedGlow);

            Color blackFill = s.Excluded ? HudTheme.Hex(0x16161B) : (s.Unlocked || s.Hovered ? TnGripBlackLit : TnGripBlackIdle);
            Color inlayFill = s.Excluded ? HudTheme.Hex(0x2D2324)
                : s.Unlocked ? TnMahoganyUnlocked
                : s.Hovered ? TnMahoganyHover
                : TnMahoganyIdle;
            Color silverFill = s.Excluded ? HudTheme.Hex(0x525660) : (s.Unlocked || s.Hovered ? TnSilverLit : TnSilverIdle);
            Color brassFill = s.Excluded ? HudTheme.Hex(0x5A4B30) : (s.Unlocked || s.Hovered ? TnBrassLit : TnBrassIdle);
            Color rimCol = s.Excluded ? new Color(0.36f, 0.32f, 0.36f, 0.50f)
                : s.Unlocked ? new Color(1.00f, 0.42f, 0.46f, 0.98f)
                : s.Hovered ? new Color(1.00f, 0.74f, 0.74f, 0.98f)
                : new Color(0.78f, 0.82f, 0.90f, 0.62f);
            float rimW = (s.Hovered ? 2.1f : s.Unlocked ? 1.8f : 1.3f) * k;

            // 1. Matte black grip body
            var gripPoly = pose.MapPoly(TnKnifeGripBodyUT);
            FillEmblemPolygon(p, space, gripPoly, false, blackFill);
            StrokeEmblemPolygon(p, space, gripPoly, false, rimCol, rimW);

            StrokeEmblemPath(p, space, new[] { pose.Map(0.056f, -0.042f), pose.Map(0.448f, -0.044f) }, false,
                new Color(1f, 1f, 1f, s.Excluded ? 0.06f : 0.16f), 1.3f * k);

            // 2. Mahogany-brown center inlay panel with trefoil top & bottom notch
            var inlayPoly = pose.MapPoly(TnKnifeInlayUT);
            FillEmblemPolygon(p, space, inlayPoly, false, inlayFill);
            FillEmblemPolygon(p, space, pose.MapPoly(TnKnifeInlayCenterRidgeUT), false, Color.Lerp(inlayFill, TnMahoganyDark, 0.30f));
            StrokeEmblemPath(p, space, new[] { pose.Map(0.074f, -0.0085f), pose.Map(0.366f, -0.0085f) }, false,
                new Color(0.12f, 0.05f, 0.06f, 0.74f), 1.1f * k);
            StrokeEmblemPath(p, space, new[] { pose.Map(0.074f,  0.0085f), pose.Map(0.366f,  0.0085f) }, false,
                new Color(0.12f, 0.05f, 0.06f, 0.74f), 1.1f * k);
            StrokeEmblemPolygon(p, space, inlayPoly, false, new Color(0.16f, 0.08f, 0.09f, 0.85f), 1.15f * k);

            // 3. Three signature brushed-silver circular rivets (1 upper-center, 2 flanking below)
            float rivetR = (pose.Length * 0.0072f) * space.ScaleY;
            DrawTnRivet(p, space.Map(pose.Map(0.427f,  0.000f)), rivetR, silverFill, k);
            DrawTnRivet(p, space.Map(pose.Map(0.399f, -0.0185f)), rivetR, silverFill, k);
            DrawTnRivet(p, space.Map(pose.Map(0.399f,  0.0185f)), rivetR, silverFill, k);

            // 4. Curved brushed-silver pommel cap & top bolster flange
            var pommelPoly = pose.MapPoly(TnKnifePommelUT);
            FillEmblemPolygon(p, space, pommelPoly, false, silverFill);
            StrokeEmblemPolygon(p, space, pommelPoly, false, rimCol, rimW * 0.85f);

            var bolsterPoly = pose.MapPoly(TnKnifeTopBolsterUT);
            FillEmblemPolygon(p, space, bolsterPoly, false, silverFill);
            StrokeEmblemPolygon(p, space, bolsterPoly, false, rimCol, rimW * 0.88f);

            // 5. Gold / brass collar with crisp dark divider seam against the blade
            var collarPoly = pose.MapPoly(TnKnifeBrassCollarUT);
            FillEmblemPolygon(p, space, collarPoly, false, brassFill);
            FillEmblemPolygon(p, space, pose.MapPoly(TnKnifeBrassCollarSheenUT), false,
                new Color(1.00f, 0.94f, 0.70f, s.Excluded ? 0.14f : 0.45f));
            StrokeEmblemPolygon(p, space, collarPoly, false,
                s.Excluded ? new Color(0.36f, 0.30f, 0.20f, 0.55f) : new Color(0.28f, 0.18f, 0.06f, 0.92f), 1.35f * k);
            StrokeEmblemPath(p, space, new[] { pose.Map(0.519f, -0.037f), pose.Map(0.519f, 0.037f) }, false,
                new Color(0.05f, 0.06f, 0.10f, 0.95f), 2.0f * k);
        }

        static void DrawTnRivet(Painter2D p, Vector2 center, float radius, Color fill, float k)
        {
            float r = Mathf.Max(2.0f * k, radius);
            p.fillColor = new Color(0.06f, 0.05f, 0.07f, 0.85f);
            p.BeginPath();
            p.Arc(center, r + 0.85f * k, 0f, 360f);
            p.Fill();

            p.fillColor = fill;
            p.BeginPath();
            p.Arc(center, r, 0f, 360f);
            p.Fill();
        }

        // --- Conduits & Gem Markers ---

        static void DrawTnConduits(
            Painter2D p, in EmblemSpace space, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, int hoveredNodeIndex, int variant)
        {
            var conduits = new List<EmblemConduit>(4);
            if (variant != TohnoShikiTalents.TreeVariantPureNanaya)
            {
                var gPose = variant == TohnoShikiTalents.TreeVariantTrueTohno ? TnGlassesSolo : TnGlassesDual;
                conduits.Add(new EmblemConduit(TohnoShikiTalents.TrueTohnoForm, TohnoShikiTalents.DeathFissure, new[]
                {
                    gPose.Map(TnGlassesAnchorBridge.x, TnGlassesAnchorBridge.y),
                    gPose.Map(-0.26f, -0.17f),
                    gPose.Map(TnGlassesAnchorLeft.x, TnGlassesAnchorLeft.y),
                }));
                conduits.Add(new EmblemConduit(TohnoShikiTalents.TrueTohnoForm, TohnoShikiTalents.MysticEyesMastery, new[]
                {
                    gPose.Map(TnGlassesAnchorBridge.x, TnGlassesAnchorBridge.y),
                    gPose.Map( 0.26f, -0.17f),
                    gPose.Map(TnGlassesAnchorRight.x, TnGlassesAnchorRight.y),
                }));
            }
            if (variant != TohnoShikiTalents.TreeVariantTrueTohno)
            {
                var kPose = variant == TohnoShikiTalents.TreeVariantPureNanaya ? TnKnifeSolo : TnKnifeDual;
                conduits.Add(new EmblemConduit(TohnoShikiTalents.PureNanayaForm, TohnoShikiTalents.NanayaFollowUps, new[]
                {
                    kPose.Map(0.245f, 0f),
                    kPose.Map(0.506f, 0f),
                    kPose.Map(0.640f, 0f),
                }));
                conduits.Add(new EmblemConduit(TohnoShikiTalents.NanayaFollowUps, TohnoShikiTalents.NanayaSensa, new[]
                {
                    kPose.Map(0.640f, 0f),
                    kPose.Map(0.752f, 0f),
                    kPose.Map(0.848f, 0f),
                }));
            }

            if (conduits.Count > 0)
                DrawEmblemConduits(p, space, Loadouts.TohnoShiki, conduits.ToArray(), tree, mask, hoveredNodeIndex);
        }

        static void DrawTnGemMarkers(
            Painter2D p, in EmblemSpace space, IReadOnlyList<TalentNodeDef> tree,
            EmblemPartState[] states, int variant)
        {
            float scaleNorm = space.ScaleNorm * (IsDualTohnoVariant(variant) ? 1.04f : 1.18f);
            p.lineJoin = LineJoin.Miter;
            for (int i = 0; i < tree.Count; i++)
            {
                var node = tree[i];
                if (!TohnoShikiTalents.IsNodeVisibleInVariant(variant, node.Index))
                    continue;
                var center = space.Map(TohnoShikiAnchorNormalized(node.Index, variant));
                DrawEmblemGemMarker(p, center, node.Tier, scaleNorm, states[node.Index], backingExtra: 2.2f, backingAlpha: 0.86f);
            }
            p.lineJoin = LineJoin.Round;
        }

        // --- Geometry helpers ---

        static Vector2[] MirrorX(Vector2[] pts)
        {
            var res = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) res[i] = new Vector2(-pts[i].x, pts[i].y);
            return res;
        }

        static Vector2[] ShiftX(Vector2[] pts, float dx)
        {
            var res = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) res[i] = new Vector2(pts[i].x + dx, pts[i].y);
            return res;
        }
    }
}
