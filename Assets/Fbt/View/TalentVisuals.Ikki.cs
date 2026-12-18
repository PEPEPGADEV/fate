using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float IkkiRatAspect = 1.66f;
        const float IkkiRatCenterY = 0.50f;

        // --- 1. Seamless S-whip tail (drawn as one continuous silhouette when idle, split into 3 interactive zones) ---
        static readonly Vector2[] IkkiRatTailUnified =
        {
            new Vector2(0.328f, 0.640f), new Vector2(0.304f, 0.684f), new Vector2(0.274f, 0.722f),
            new Vector2(0.238f, 0.750f), new Vector2(0.200f, 0.766f), new Vector2(0.164f, 0.768f),
            new Vector2(0.130f, 0.756f), new Vector2(0.100f, 0.728f), new Vector2(0.076f, 0.684f),
            new Vector2(0.060f, 0.626f), new Vector2(0.055f, 0.562f), new Vector2(0.060f, 0.496f),
            new Vector2(0.074f, 0.432f), new Vector2(0.096f, 0.374f), new Vector2(0.124f, 0.320f),
            new Vector2(0.160f, 0.272f), new Vector2(0.202f, 0.234f), new Vector2(0.250f, 0.206f),
            new Vector2(0.304f, 0.190f), new Vector2(0.354f, 0.194f),
            new Vector2(0.304f, 0.205f), new Vector2(0.254f, 0.224f), new Vector2(0.210f, 0.252f),
            new Vector2(0.172f, 0.288f), new Vector2(0.140f, 0.334f), new Vector2(0.114f, 0.388f),
            new Vector2(0.095f, 0.440f), new Vector2(0.083f, 0.500f), new Vector2(0.079f, 0.562f),
            new Vector2(0.084f, 0.620f), new Vector2(0.098f, 0.672f), new Vector2(0.118f, 0.708f),
            new Vector2(0.142f, 0.728f), new Vector2(0.168f, 0.737f), new Vector2(0.200f, 0.735f),
            new Vector2(0.232f, 0.718f), new Vector2(0.260f, 0.690f), new Vector2(0.284f, 0.652f),
            new Vector2(0.304f, 0.606f),
        };

        // 0: Tail Mid-Sweep (White)
        static readonly Vector2[] IkkiRatTailMid =
        {
            new Vector2(0.164f, 0.768f),
            new Vector2(0.130f, 0.756f), new Vector2(0.100f, 0.728f), new Vector2(0.076f, 0.684f),
            new Vector2(0.060f, 0.626f), new Vector2(0.055f, 0.562f), new Vector2(0.060f, 0.496f),
            new Vector2(0.074f, 0.432f), new Vector2(0.096f, 0.374f),
            new Vector2(0.114f, 0.388f),
            new Vector2(0.095f, 0.440f), new Vector2(0.083f, 0.500f), new Vector2(0.079f, 0.562f),
            new Vector2(0.084f, 0.620f), new Vector2(0.098f, 0.672f), new Vector2(0.118f, 0.708f),
            new Vector2(0.142f, 0.728f), new Vector2(0.168f, 0.737f),
        };

        // 1: Tail Base (White)
        static readonly Vector2[] IkkiRatTailBase =
        {
            new Vector2(0.328f, 0.640f), new Vector2(0.304f, 0.684f), new Vector2(0.274f, 0.722f),
            new Vector2(0.238f, 0.750f), new Vector2(0.200f, 0.766f), new Vector2(0.164f, 0.768f),
            new Vector2(0.168f, 0.737f),
            new Vector2(0.200f, 0.735f), new Vector2(0.232f, 0.718f), new Vector2(0.260f, 0.690f),
            new Vector2(0.284f, 0.652f), new Vector2(0.304f, 0.606f),
        };

        // 8: Tail Whip Tip (Yellow — PhantomStrike)
        static readonly Vector2[] IkkiRatTailTip =
        {
            new Vector2(0.096f, 0.374f),
            new Vector2(0.124f, 0.320f), new Vector2(0.160f, 0.272f), new Vector2(0.202f, 0.234f),
            new Vector2(0.250f, 0.206f), new Vector2(0.304f, 0.190f), new Vector2(0.354f, 0.194f),
            new Vector2(0.304f, 0.205f), new Vector2(0.254f, 0.224f), new Vector2(0.210f, 0.252f),
            new Vector2(0.172f, 0.288f), new Vector2(0.140f, 0.334f), new Vector2(0.114f, 0.388f),
        };

        // --- 2. Seamless unified rat body & pointed snout (zero internal cracks when idle) ---
        static readonly Vector2[] IkkiRatBodyUnified =
        {
            new Vector2(0.304f, 0.606f), new Vector2(0.294f, 0.544f), new Vector2(0.298f, 0.482f),
            new Vector2(0.316f, 0.422f), new Vector2(0.346f, 0.368f), new Vector2(0.386f, 0.324f),
            new Vector2(0.436f, 0.292f), new Vector2(0.492f, 0.278f), new Vector2(0.550f, 0.282f),
            new Vector2(0.604f, 0.308f), new Vector2(0.648f, 0.340f),
            new Vector2(0.716f, 0.336f), new Vector2(0.788f, 0.362f), new Vector2(0.858f, 0.408f),
            new Vector2(0.920f, 0.462f), new Vector2(0.944f, 0.484f),
            new Vector2(0.928f, 0.506f), new Vector2(0.876f, 0.534f), new Vector2(0.808f, 0.556f),
            new Vector2(0.742f, 0.568f), new Vector2(0.692f, 0.576f),
            new Vector2(0.648f, 0.626f), new Vector2(0.594f, 0.658f), new Vector2(0.526f, 0.672f),
            new Vector2(0.454f, 0.680f), new Vector2(0.396f, 0.692f), new Vector2(0.342f, 0.678f),
            new Vector2(0.316f, 0.642f),
        };

        // 2..6: Exact abutting anatomical zones inside IkkiRatBodyUnified (White)
        static readonly Vector2[] IkkiRatHaunch =
        {
            new Vector2(0.304f, 0.606f), new Vector2(0.294f, 0.544f), new Vector2(0.298f, 0.482f),
            new Vector2(0.316f, 0.422f), new Vector2(0.346f, 0.368f),
            new Vector2(0.434f, 0.422f), new Vector2(0.464f, 0.528f), new Vector2(0.442f, 0.628f),
            new Vector2(0.396f, 0.692f), new Vector2(0.342f, 0.678f), new Vector2(0.316f, 0.642f),
        };
        static readonly Vector2[] IkkiRatSpine =
        {
            new Vector2(0.346f, 0.368f), new Vector2(0.386f, 0.324f), new Vector2(0.436f, 0.292f),
            new Vector2(0.492f, 0.278f), new Vector2(0.550f, 0.282f), new Vector2(0.604f, 0.308f),
            new Vector2(0.648f, 0.340f), new Vector2(0.562f, 0.408f), new Vector2(0.434f, 0.422f),
        };
        static readonly Vector2[] IkkiRatBelly =
        {
            new Vector2(0.434f, 0.422f), new Vector2(0.562f, 0.408f), new Vector2(0.590f, 0.530f),
            new Vector2(0.568f, 0.664f), new Vector2(0.526f, 0.672f), new Vector2(0.454f, 0.680f),
            new Vector2(0.396f, 0.692f), new Vector2(0.442f, 0.628f), new Vector2(0.464f, 0.528f),
        };
        static readonly Vector2[] IkkiRatShoulder =
        {
            new Vector2(0.562f, 0.408f), new Vector2(0.648f, 0.340f), new Vector2(0.694f, 0.378f),
            new Vector2(0.692f, 0.576f), new Vector2(0.648f, 0.626f), new Vector2(0.594f, 0.658f),
            new Vector2(0.568f, 0.664f), new Vector2(0.590f, 0.530f),
        };
        static readonly Vector2[] IkkiRatHead =
        {
            new Vector2(0.648f, 0.340f), new Vector2(0.716f, 0.336f), new Vector2(0.788f, 0.362f),
            new Vector2(0.858f, 0.408f), new Vector2(0.920f, 0.462f), new Vector2(0.944f, 0.484f),
            new Vector2(0.928f, 0.506f), new Vector2(0.876f, 0.534f), new Vector2(0.808f, 0.556f),
            new Vector2(0.742f, 0.568f), new Vector2(0.692f, 0.576f), new Vector2(0.694f, 0.378f),
        };
        static readonly Vector2[] IkkiRatNoseTip =
        {
            new Vector2(0.916f, 0.460f), new Vector2(0.945f, 0.484f),
            new Vector2(0.930f, 0.506f), new Vector2(0.908f, 0.490f),
        };

        // 7: Piercing Rat Eye (White) recessed in obsidian bezel so contrast stays sharp over unlocked white head.
        static readonly Vector2[] IkkiRatEyeSocket =
        {
            new Vector2(0.742f, 0.394f), new Vector2(0.818f, 0.422f),
            new Vector2(0.800f, 0.462f), new Vector2(0.736f, 0.430f),
        };
        static readonly Vector2[] IkkiRatEye =
        {
            new Vector2(0.750f, 0.403f), new Vector2(0.808f, 0.425f),
            new Vector2(0.793f, 0.452f), new Vector2(0.744f, 0.426f),
        };

        // --- 3. All four limbs: both front arms (9 & 11) and both hind legs (10) ---
        // 9: Far Front Arm / Leading Hand (Yellow — BladeParry)
        static readonly Vector2[] IkkiRatFarFrontArm =
        {
            new Vector2(0.650f, 0.596f), new Vector2(0.696f, 0.570f), new Vector2(0.734f, 0.652f),
            new Vector2(0.790f, 0.678f), new Vector2(0.836f, 0.682f), new Vector2(0.846f, 0.694f),
            new Vector2(0.822f, 0.702f), new Vector2(0.842f, 0.716f), new Vector2(0.822f, 0.724f),
            new Vector2(0.792f, 0.716f), new Vector2(0.804f, 0.736f), new Vector2(0.782f, 0.734f),
            new Vector2(0.754f, 0.712f), new Vector2(0.704f, 0.688f), new Vector2(0.660f, 0.638f),
        };

        // 10: Coiled Hind Legs & Paws (Yellow — ShuraMastery; both near & far hind legs act as one pair)
        static readonly Vector2[] IkkiRatFarHindLeg =
        {
            new Vector2(0.418f, 0.672f), new Vector2(0.458f, 0.668f), new Vector2(0.448f, 0.740f),
            new Vector2(0.508f, 0.770f), new Vector2(0.550f, 0.778f), new Vector2(0.558f, 0.788f),
            new Vector2(0.534f, 0.794f), new Vector2(0.552f, 0.808f), new Vector2(0.534f, 0.814f),
            new Vector2(0.492f, 0.806f), new Vector2(0.416f, 0.784f), new Vector2(0.406f, 0.734f),
        };
        static readonly Vector2[] IkkiRatNearHindLeg =
        {
            new Vector2(0.342f, 0.672f), new Vector2(0.400f, 0.684f), new Vector2(0.376f, 0.776f),
            new Vector2(0.448f, 0.814f), new Vector2(0.506f, 0.822f), new Vector2(0.520f, 0.834f),
            new Vector2(0.494f, 0.842f), new Vector2(0.516f, 0.854f), new Vector2(0.498f, 0.864f),
            new Vector2(0.464f, 0.858f), new Vector2(0.478f, 0.874f), new Vector2(0.454f, 0.872f),
            new Vector2(0.424f, 0.854f), new Vector2(0.340f, 0.846f), new Vector2(0.318f, 0.804f),
            new Vector2(0.334f, 0.746f),
        };

        // 11: Near Front Arm / Braced Hand (Yellow — BookMastery)
        static readonly Vector2[] IkkiRatNearFrontArm =
        {
            new Vector2(0.572f, 0.654f), new Vector2(0.626f, 0.630f), new Vector2(0.660f, 0.732f),
            new Vector2(0.714f, 0.774f), new Vector2(0.764f, 0.782f), new Vector2(0.776f, 0.794f),
            new Vector2(0.750f, 0.802f), new Vector2(0.772f, 0.818f), new Vector2(0.752f, 0.826f),
            new Vector2(0.720f, 0.816f), new Vector2(0.734f, 0.838f), new Vector2(0.710f, 0.836f),
            new Vector2(0.682f, 0.812f), new Vector2(0.628f, 0.784f), new Vector2(0.584f, 0.716f),
        };

        // --- 4. Twin cupped rat ears (Red Capstones 12 & 13, pick 1 of 2) ---
        static readonly Vector2[] IkkiRatBackEar =
        {
            new Vector2(0.622f, 0.334f), new Vector2(0.598f, 0.304f), new Vector2(0.586f, 0.264f),
            new Vector2(0.586f, 0.220f), new Vector2(0.598f, 0.184f), new Vector2(0.622f, 0.168f),
            new Vector2(0.648f, 0.178f), new Vector2(0.666f, 0.210f), new Vector2(0.674f, 0.252f),
            new Vector2(0.670f, 0.298f), new Vector2(0.658f, 0.336f),
        };
        static readonly Vector2[] IkkiRatBackEarHollow =
        {
            new Vector2(0.630f, 0.308f), new Vector2(0.614f, 0.276f), new Vector2(0.608f, 0.238f),
            new Vector2(0.616f, 0.208f), new Vector2(0.632f, 0.204f), new Vector2(0.648f, 0.226f),
            new Vector2(0.652f, 0.264f), new Vector2(0.646f, 0.306f),
        };
        static readonly Vector2[] IkkiRatFrontEar =
        {
            new Vector2(0.682f, 0.338f), new Vector2(0.678f, 0.288f), new Vector2(0.684f, 0.236f),
            new Vector2(0.700f, 0.194f), new Vector2(0.724f, 0.178f), new Vector2(0.750f, 0.190f),
            new Vector2(0.766f, 0.224f), new Vector2(0.768f, 0.268f), new Vector2(0.756f, 0.306f),
            new Vector2(0.736f, 0.330f), new Vector2(0.712f, 0.340f),
        };
        static readonly Vector2[] IkkiRatFrontEarHollow =
        {
            new Vector2(0.702f, 0.312f), new Vector2(0.698f, 0.274f), new Vector2(0.704f, 0.234f),
            new Vector2(0.718f, 0.214f), new Vector2(0.736f, 0.220f), new Vector2(0.746f, 0.250f),
            new Vector2(0.740f, 0.288f), new Vector2(0.720f, 0.312f),
        };
        static readonly Vector2[] IkkiRatFrontEarCrease =
        {
            new Vector2(0.680f, 0.326f), new Vector2(0.678f, 0.288f), new Vector2(0.684f, 0.236f),
            new Vector2(0.700f, 0.194f),
        };

        // Kurogane steel-silver + subtle Shura crimson aura palette (opaque fills keep silhouette crisp).
        static readonly Color IkkiSteelBase = new Color(0.56f, 0.59f, 0.66f, 1.00f);
        static readonly Color IkkiSteelFar = new Color(0.44f, 0.47f, 0.54f, 1.00f);
        static readonly Color IkkiSteelEarFar = new Color(0.47f, 0.50f, 0.58f, 1.00f);
        static readonly Color IkkiSteelAvail = new Color(0.62f, 0.66f, 0.74f, 1.00f);
        static readonly Color IkkiSteelFarAvail = new Color(0.50f, 0.54f, 0.62f, 1.00f);
        static readonly Color IkkiSteelHover = new Color(0.80f, 0.85f, 0.94f, 1.00f);
        static readonly Color IkkiWhiteUnlocked = new Color(0.86f, 0.90f, 0.96f, 1.00f);
        static readonly Color IkkiYellowHover = new Color(0.96f, 0.84f, 0.46f, 1.00f);
        static readonly Color IkkiYellowUnlocked = new Color(1.00f, 0.87f, 0.36f, 1.00f);
        static readonly Color IkkiYellowFarUnlocked = new Color(0.90f, 0.75f, 0.26f, 1.00f);
        static readonly Color IkkiRedHover = new Color(0.96f, 0.38f, 0.36f, 1.00f);
        static readonly Color IkkiRedUnlocked = new Color(0.91f, 0.19f, 0.24f, 1.00f);
        static readonly Color IkkiExcludedDim = new Color(0.18f, 0.16f, 0.20f, 1.00f);
        static readonly Color IkkiRejectTint = new Color(0.92f, 0.24f, 0.26f, 1.00f);
        static readonly Color IkkiDarkCrevice = new Color(0.043f, 0.047f, 0.075f, 1.00f);
        static readonly Color IkkiNoseDark = new Color(0.094f, 0.078f, 0.118f, 1.00f);
        static readonly Color IkkiEarHollowIdle = new Color(0.055f, 0.050f, 0.078f, 1.00f);
        static readonly Color IkkiEarHollowUnlocked = new Color(0.27f, 0.047f, 0.078f, 1.00f);
        static readonly Color IkkiEarHollowExcluded = new Color(0.07f, 0.06f, 0.086f, 1.00f);
        static readonly Color IkkiEyeSocketDark = new Color(0.04f, 0.04f, 0.063f, 1.00f);
        static readonly Color IkkiEyeDark = new Color(0.055f, 0.039f, 0.055f, 1.00f);
        static readonly Color IkkiEyeHover = new Color(0.41f, 0.43f, 0.51f, 1.00f);
        static readonly Color IkkiEyeUnlocked = new Color(0.96f, 0.97f, 1.00f, 1.00f);
        static readonly Color IkkiGlowCrimson = new Color(0.84f, 0.16f, 0.22f, 1.00f);
        static readonly Color IkkiGlowGold = new Color(0.92f, 0.64f, 0.14f, 1.00f);
        static readonly Color IkkiGlowWhite = new Color(0.91f, 0.94f, 1.00f, 1.00f);

        // Post-factum constellation conduits traced strictly inside the rat's silhouette.
        static readonly EmblemConduit[] IkkiConduits =
        {
            new EmblemConduit(8, 0, new[] { new Vector2(0.184f, 0.264f), new Vector2(0.106f, 0.380f), new Vector2(0.074f, 0.478f), new Vector2(0.068f, 0.564f) }),
            new EmblemConduit(0, 1, new[] { new Vector2(0.068f, 0.564f), new Vector2(0.088f, 0.674f), new Vector2(0.146f, 0.744f), new Vector2(0.204f, 0.748f), new Vector2(0.246f, 0.722f) }),
            new EmblemConduit(1, 2, new[] { new Vector2(0.246f, 0.722f), new Vector2(0.306f, 0.638f), new Vector2(0.376f, 0.548f) }),
            new EmblemConduit(2, 10, new[] { new Vector2(0.376f, 0.548f), new Vector2(0.368f, 0.686f), new Vector2(0.396f, 0.818f) }),
            new EmblemConduit(2, 3, new[] { new Vector2(0.376f, 0.548f), new Vector2(0.412f, 0.408f), new Vector2(0.494f, 0.346f) }),
            new EmblemConduit(2, 4, new[] { new Vector2(0.376f, 0.548f), new Vector2(0.514f, 0.548f) }),
            new EmblemConduit(3, 5, new[] { new Vector2(0.494f, 0.346f), new Vector2(0.578f, 0.392f), new Vector2(0.630f, 0.492f) }),
            new EmblemConduit(4, 5, new[] { new Vector2(0.514f, 0.548f), new Vector2(0.584f, 0.528f), new Vector2(0.630f, 0.492f) }),
            new EmblemConduit(5, 11, new[] { new Vector2(0.630f, 0.492f), new Vector2(0.614f, 0.648f), new Vector2(0.658f, 0.762f) }),
            new EmblemConduit(5, 9, new[] { new Vector2(0.630f, 0.492f), new Vector2(0.682f, 0.592f), new Vector2(0.748f, 0.680f) }),
            new EmblemConduit(5, 6, new[] { new Vector2(0.630f, 0.492f), new Vector2(0.732f, 0.506f), new Vector2(0.836f, 0.492f) }),
            new EmblemConduit(5, 7, new[] { new Vector2(0.630f, 0.492f), new Vector2(0.706f, 0.456f), new Vector2(0.775f, 0.428f) }),
            new EmblemConduit(7, 6, new[] { new Vector2(0.775f, 0.428f), new Vector2(0.836f, 0.492f) }),
            new EmblemConduit(3, 12, new[] { new Vector2(0.494f, 0.346f), new Vector2(0.622f, 0.326f), new Vector2(0.630f, 0.256f) }),
            new EmblemConduit(5, 12, new[] { new Vector2(0.630f, 0.492f), new Vector2(0.646f, 0.340f), new Vector2(0.630f, 0.256f) }),
            new EmblemConduit(5, 13, new[] { new Vector2(0.630f, 0.492f), new Vector2(0.696f, 0.354f), new Vector2(0.724f, 0.262f) }),
            new EmblemConduit(7, 13, new[] { new Vector2(0.775f, 0.428f), new Vector2(0.744f, 0.332f), new Vector2(0.724f, 0.262f) }),
        };

        static EmblemSpace IkkiSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.92f, (stageW * 0.92f) / IkkiRatAspect);
            return new EmblemSpace(stageW, stageH, unit * IkkiRatAspect, unit, IkkiRatCenterY, 414f);
        }

        static int HitTestIkkiEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = IkkiSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.02f || p.x > 0.98f || p.y < 0.08f || p.y > 0.94f) return -1;

            // 1. Eye first (recessed inside Head).
            if (PointInPolygonOrNear(p, IkkiRatEyeSocket, false, 0.008f, IkkiRatAspect)) return 7;

            // 2. Twin Red rat ears (front ear checked first along overlap).
            if (PointInPolygonOrNear(p, IkkiRatFrontEar, false, 0.005f, IkkiRatAspect)) return 13;
            if (PointInPolygonOrNear(p, IkkiRatBackEar, false, 0.005f, IkkiRatAspect)) return 12;

            // 3. Four Yellow extremities (both front arms 11 & 9, both hind legs -> 10, tail tip -> 8).
            if (PointInPolygonOrNear(p, IkkiRatNearFrontArm, false, 0.008f, IkkiRatAspect)) return 11;
            if (PointInPolygonOrNear(p, IkkiRatFarFrontArm, false, 0.008f, IkkiRatAspect)) return 9;
            if (PointInPolygonOrNear(p, IkkiRatNearHindLeg, false, 0.008f, IkkiRatAspect)
                || PointInPolygonOrNear(p, IkkiRatFarHindLeg, false, 0.008f, IkkiRatAspect)) return 10;
            if (PointInPolygonOrNear(p, IkkiRatTailTip, false, 0.011f, IkkiRatAspect)) return 8;

            // 4. Tail mid & base segments (White).
            if (PointInPolygonOrNear(p, IkkiRatTailMid, false, 0.011f, IkkiRatAspect)) return 0;
            if (PointInPolygonOrNear(p, IkkiRatTailBase, false, 0.010f, IkkiRatAspect)) return 1;

            // 5. Seamless core body & sleek head/snout zones (White).
            if (PointInPolygonOrNear(p, IkkiRatHead, false, 0.005f, IkkiRatAspect)) return 6;
            if (PointInPolygonOrNear(p, IkkiRatShoulder, false, 0.005f, IkkiRatAspect)) return 5;
            if (PointInPolygonOrNear(p, IkkiRatSpine, false, 0.005f, IkkiRatAspect)) return 3;
            if (PointInPolygonOrNear(p, IkkiRatBelly, false, 0.005f, IkkiRatAspect)) return 4;
            if (PointInPolygonOrNear(p, IkkiRatHaunch, false, 0.005f, IkkiRatAspect)) return 2;

            // 6. Anchor pin fallback so clicking any visible gem marker always registers.
            return HitTestNearestAnchor(p, TalentCatalog.IkkiTree, 0.026f, IkkiRatAspect);
        }

        static void DrawIkkiEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = IkkiSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var sTailMid = new EmblemPartState(Loadouts.Ikki, mask, availMask, 0, hoveredNodeIndex, rejectedNodeIndex);
            var sTailBase = new EmblemPartState(Loadouts.Ikki, mask, availMask, 1, hoveredNodeIndex, rejectedNodeIndex);
            var sHaunch = new EmblemPartState(Loadouts.Ikki, mask, availMask, 2, hoveredNodeIndex, rejectedNodeIndex);
            var sSpine = new EmblemPartState(Loadouts.Ikki, mask, availMask, 3, hoveredNodeIndex, rejectedNodeIndex);
            var sBelly = new EmblemPartState(Loadouts.Ikki, mask, availMask, 4, hoveredNodeIndex, rejectedNodeIndex);
            var sShoulder = new EmblemPartState(Loadouts.Ikki, mask, availMask, 5, hoveredNodeIndex, rejectedNodeIndex);
            var sHead = new EmblemPartState(Loadouts.Ikki, mask, availMask, 6, hoveredNodeIndex, rejectedNodeIndex);
            var sEye = new EmblemPartState(Loadouts.Ikki, mask, availMask, 7, hoveredNodeIndex, rejectedNodeIndex);
            var sTailTip = new EmblemPartState(Loadouts.Ikki, mask, availMask, 8, hoveredNodeIndex, rejectedNodeIndex);
            var sFarArm = new EmblemPartState(Loadouts.Ikki, mask, availMask, 9, hoveredNodeIndex, rejectedNodeIndex);
            var sHindLegs = new EmblemPartState(Loadouts.Ikki, mask, availMask, 10, hoveredNodeIndex, rejectedNodeIndex);
            var sNearArm = new EmblemPartState(Loadouts.Ikki, mask, availMask, 11, hoveredNodeIndex, rejectedNodeIndex);
            var sBackEar = new EmblemPartState(Loadouts.Ikki, mask, availMask, 12, hoveredNodeIndex, rejectedNodeIndex);
            var sFrontEar = new EmblemPartState(Loadouts.Ikki, mask, availMask, 13, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Soft unified outer Shura crimson aura + active per-part tier glows.
            DrawEmblemPolygonGlow(p, space, IkkiRatTailUnified, false, 0.58f, IkkiGlowCrimson);
            DrawEmblemPolygonGlow(p, space, IkkiRatFarHindLeg, false, 0.45f, IkkiGlowCrimson);
            DrawEmblemPolygonGlow(p, space, IkkiRatNearHindLeg, false, 0.58f, IkkiGlowCrimson);
            DrawEmblemPolygonGlow(p, space, IkkiRatFarFrontArm, false, 0.52f, IkkiGlowCrimson);
            DrawEmblemPolygonGlow(p, space, IkkiRatNearFrontArm, false, 0.58f, IkkiGlowCrimson);
            DrawEmblemPolygonGlow(p, space, IkkiRatBodyUnified, false, 0.70f, IkkiGlowCrimson);
            DrawIkkiEarGlow(p, space, IkkiRatBackEar, sBackEar);
            DrawIkkiEarGlow(p, space, IkkiRatFrontEar, sFrontEar);

            DrawIkkiActiveGlow(p, space, IkkiRatTailTip, TalentTier.Yellow, sTailTip);
            DrawIkkiActiveGlow(p, space, IkkiRatTailMid, TalentTier.White, sTailMid);
            DrawIkkiActiveGlow(p, space, IkkiRatTailBase, TalentTier.White, sTailBase);
            DrawIkkiActiveGlow(p, space, IkkiRatFarHindLeg, TalentTier.Yellow, sHindLegs);
            DrawIkkiActiveGlow(p, space, IkkiRatNearHindLeg, TalentTier.Yellow, sHindLegs);
            DrawIkkiActiveGlow(p, space, IkkiRatFarFrontArm, TalentTier.Yellow, sFarArm);
            DrawIkkiActiveGlow(p, space, IkkiRatNearFrontArm, TalentTier.Yellow, sNearArm);
            DrawIkkiActiveGlow(p, space, IkkiRatHaunch, TalentTier.White, sHaunch);
            DrawIkkiActiveGlow(p, space, IkkiRatSpine, TalentTier.White, sSpine);
            DrawIkkiActiveGlow(p, space, IkkiRatBelly, TalentTier.White, sBelly);
            DrawIkkiActiveGlow(p, space, IkkiRatShoulder, TalentTier.White, sShoulder);
            DrawIkkiActiveGlow(p, space, IkkiRatHead, TalentTier.White, sHead);

            // 2. Far depth layer: Back Ear (12), Far Hind Leg (10 pair), Far Front Arm (9 — second arm!).
            DrawIkkiEar(p, space, IkkiRatBackEar, IkkiRatBackEarHollow, far: true, sBackEar);
            DrawIkkiFarLimb(p, space, IkkiRatFarHindLeg, sHindLegs, dimWhenUnlocked: true);
            DrawIkkiFarLimb(p, space, IkkiRatFarFrontArm, sFarArm, dimWhenUnlocked: false);

            // 3. Seamless unified base crest (Tail + flush Near Limbs + Body) — zero internal cracks when idle!
            FillEmblemPolygon(p, space, IkkiRatTailUnified, false, IkkiSteelBase);
            FillEmblemPolygon(p, space, IkkiRatNearHindLeg, false, IkkiSteelBase);
            FillEmblemPolygon(p, space, IkkiRatNearFrontArm, false, IkkiSteelBase);
            FillEmblemPolygon(p, space, IkkiRatBodyUnified, false, IkkiSteelBase);

            // Seamless active overlays on hovered / unlocked / rejected zones (matching Vespa's frame overlays).
            DrawIkkiSeamlessOverlay(p, space, IkkiRatTailTip, TalentTier.Yellow, sTailTip);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatTailMid, TalentTier.White, sTailMid);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatTailBase, TalentTier.White, sTailBase);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatHaunch, TalentTier.White, sHaunch);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatSpine, TalentTier.White, sSpine);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatBelly, TalentTier.White, sBelly);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatShoulder, TalentTier.White, sShoulder);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatHead, TalentTier.White, sHead);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatNearHindLeg, TalentTier.Yellow, sHindLegs);
            DrawIkkiSeamlessOverlay(p, space, IkkiRatNearFrontArm, TalentTier.Yellow, sNearArm);

            // Front Ear (13) with clean separation crease against Back Ear + dark nose tip + fierce recessed eye.
            StrokeEmblemPath(p, space, IkkiRatFrontEarCrease, false, IkkiDarkCrevice, 3.4f * space.ScaleNorm);
            DrawIkkiEar(p, space, IkkiRatFrontEar, IkkiRatFrontEarHollow, far: false, sFrontEar);
            FillEmblemPolygon(p, space, IkkiRatNoseTip, false, IkkiNoseDark);
            DrawIkkiEye(p, space, sEye);

            // 4. Post-factum conduits & concentric tier gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Ikki, IkkiConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.Ikki, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.84f);
            }
        }

        static void DrawIkkiEarGlow(Painter2D p, in EmblemSpace space, Vector2[] poly, EmblemPartState s)
        {
            if (s.Excluded && !s.Hovered && !s.Rejected) return;
            float boost = s.Rejected ? 1.75f
                : s.Hovered ? (s.Excluded ? 0.35f : 1.70f)
                : s.Unlocked ? 1.50f
                : 0.62f;
            DrawEmblemPolygonGlow(p, space, poly, false, boost, IkkiGlowCrimson);
        }

        static void DrawIkkiActiveGlow(Painter2D p, in EmblemSpace space, Vector2[] poly, TalentTier tier, EmblemPartState s)
        {
            if (s.Excluded || (!s.Unlocked && !s.Hovered && !s.Rejected)) return;
            Color tint = s.Rejected ? IkkiGlowCrimson
                : tier == TalentTier.Yellow ? IkkiGlowGold
                : IkkiGlowWhite;
            float boost = s.Rejected ? 1.75f : s.Hovered ? 1.65f : 1.35f;
            DrawEmblemPolygonGlow(p, space, poly, false, boost, tint);
        }

        static void DrawIkkiFarLimb(Painter2D p, in EmblemSpace space, Vector2[] poly, EmblemPartState s, bool dimWhenUnlocked)
        {
            Color fill = s.Rejected ? IkkiRejectTint
                : s.Unlocked ? (dimWhenUnlocked ? IkkiYellowFarUnlocked : IkkiYellowUnlocked)
                : s.Hovered ? IkkiYellowHover
                : s.Available ? IkkiSteelFarAvail
                : IkkiSteelFar;
            FillEmblemPolygon(p, space, poly, false, fill);

            bool lit = s.Hovered || s.Unlocked || s.Rejected;
            Color rim = lit ? IkkiPartRim(TalentTier.Yellow, s) : IkkiDarkCrevice;
            float rw = (lit ? (s.Hovered || s.Rejected ? 1.9f : 1.3f) : 2.0f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, poly, false, rim, rw);
        }

        static void DrawIkkiSeamlessOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, TalentTier tier, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered && !s.Available) return;
            Color fill = IkkiPartFill(tier, s, far: false);
            FillEmblemPolygon(p, space, poly, false, fill);
            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                float rw = (s.Hovered || s.Rejected ? 2.0f : 1.2f) * space.ScaleNorm;
                StrokeEmblemPolygon(p, space, poly, false, IkkiPartRim(tier, s), rw);
            }
        }

        static void DrawIkkiEar(Painter2D p, in EmblemSpace space, Vector2[] outer, Vector2[] hollow, bool far, EmblemPartState s)
        {
            FillEmblemPolygon(p, space, outer, false, IkkiPartFill(TalentTier.Red, s, far));
            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                float rw = (s.Hovered || s.Rejected ? 2.0f : 1.4f) * space.ScaleNorm;
                StrokeEmblemPolygon(p, space, outer, false, IkkiPartRim(TalentTier.Red, s), rw);
            }
            Color hollowCol = s.Rejected ? new Color(0.38f, 0.06f, 0.08f, 1f)
                : s.Excluded ? IkkiEarHollowExcluded
                : s.Unlocked ? IkkiEarHollowUnlocked
                : IkkiEarHollowIdle;
            FillEmblemPolygon(p, space, hollow, false, hollowCol);
        }

        static void DrawIkkiEye(Painter2D p, in EmblemSpace space, EmblemPartState s)
        {
            FillEmblemPolygon(p, space, IkkiRatEyeSocket, false, IkkiEyeSocketDark);
            if (s.Unlocked || s.Hovered || s.Rejected)
            {
                var tint = s.Rejected ? IkkiGlowCrimson : IkkiGlowWhite;
                DrawEmblemPolygonGlow(p, space, IkkiRatEye, false, s.Unlocked ? 1.50f : 1.30f, tint);
            }

            Color fill = s.Rejected ? IkkiRejectTint
                : s.Unlocked ? IkkiEyeUnlocked
                : s.Hovered ? IkkiEyeHover
                : IkkiEyeDark;
            FillEmblemPolygon(p, space, IkkiRatEye, false, fill);

            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                : s.Hovered ? new Color(1f, 0.98f, 0.90f, 0.98f)
                : s.Unlocked ? new Color(1f, 1f, 1f, 0.94f)
                : new Color(0.91f, 0.24f, 0.28f, 0.78f);
            float rw = (s.Hovered || s.Rejected ? 2.2f : s.Unlocked ? 1.7f : 1.3f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, IkkiRatEye, false, rim, rw);
        }

        static Color IkkiPartFill(TalentTier tier, EmblemPartState s, bool far)
        {
            if (s.Rejected) return IkkiRejectTint;
            if (s.Excluded) return s.Hovered ? new Color(0.28f, 0.23f, 0.28f, 1f) : IkkiExcludedDim;
            Color idleBase = far ? IkkiSteelEarFar : IkkiSteelBase;
            Color availBase = far ? IkkiSteelFarAvail : IkkiSteelAvail;
            return tier switch
            {
                TalentTier.Red => s.Unlocked ? IkkiRedUnlocked : s.Hovered ? IkkiRedHover : s.Available ? availBase : idleBase,
                TalentTier.Yellow => s.Unlocked ? IkkiYellowUnlocked : s.Hovered ? IkkiYellowHover : s.Available ? availBase : idleBase,
                _ => s.Unlocked ? IkkiWhiteUnlocked : s.Hovered ? IkkiSteelHover : s.Available ? availBase : idleBase,
            };
        }

        static Color IkkiPartRim(TalentTier tier, EmblemPartState s)
        {
            if (s.Rejected) return new Color(1f, 0.45f, 0.44f, 0.96f);
            if (s.Excluded) return new Color(0.70f, 0.40f, 0.42f, 0.58f);
            return tier switch
            {
                TalentTier.Red => s.Hovered ? new Color(1f, 0.86f, 0.80f, 0.96f) : new Color(1f, 0.65f, 0.63f, 0.88f),
                TalentTier.Yellow => s.Hovered ? new Color(1f, 0.98f, 0.82f, 0.96f) : new Color(1f, 0.95f, 0.68f, 0.84f),
                _ => s.Hovered ? new Color(1f, 1f, 1f, 0.94f) : new Color(1f, 1f, 1f, 0.80f),
            };
        }

        static bool TryGetIkkiTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                IkkiTalents.HonedTechnique => "Отточенная техника",
                IkkiTalents.SwordsmanVigor => "Стойкость мечника",
                IkkiTalents.ShuraStride => "Поступь Шуры",
                IkkiTalents.KeenEdge => "Быстрый взмах",
                IkkiTalents.PiercingLunge => "Прорывной рывок",
                IkkiTalents.ElusiveShadow => "Неуловимая тень",
                IkkiTalents.MasterPages => "Искусство книги",
                IkkiTalents.FirstLevelEye => "Глаз первого уровня",
                IkkiTalents.PhantomStrike => "Инстинкт и выпад",
                IkkiTalents.BladeParry => "Мастер парирования",
                IkkiTalents.ShuraMastery => "Вспышка Шуры",
                IkkiTalents.BookMastery => "Тайны книги",
                IkkiTalents.EternalShura => "Пылающая Шура",
                IkkiTalents.CursedShura => "Итто Расэцу",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetIkkiDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                IkkiTalents.HonedTechnique => DescriptionBlocks.Create()
                    .Summary("Повышает базовую Ловкость Икки.")
                    .Stat("Ловкость", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.HonedTechniqueAgilityBonus, "0")}")} {DescriptionBlocks.Muted("(65 → 77)")}")
                    .ToString(),
                IkkiTalents.SwordsmanVigor => DescriptionBlocks.Create()
                    .Summary("Повышает максимальный запас здоровья Икки.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.SwordsmanVigorMaxHealthBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2300)")}")
                    .ToString(),
                IkkiTalents.ShuraStride => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/ikki_f", "Шура")
                    .Summary("Увеличивает скорость передвижения Икки и усиливает телепортацию Шуры (F).")
                    .Stat("Скорость", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.ShuraStrideMoveSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(300 → 340 · под F: 625 → 665 · Пыл. 550 → 590 · Расэцу 700 → 740)")}")
                    .Stat("Дальность телепортации", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.ShuraStrideBlinkRangeBonus, "0")}")} {DescriptionBlocks.Muted("(500 → 625)")}")
                    .Stat("КД телепортации", $"{DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(IkkiTalents.ShuraStrideBlinkCdReduction, "0.#")}")} {DescriptionBlocks.Muted("(8 → 6\u00A0с)")}")
                    .ToString(),
                IkkiTalents.KeenEdge => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/ikki_q", "Удар")
                    .Summary("Усиливает «Удар» (Q): повышает урон, расширяет радиус и сокращает перезарядку.")
                    .Stat("Урон Q", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.KeenEdgeQDamageBonus, "0.###")} × ЛОВ")} {DescriptionBlocks.Muted("(1.869 → 2.243 × ЛОВ)")}")
                    .Stat("Перезарядка Q", $"{DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(IkkiTalents.KeenEdgeQCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(3.5 → 3\u00A0с)")}")
                    .Stat("Радиус Q", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.KeenEdgeQRadiusBonus, "0")}")} {DescriptionBlocks.Muted("(260 → 290)")}")
                    .ToString(),
                IkkiTalents.PiercingLunge => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/ikki_w", "Рывок")
                    .Summary("Усиливает «Рывок» (W): сокращает перезарядку, увеличивает дальность и урон.")
                    .Stat("Перезарядка W", $"{DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(IkkiTalents.PiercingLungeWCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(18 → 15\u00A0с)")}")
                    .Stat("Дальность W", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.PiercingLungeWDashBonus, "0")}")} {DescriptionBlocks.Muted("(650 → 775)")}")
                    .Stat("Урон W", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.PiercingLungeWDamageBonus, "0.###")} × ЛОВ")} {DescriptionBlocks.Muted("(2.224 → 2.598 × ЛОВ)")}")
                    .ToString(),
                IkkiTalents.ElusiveShadow => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/ikki_e", "Метка / Прыжок")
                    .Summary("Усиливает «Метку» (E) и «Прыжок» (E2): продлевает невидимость, снижает КД и повышает урон.")
                    .Stat("Перезарядка E", $"{DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(IkkiTalents.ElusiveShadowECooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(22 → 19\u00A0с)")}")
                    .Stat("Невидимость E", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(IkkiTalents.ElusiveShadowEInvisBonus, "0.#")}")} {DescriptionBlocks.Muted("(1 → 1.5\u00A0с)")}")
                    .Stat("Урон E2", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.ElusiveShadowE2DamageBonus, "0.###")} × ЛОВ")} {DescriptionBlocks.Muted("(3.177 → 3.7 × ЛОВ)")}")
                    .ToString(),
                IkkiTalents.MasterPages => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/ikki_r", "Книга")
                    .Summary("Усиливает все приёмы перемещения в «Книге» (R).")
                    .Stat("Перезарядка", $"{DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(IkkiTalents.MasterPagesBookCdReduction, "0.#")}")} {DescriptionBlocks.Muted("(10 → 7.5\u00A0с)")}")
                    .Stat("Дальность", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.MasterPagesBookRangeBonus, "0")}")} {DescriptionBlocks.Muted("(Q/W: 550 → 650 · E: 800 → 900)")}")
                    .ToString(),
                IkkiTalents.FirstLevelEye => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ikki_d", "Первый уровень")
                    .AbilityIcon("T", "Hud/ikki_t", "Тяжёлый удар")
                    .Summary("Расширяет область и замедление «Первого уровня» (D), а также сокращает перезарядку «Тяжёлого удара» (T).")
                    .Stat("Радиус D", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.FirstLevelEyeDRadiusBonus, "0")}")} {DescriptionBlocks.Muted("(750 → 900)")}")
                    .Stat("Замедление D", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(IkkiTalents.FirstLevelEyeDSlowDurationBonus)}")} {DescriptionBlocks.Muted("(1 → 1.25\u00A0с)")}")
                    .Stat("Перезарядка T", $"{DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(IkkiTalents.FirstLevelEyeTCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(50 → 42\u00A0с)")}")
                    .ToString(),
                IkkiTalents.PhantomStrike => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/ikki_t", "Тяжёлый удар")
                    .AbilityIcon("D", "Hud/ikki_d", "Первый уровень")
                    .Summary("Превращает «Тяжёлый удар» (T) в мгновенный телепорт за спину и открывает активный режим «Первого уровня» (D).")
                    .TalentPoints("yellow", "T · ТЯЖЁЛЫЙ УДАР", "Hud/ikki_t",
                        $"Во время полной подготовки расширяет радиус поиска до {DescriptionBlocks.Val(DescriptionBlocks.Num(IkkiT.MaxTeleportSearchRadius, "0"))} {DescriptionBlocks.Muted("(без досрочного выпуска по повторному T)")}.",
                        $"По завершении подготовки или по реакции телепортирует за спину ближайшего видимого врага ({DescriptionBlocks.Val(DescriptionBlocks.Num(IkkiT.TeleportBehindDistance, "0"))} позади) и {DescriptionBlocks.Accent("мгновенно бьёт без замаха")}.",
                        $"Реакция T срабатывает также на {DescriptionBlocks.Accent("применение вражеских предметов")} в радиусе реакции.")
                    .TalentPoints("yellow", "D · ПЕРВЫЙ УРОВЕНЬ", "Hud/ikki_d",
                        $"Открывает мгновенную активацию {DescriptionBlocks.Muted("(КД 45\u00A0с, независимо от пассивки)")}: на {DescriptionBlocks.Guard("3\u00A0с")} снимает КД и лимит целей ({DescriptionBlocks.Ctrl("−0.5\u00A0с")} длительности за срабатывание).",
                        $"Пассивная перезарядка снижена с {DescriptionBlocks.Muted("20\u00A0с")} до {DescriptionBlocks.Val("15\u00A0с")}.")
                    .ToString(),
                IkkiTalents.BladeParry => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/ikki_q", "Удар")
                    .AbilityIcon("W", "Hud/ikki_w", "Рывок")
                    .AbilityIcon("E", "Hud/ikki_e", "Прыжок")
                    .AbilityIcon("T", "Hud/ikki_t", "Тяжёлый удар")
                    .Summary("Усиливает «Удар» (Q) чистым уроном, превращает защитные стойки в парирование и направляет отражённые атаки в союзников врага.")
                    .TalentPoints("yellow", "Q · УДАР", "Hud/ikki_q",
                        $"Наносит {DescriptionBlocks.Accent("чистый урон")} вместо магического.",
                        $"Любое успешное парирование Икки {DescriptionBlocks.Guard("мгновенно сбрасывает КД Q")}.")
                    .TalentPoints("yellow", "ПАРИРОВАНИЕ И ОТРАЖЕНИЕ", "Hud/ikki_w",
                        $"Защитные стойки W (при подготовке и в конце рывка), E2 и T получают {DescriptionBlocks.Guard("парирование с отражением")} вместо обычного блока.",
                        $"Парирование в стойке W сразу разворачивает рывок на атакующего с {DescriptionBlocks.Accent("+1 LVL")}.",
                        $"Любое парирование Икки (включая Книгу W) перенаправляет вражеский рывок или снаряд {DescriptionBlocks.Accent("в ближайшего к атакующему видимого союзника")}, чтобы он поразил своего тиммейта.")
                    .ToString(),
                IkkiTalents.ShuraMastery => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/ikki_f", "Шура")
                    .AbilityIcon("F2", "Hud/ikki_f2", "Последний рывок")
                    .Summary("Открывает приём «Последний рывок» (F2) во время действия Шуры и расширяет сброс её телепортации.")
                    .TalentPoints("yellow", "F2 · ПОСЛЕДНИЙ РЫВОК", "Hud/ikki_f2",
                        $"Доступно под Шурой {DescriptionBlocks.Muted("(LVL 3 · КД 25\u00A0с)")}: разгон {DescriptionBlocks.Val("1.2\u00A0с")} с защитой от способностей по площади, затем сквозной рывок на {DescriptionBlocks.Val("900")} {DescriptionBlocks.Muted("(при ≤ 50% HP сквозь стены)")}.",
                        $"Урон каждому врагу на пути: {DescriptionBlocks.Accent("2.5 × ЛОВ + 22.75%")} недостающего HP Икки {DescriptionBlocks.Muted("(чист.)")} и оглушение {DescriptionBlocks.Ctrl("1\u00A0с")}.",
                        $"Промах: потеря {DescriptionBlocks.Ctrl("35%")} текущего HP {DescriptionBlocks.Muted("(мин. 1)")} и оглушение {DescriptionBlocks.Ctrl("2\u00A0с")}. Расходует Шуру {DescriptionBlocks.Muted("(если не постоянная)")}.")
                    .TalentPoints("yellow", "F · ТЕЛЕПОРТАЦИЯ ШУРЫ", "Hud/ikki_f",
                        $"Перезарядка телепортации мгновенно сбрасывается при попадании не только Q, но и {DescriptionBlocks.Guard("W, E2 и T")}.")
                    .ToString(),
                IkkiTalents.BookMastery => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/ikki_r", "Книга")
                    .AbilityIcon("Q", "Hud/ikki_q", "Удар")
                    .Summary("Усиливает все три приёма «Книги» (R): проход сквозь стены и невидимость, парирование при отступлении и выход за спину с усиленным ударом.")
                    .TalentPoints("yellow", "КНИГА · Q (ВПЕРЁД)", "Hud/ikki_rq",
                        $"Даёт {DescriptionBlocks.Guard($"невидимость на {DescriptionBlocks.Sec(IkkiTalents.BookMasteryInvisibilityDuration, "0.#")}")} и проходит {DescriptionBlocks.Accent("сквозь стены и препятствия")}.")
                    .TalentPoints("yellow", "КНИГА · W (ОТСТУПЛЕНИЕ)", "Hud/ikki_rw",
                        $"Получает {DescriptionBlocks.Accent($"+{IkkiTalents.BookMasteryBookWLevelBonus} LVL")} отражения.",
                        $"Успешное отражение атаки мгновенно {DescriptionBlocks.Guard("сбрасывает КД Книги W")} и даёт {DescriptionBlocks.Guard($"невидимость на {DescriptionBlocks.Sec(IkkiTalents.BookMasteryBookWParryInvisDuration, "0.#")}")}.")
                    .TalentPoints("yellow", "КНИГА · E (СБЛИЖЕНИЕ)", "Hud/ikki_re",
                        $"Даёт {DescriptionBlocks.Guard($"невидимость на {DescriptionBlocks.Sec(IkkiTalents.BookMasteryInvisibilityDuration, "0.#")}")} и приземляет Икки {DescriptionBlocks.Accent("за спиной цели")}.",
                        $"Следующий «Удар» (Q) в течение {DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.BookMasteryEmpoweredQDuration, "0.#"))} наносит {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.BookMasteryEmpoweredQDamageBonusPct, "0")}% урона")}.")
                    .ToString(),
                IkkiTalents.EternalShura => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/ikki_f", "Шура")
                    .AbilityIcon("G", "Hud/ikki_g", "Итто Шура")
                    .Summary("Делает Шуру постоянной после активации: она постепенно выжигает здоровье Икки, с каждой секундой горения усиливая его характеристики, скорость и подготовку, добавляет урон от потерянного HP и снимает запрет лечения на G.")
                    .TalentPoints("red", "F · ПЫЛАЮЩАЯ ШУРА", "Hud/ikki_f",
                        $"Активируется вручную и действует {DescriptionBlocks.Guard("постоянно")} до выгорания, смерти или конца раунда {DescriptionBlocks.Muted("(не расходуется при F2 и G, не снимается развеиванием)")}.",
                        $"Стартовые бонусы: {DescriptionBlocks.Val("+15 ЛОВ")}, скорость {DescriptionBlocks.Guard("550")} {DescriptionBlocks.Muted("(−75 от обычной Шуры)")}, {DescriptionBlocks.Accent("+1 LVL")} боевым умениям и телепортацию.",
                        $"Пока активна, все способности Икки наносят доп. урон {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraLostHealthDamagePct, "0.#")}%")} от недостающего HP Икки.")
                    .TalentPoints("red", "G · ИТТО ШУРА", "Hud/ikki_g",
                        $"Больше {DescriptionBlocks.Guard("не отнимает HP")} {DescriptionBlocks.Muted("(нет двойного выжигания)")} и {DescriptionBlocks.Guard("не запрещает лечение")} Икки во время замедления времени.")
                    .TalentPoints("red", "ПЛАМЯ И РАЗГОН", null,
                        $"Каждую секунду добавляет стак выжигания, отнимающий {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraHpBurnPctPerStack * 100f, "0.##")}%")} макс. HP/с за стак {DescriptionBlocks.Muted("(0.1%, 0.2%, 0.3%… — когда тик должен убить Икки, вместо смерти оставляет 1 HP и завершает Шуру)")}.",
                        $"За каждый стак горения усиливает Икки: {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraStatsGainPerStack, "0.##")}")} ко всем характеристикам, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraMoveSpeedGainPerStack, "0.#")}")} скорости и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.BurningShuraDashSpeedPctPerStack, "0.##")}%")} скорости всех рывков.",
                        $"Каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.BurningShuraCastBonusIntervalStacks, "0"))} сокращает время подготовки способностей на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(IkkiTalents.BurningShuraCastBonusStep, "0.##")}")} {DescriptionBlocks.Muted("(кроме комбо G и мгновенных способностей)")}.")
                    .ToString(),
                IkkiTalents.CursedShura => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/ikki_f", "Шура")
                    .AbilityIcon("G", "Hud/ikki_g", "Итто Шура")
                    .Summary("Делает Шуру постоянной после активации и заметно усиливает характеристики и скорость ценой нарастающего ослабления без потери здоровья.")
                    .TalentPoints("red", "F · ИТТО РАСЭЦУ", "Hud/ikki_f",
                        $"Активируется вручную и действует {DescriptionBlocks.Guard("постоянно")} до смерти или конца раунда {DescriptionBlocks.Muted("(не расходуется при F2 и G, не снимается развеиванием)")}.",
                        $"Бонусы: {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(IkkiTalents.CursedShuraAllStatsBonus, "0.#")}")} ко всем характеристикам {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Num(15f + IkkiTalents.CursedShuraAllStatsBonus, "0.#")} ЛОВ суммарно)")}, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(IkkiTalents.CursedShuraMoveSpeedBonus, "0")}")} скорости {DescriptionBlocks.Muted("(700 · невосприимчивость к замедлениям скорости)")} и {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(IkkiTalents.CursedShuraCastReduction, "0.#")}")} времени подготовки способностей пока активна {DescriptionBlocks.Muted("(без доп. +1 LVL)")}.")
                    .TalentPoints("red", "G · ИТТО ШУРА", "Hud/ikki_g",
                        $"Поднимает предел замедления времени с {DescriptionBlocks.Muted($"{DescriptionBlocks.Num(IkkiCombo.BaseSlowCap, "0")}%")} до {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(IkkiCombo.CursedShuraSlowCap, "0")}%")}.",
                        $"Активация G {DescriptionBlocks.Guard("снимает половину")} накопленных стаков «Истощения Шуры».")
                    .TalentPoints("red", "ПРОКЛЯТИЕ", null,
                        $"Каждую секунду накладывает неразвеиваемое ослабление: {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(IkkiTalents.CursedShuraStatsDrainPerStack, "0.####")}")} ко всем характеристикам, {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(IkkiTalents.CursedShuraMoveSpeedDrainPerStack, "0.###")}")} скорости и {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(IkkiTalents.CursedShuraDashSlowPctPerStack, "0.###")}%")} скорости всех рывков {DescriptionBlocks.Muted("(не сжигает HP)")}.",
                        $"Каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(IkkiTalents.CursedShuraCastPenaltyIntervalStacks, "0"))} увеличивает время подготовки способностей на {DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(IkkiTalents.CursedShuraCastPenaltyStep, "0.#####")}")} {DescriptionBlocks.Muted("(кроме комбо G и мгновенных способностей)")}.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
