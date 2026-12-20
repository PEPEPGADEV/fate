using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float RicardoLogoSpan = 0.90f;
        const float RicardoLogoCenterY = 0.492f;

        readonly struct RicardoDot
        {
            public readonly Vector2 Pos;
            public readonly float Radius;

            public RicardoDot(Vector2 pos, float radius)
            {
                Pos = pos;
                Radius = radius;
            }
        }

        // Smooth forehead crown arc shared seamlessly by hair spikes 1..3 and the pompadour head dome.
        static readonly Vector2 RicFh0 = new Vector2(0.344f, 0.344f);
        static readonly Vector2 RicFh1 = new Vector2(0.388f, 0.334f);
        static readonly Vector2 RicFh2 = new Vector2(0.434f, 0.326f);
        static readonly Vector2 RicFh3 = new Vector2(0.495f, 0.322f);
        static readonly Vector2 RicFh4 = new Vector2(0.556f, 0.328f);
        static readonly Vector2 RicFh5 = new Vector2(0.606f, 0.340f);
        static readonly Vector2 RicFh6 = new Vector2(0.654f, 0.358f);

        static readonly Vector2[] RicardoForeheadArc = { RicFh0, RicFh1, RicFh2, RicFh3, RicFh4, RicFh5, RicFh6 };

        // Decorative ambient flame wisps and back collar tufts matching the reference silhouette.
        static readonly Vector2[] RicardoWispLowerLeft = SmoothClosedRicardo(new[]
        {
            new Vector2(0.112f, 0.576f), new Vector2(0.112f, 0.576f),
            new Vector2(0.145f, 0.625f), new Vector2(0.198f, 0.642f), new Vector2(0.215f, 0.700f),
            new Vector2(0.165f, 0.722f), new Vector2(0.118f, 0.676f), new Vector2(0.104f, 0.622f),
        }, 3);

        static readonly Vector2[] RicardoWispUpperRight = SmoothClosedRicardo(new[]
        {
            new Vector2(0.778f, 0.244f), new Vector2(0.836f, 0.214f), new Vector2(0.888f, 0.228f),
            new Vector2(0.916f, 0.264f), new Vector2(0.916f, 0.264f),
            new Vector2(0.870f, 0.252f), new Vector2(0.822f, 0.260f), new Vector2(0.774f, 0.292f),
        }, 3);

        static readonly Vector2[] RicardoBackCollarLeft =
        {
            new Vector2(0.206f, 0.624f), new Vector2(0.264f, 0.684f),
            new Vector2(0.285f, 0.772f), new Vector2(0.198f, 0.728f),
        };

        static readonly Vector2[] RicardoBackCollarRight =
        {
            new Vector2(0.768f, 0.630f), new Vector2(0.774f, 0.728f),
            new Vector2(0.692f, 0.772f), new Vector2(0.708f, 0.684f),
        };

        // 4 Interactive outer flames (White 0..3: Left, Top-Left, Top-Crown Wave, Right Wing).
        static readonly Vector2[][] RicardoFlamePolys =
        {
            SmoothClosedRicardo(new[]
            {
                new Vector2(0.244f, 0.494f), new Vector2(0.184f, 0.464f), new Vector2(0.132f, 0.402f),
                new Vector2(0.092f, 0.362f), new Vector2(0.072f, 0.312f), new Vector2(0.084f, 0.256f),
                new Vector2(0.128f, 0.212f), new Vector2(0.128f, 0.212f),
                new Vector2(0.124f, 0.268f), new Vector2(0.156f, 0.306f), new Vector2(0.204f, 0.312f),
                new Vector2(0.236f, 0.304f), new Vector2(0.236f, 0.304f),
                new Vector2(0.212f, 0.362f), new Vector2(0.246f, 0.408f), new Vector2(0.248f, 0.462f),
            }, 3),
            SmoothClosedRicardo(new[]
            {
                new Vector2(0.268f, 0.366f), new Vector2(0.254f, 0.272f), new Vector2(0.254f, 0.272f),
                new Vector2(0.294f, 0.284f), new Vector2(0.332f, 0.250f), new Vector2(0.324f, 0.168f),
                new Vector2(0.354f, 0.112f), new Vector2(0.408f, 0.078f), new Vector2(0.408f, 0.078f),
                new Vector2(0.404f, 0.140f), new Vector2(0.432f, 0.174f), new Vector2(0.482f, 0.184f),
                new Vector2(0.518f, 0.222f), new Vector2(0.498f, 0.270f), new Vector2(0.354f, 0.344f),
                new Vector2(0.292f, 0.368f),
            }, 3),
            SmoothClosedRicardo(new[]
            {
                new Vector2(0.496f, 0.230f), new Vector2(0.542f, 0.180f), new Vector2(0.562f, 0.126f),
                new Vector2(0.550f, 0.082f), new Vector2(0.502f, 0.048f), new Vector2(0.502f, 0.048f),
                new Vector2(0.568f, 0.042f), new Vector2(0.636f, 0.056f), new Vector2(0.692f, 0.088f),
                new Vector2(0.728f, 0.140f), new Vector2(0.732f, 0.198f), new Vector2(0.706f, 0.254f),
                new Vector2(0.658f, 0.310f), new Vector2(0.568f, 0.278f),
            }, 3),
            SmoothClosedRicardo(new[]
            {
                new Vector2(0.708f, 0.496f), new Vector2(0.774f, 0.460f), new Vector2(0.858f, 0.422f),
                new Vector2(0.914f, 0.428f), new Vector2(0.914f, 0.428f),
                new Vector2(0.916f, 0.510f), new Vector2(0.876f, 0.574f), new Vector2(0.806f, 0.614f),
                new Vector2(0.736f, 0.634f), new Vector2(0.706f, 0.588f),
            }, 3),
        };

        // 4 Interactive top spiky-hair crown blades (White 4..7) abutting seamlessly across the pompadour crown.
        static readonly Vector2[][] RicardoSpikePolys =
        {
            new[]
            {
                RicFh0, new Vector2(0.356f, 0.282f), new Vector2(0.392f, 0.218f),
                new Vector2(0.444f, 0.166f), new Vector2(0.428f, 0.246f), new Vector2(0.428f, 0.284f),
                RicFh2, RicFh1,
            },
            new[]
            {
                RicFh2, new Vector2(0.428f, 0.284f), new Vector2(0.464f, 0.262f),
                new Vector2(0.488f, 0.242f), new Vector2(0.512f, 0.258f), new Vector2(0.552f, 0.194f),
                new Vector2(0.592f, 0.144f), new Vector2(0.578f, 0.242f), RicFh4, RicFh3,
            },
            new[]
            {
                RicFh4, new Vector2(0.578f, 0.242f), new Vector2(0.636f, 0.184f),
                new Vector2(0.708f, 0.126f), new Vector2(0.684f, 0.236f), RicFh6, RicFh5,
            },
            new[]
            {
                RicFh6, new Vector2(0.736f, 0.272f), new Vector2(0.818f, 0.202f),
                new Vector2(0.774f, 0.312f), new Vector2(0.752f, 0.362f), new Vector2(0.788f, 0.382f),
                new Vector2(0.748f, 0.448f), new Vector2(0.714f, 0.506f), new Vector2(0.696f, 0.436f),
            },
        };

        // Seamless unified hair crown fill + outer contour only (zero internal temple seam in idle/preview).
        static readonly Vector2[] RicardoHairCrownUnified =
        {
            RicFh0, new Vector2(0.356f, 0.282f), new Vector2(0.392f, 0.218f), new Vector2(0.444f, 0.166f),
            new Vector2(0.428f, 0.284f), new Vector2(0.464f, 0.262f), new Vector2(0.488f, 0.242f),
            new Vector2(0.512f, 0.258f), new Vector2(0.552f, 0.194f), new Vector2(0.592f, 0.144f),
            new Vector2(0.578f, 0.242f), new Vector2(0.636f, 0.184f), new Vector2(0.708f, 0.126f),
            new Vector2(0.684f, 0.236f), RicFh6,
            new Vector2(0.736f, 0.272f), new Vector2(0.818f, 0.202f), new Vector2(0.774f, 0.312f),
            new Vector2(0.752f, 0.362f), new Vector2(0.788f, 0.382f), new Vector2(0.748f, 0.448f),
            new Vector2(0.714f, 0.506f), new Vector2(0.696f, 0.436f),
            RicFh6, RicFh5, RicFh4, RicFh3, RicFh2, RicFh1,
        };

        static readonly Vector2[] RicardoHairOuterRim =
        {
            RicFh0, new Vector2(0.356f, 0.282f), new Vector2(0.392f, 0.218f), new Vector2(0.444f, 0.166f),
            new Vector2(0.428f, 0.284f), new Vector2(0.464f, 0.262f), new Vector2(0.488f, 0.242f),
            new Vector2(0.512f, 0.258f), new Vector2(0.552f, 0.194f), new Vector2(0.592f, 0.144f),
            new Vector2(0.578f, 0.242f), new Vector2(0.636f, 0.184f), new Vector2(0.708f, 0.126f),
            new Vector2(0.684f, 0.236f), RicFh6,
            new Vector2(0.736f, 0.272f), new Vector2(0.818f, 0.202f), new Vector2(0.774f, 0.312f),
            new Vector2(0.752f, 0.362f), new Vector2(0.788f, 0.382f), new Vector2(0.748f, 0.448f),
            new Vector2(0.714f, 0.506f),
        };

        // Main obsidian pompadour dome + face/jawline silhouette.
        static readonly Vector2[] RicardoHeadFace =
        {
            RicFh0, RicFh1, RicFh2, RicFh3, RicFh4, RicFh5, RicFh6,
            new Vector2(0.696f, 0.436f), new Vector2(0.714f, 0.506f), new Vector2(0.708f, 0.608f),
            new Vector2(0.680f, 0.728f), new Vector2(0.620f, 0.838f), new Vector2(0.542f, 0.916f),
            new Vector2(0.434f, 0.916f), new Vector2(0.356f, 0.838f), new Vector2(0.296f, 0.728f),
            new Vector2(0.264f, 0.608f), new Vector2(0.240f, 0.506f), new Vector2(0.222f, 0.492f),
            new Vector2(0.246f, 0.476f), new Vector2(0.232f, 0.408f), new Vector2(0.286f, 0.366f),
        };

        static readonly Vector2[] RicardoLeftTempleRim =
        {
            new Vector2(0.264f, 0.608f), new Vector2(0.240f, 0.506f), new Vector2(0.222f, 0.492f),
            new Vector2(0.246f, 0.476f), new Vector2(0.232f, 0.408f), new Vector2(0.286f, 0.366f),
            RicFh0,
        };

        static readonly Vector2[] RicardoJawlineRim =
        {
            new Vector2(0.262f, 0.598f), new Vector2(0.296f, 0.728f), new Vector2(0.356f, 0.838f),
            new Vector2(0.434f, 0.916f), new Vector2(0.542f, 0.916f), new Vector2(0.620f, 0.838f),
            new Vector2(0.680f, 0.728f), new Vector2(0.710f, 0.598f),
        };

        // 4 Interactive lower cloak collar spikes (Yellow 8..11: Left Upper, Left Lower, Right Upper, Right Lower).
        static readonly Vector2[][] RicardoCloakPolys =
        {
            new[]
            {
                new Vector2(0.144f, 0.690f), new Vector2(0.208f, 0.720f), new Vector2(0.268f, 0.764f),
                new Vector2(0.350f, 0.854f), new Vector2(0.276f, 0.844f), new Vector2(0.234f, 0.828f),
                new Vector2(0.194f, 0.768f),
            },
            new[]
            {
                new Vector2(0.130f, 0.824f), new Vector2(0.196f, 0.824f), new Vector2(0.256f, 0.836f),
                new Vector2(0.350f, 0.854f), new Vector2(0.402f, 0.898f), new Vector2(0.252f, 0.898f),
                new Vector2(0.192f, 0.870f),
            },
            new[]
            {
                new Vector2(0.838f, 0.690f), new Vector2(0.786f, 0.768f), new Vector2(0.746f, 0.828f),
                new Vector2(0.704f, 0.844f), new Vector2(0.626f, 0.854f), new Vector2(0.710f, 0.764f),
                new Vector2(0.772f, 0.720f),
            },
            new[]
            {
                new Vector2(0.832f, 0.822f), new Vector2(0.774f, 0.868f), new Vector2(0.720f, 0.898f),
                new Vector2(0.574f, 0.898f), new Vector2(0.626f, 0.854f), new Vector2(0.722f, 0.836f),
                new Vector2(0.776f, 0.824f),
            },
        };

        static readonly Vector2[][] RicardoCloakInlays =
        {
            ShrinkRicardoPoly(RicardoCloakPolys[0], new Vector2(0.236f, 0.774f), 0.64f, 0.60f),
            ShrinkRicardoPoly(RicardoCloakPolys[1], new Vector2(0.256f, 0.868f), 0.64f, 0.60f),
            ShrinkRicardoPoly(RicardoCloakPolys[2], new Vector2(0.742f, 0.774f), 0.64f, 0.60f),
            ShrinkRicardoPoly(RicardoCloakPolys[3], new Vector2(0.720f, 0.868f), 0.64f, 0.60f),
        };

        // 2 Interactive glowing eyes + sweeping energy glare flares (Red 12 Left The Family, Red 13 Right The Middle).
        static readonly Vector2[] RicardoEyeUnifiedLeft =
        {
            new Vector2(0.090f, 0.430f), new Vector2(0.178f, 0.476f), new Vector2(0.254f, 0.538f),
            new Vector2(0.308f, 0.610f), new Vector2(0.376f, 0.648f), new Vector2(0.422f, 0.698f),
            new Vector2(0.450f, 0.762f), new Vector2(0.380f, 0.760f), new Vector2(0.312f, 0.720f),
            new Vector2(0.294f, 0.662f), new Vector2(0.288f, 0.624f), new Vector2(0.240f, 0.562f),
            new Vector2(0.168f, 0.494f),
        };

        static readonly Vector2[] RicardoEyeCoreLeft =
        {
            new Vector2(0.296f, 0.608f), new Vector2(0.376f, 0.648f), new Vector2(0.422f, 0.698f),
            new Vector2(0.450f, 0.762f), new Vector2(0.380f, 0.760f), new Vector2(0.312f, 0.720f),
            new Vector2(0.294f, 0.662f),
        };

        static readonly Vector2[] RicardoEyeUnifiedRight =
        {
            new Vector2(0.886f, 0.430f), new Vector2(0.808f, 0.494f), new Vector2(0.736f, 0.562f),
            new Vector2(0.688f, 0.624f), new Vector2(0.682f, 0.662f), new Vector2(0.664f, 0.720f),
            new Vector2(0.596f, 0.760f), new Vector2(0.526f, 0.762f), new Vector2(0.554f, 0.698f),
            new Vector2(0.600f, 0.648f), new Vector2(0.668f, 0.610f), new Vector2(0.722f, 0.538f),
            new Vector2(0.798f, 0.476f),
        };

        static readonly Vector2[] RicardoEyeCoreRight =
        {
            new Vector2(0.680f, 0.608f), new Vector2(0.682f, 0.662f), new Vector2(0.664f, 0.720f),
            new Vector2(0.596f, 0.760f), new Vector2(0.526f, 0.762f), new Vector2(0.554f, 0.698f),
            new Vector2(0.600f, 0.648f),
        };

        // Precomputed 45-degree comic-book halftone dot grids (zero per-frame allocation or containment tests).
        static readonly RicardoDot[] RicardoHeadHalftone = BuildRicardoHalftone(RicardoHeadFace, 0.025f, 0.0014f, 0.0084f, 0.34f, 0.56f);
        static readonly RicardoDot[] RicardoCrownHalftone = BuildRicardoHalftone(RicardoHairCrownUnified, 0.025f, 0.0058f, 0.0076f, 0.10f, 0.52f);
        static readonly RicardoDot[][] RicardoSpikeHalftones =
        {
            BuildRicardoHalftone(RicardoSpikePolys[0], 0.025f, 0.0052f, 0.0068f, 0.10f, 0.52f),
            BuildRicardoHalftone(RicardoSpikePolys[1], 0.025f, 0.0052f, 0.0068f, 0.10f, 0.52f),
            BuildRicardoHalftone(RicardoSpikePolys[2], 0.025f, 0.0052f, 0.0068f, 0.10f, 0.52f),
            BuildRicardoHalftone(RicardoSpikePolys[3], 0.025f, 0.0052f, 0.0068f, 0.10f, 0.52f),
        };
        static readonly RicardoDot[][] RicardoFlameHalftones =
        {
            BuildRicardoHalftone(RicardoFlamePolys[0], 0.027f, 0.0052f, 0.0060f, 0.00f, 1.00f),
            BuildRicardoHalftone(RicardoFlamePolys[1], 0.027f, 0.0052f, 0.0060f, 0.00f, 1.00f),
            BuildRicardoHalftone(RicardoFlamePolys[2], 0.027f, 0.0052f, 0.0060f, 0.00f, 1.00f),
            BuildRicardoHalftone(RicardoFlamePolys[3], 0.027f, 0.0052f, 0.0060f, 0.00f, 1.00f),
        };

        // Post-factum conduits traced organically along Ricardo's flames, spiky crown, glowing eyes, and cloak collar.
        static readonly EmblemConduit[] RicardoConduits =
        {
            // Outer flame arc
            new EmblemConduit(0, 1, new[] { new Vector2(0.154f, 0.348f), new Vector2(0.246f, 0.278f), new Vector2(0.354f, 0.184f) }),
            new EmblemConduit(1, 2, new[] { new Vector2(0.354f, 0.184f), new Vector2(0.494f, 0.132f), new Vector2(0.614f, 0.098f) }),
            new EmblemConduit(2, 7, new[] { new Vector2(0.614f, 0.098f), new Vector2(0.692f, 0.218f), new Vector2(0.736f, 0.334f) }),
            new EmblemConduit(7, 3, new[] { new Vector2(0.736f, 0.334f), new Vector2(0.782f, 0.440f), new Vector2(0.822f, 0.542f) }),
            // Spiky hair crown chain + flame ties
            new EmblemConduit(4, 5, new[] { new Vector2(0.398f, 0.282f), new Vector2(0.468f, 0.272f), new Vector2(0.538f, 0.256f) }),
            new EmblemConduit(5, 6, new[] { new Vector2(0.538f, 0.256f), new Vector2(0.590f, 0.252f), new Vector2(0.638f, 0.250f) }),
            new EmblemConduit(6, 7, new[] { new Vector2(0.638f, 0.250f), new Vector2(0.688f, 0.292f), new Vector2(0.736f, 0.334f) }),
            new EmblemConduit(0, 4, new[] { new Vector2(0.154f, 0.348f), new Vector2(0.284f, 0.324f), new Vector2(0.398f, 0.282f) }),
            new EmblemConduit(1, 4, new[] { new Vector2(0.354f, 0.184f), new Vector2(0.398f, 0.282f) }),
            new EmblemConduit(2, 5, new[] { new Vector2(0.614f, 0.098f), new Vector2(0.570f, 0.182f), new Vector2(0.538f, 0.256f) }),
            new EmblemConduit(2, 6, new[] { new Vector2(0.614f, 0.098f), new Vector2(0.638f, 0.250f) }),
            // Eyes <-> flames, crown spikes, and lower cloak spikes
            new EmblemConduit(0, 12, new[] { new Vector2(0.154f, 0.348f), new Vector2(0.246f, 0.540f), new Vector2(0.370f, 0.698f) }),
            new EmblemConduit(4, 12, new[] { new Vector2(0.398f, 0.282f), new Vector2(0.382f, 0.490f), new Vector2(0.370f, 0.698f) }),
            new EmblemConduit(5, 12, new[] { new Vector2(0.538f, 0.256f), new Vector2(0.456f, 0.480f), new Vector2(0.370f, 0.698f) }),
            new EmblemConduit(6, 13, new[] { new Vector2(0.638f, 0.250f), new Vector2(0.622f, 0.478f), new Vector2(0.606f, 0.698f) }),
            new EmblemConduit(7, 13, new[] { new Vector2(0.736f, 0.334f), new Vector2(0.674f, 0.518f), new Vector2(0.606f, 0.698f) }),
            new EmblemConduit(3, 13, new[] { new Vector2(0.822f, 0.542f), new Vector2(0.710f, 0.624f), new Vector2(0.606f, 0.698f) }),
            // Lower cloak spikes + chin bridge
            new EmblemConduit(8, 12, new[] { new Vector2(0.236f, 0.774f), new Vector2(0.304f, 0.736f), new Vector2(0.370f, 0.698f) }),
            new EmblemConduit(9, 12, new[] { new Vector2(0.256f, 0.868f), new Vector2(0.332f, 0.800f), new Vector2(0.370f, 0.698f) }),
            new EmblemConduit(8, 9, new[] { new Vector2(0.236f, 0.774f), new Vector2(0.246f, 0.822f), new Vector2(0.256f, 0.868f) }),
            new EmblemConduit(10, 13, new[] { new Vector2(0.742f, 0.774f), new Vector2(0.674f, 0.736f), new Vector2(0.606f, 0.698f) }),
            new EmblemConduit(11, 13, new[] { new Vector2(0.720f, 0.868f), new Vector2(0.646f, 0.800f), new Vector2(0.606f, 0.698f) }),
            new EmblemConduit(10, 11, new[] { new Vector2(0.742f, 0.774f), new Vector2(0.730f, 0.822f), new Vector2(0.720f, 0.868f) }),
            new EmblemConduit(9, 11, new[] { new Vector2(0.256f, 0.868f), new Vector2(0.434f, 0.908f), new Vector2(0.542f, 0.908f), new Vector2(0.720f, 0.868f) }),
        };

        // Palette: cohesive obsidian-violet comic silhouette — unlocked Whites ignite into electric neon-orchid
        // flames and amethyst-charged hair with glowing lavender dots; unlocked Yellows gain Middle-Syndicate
        // dark-plum & burnished-gold metallic trim; unlocked Reds blaze crimson-scarlet.
        static readonly Color RicardoAuraViolet = HudTheme.Hex(0x7222F0);
        static readonly Color RicardoRimViolet = HudTheme.Hex(0x664AD6);
        static readonly Color RicardoRimVioletBright = HudTheme.Hex(0x7E60FF);
        static readonly Color RicardoObsidian = new Color(0.035f, 0.020f, 0.059f, 1.00f);
        static readonly Color RicardoBackCollarFill = HudTheme.Hex(0x2A1652);
        static readonly Color RicardoHairDotIdle = new Color(0.32f, 0.13f, 0.54f, 0.62f);
        static readonly Color RicardoHairDotAvail = new Color(0.48f, 0.22f, 0.78f, 0.72f);
        static readonly Color RicardoHairDotUnlocked = new Color(0.88f, 0.68f, 1.00f, 0.90f);
        static readonly Color RicardoHairDotHover = new Color(0.95f, 0.82f, 1.00f, 0.96f);

        static readonly Color RicardoFlameIdle = HudTheme.Hex(0x7C34C2);
        static readonly Color RicardoFlameAvail = HudTheme.Hex(0x9A48DE);
        static readonly Color RicardoFlameUnlocked = HudTheme.Hex(0xDA7CFF);
        static readonly Color RicardoFlameHover = HudTheme.Hex(0xE89EFF);
        static readonly Color RicardoFlameDotIdle = new Color(0.32f, 0.09f, 0.58f, 0.44f);
        static readonly Color RicardoFlameDotLit = new Color(0.60f, 0.18f, 0.91f, 0.38f);
        static readonly Color RicardoFlameRimLit = HudTheme.Hex(0xF8E4FF);

        static readonly Color RicardoSpikeAvail = new Color(0.085f, 0.045f, 0.150f, 1.00f);
        static readonly Color RicardoSpikeUnlocked = HudTheme.Hex(0x34135E);
        static readonly Color RicardoSpikeHover = HudTheme.Hex(0x461C7A);
        static readonly Color RicardoSpikeRimLit = HudTheme.Hex(0xF0D8FF);
        static readonly Color RicardoSpikeSepInk = new Color(0.09f, 0.03f, 0.18f, 0.96f);

        static readonly Color RicardoCloakAvail = new Color(0.105f, 0.070f, 0.135f, 1.00f);
        static readonly Color RicardoCloakAvailRim = HudTheme.Hex(0xDDA83A);
        static readonly Color RicardoCloakUnlocked = HudTheme.Hex(0x211128);
        static readonly Color RicardoCloakUnlockedInlay = HudTheme.Hex(0x724722);
        static readonly Color RicardoCloakHover = HudTheme.Hex(0x341A2E);
        static readonly Color RicardoCloakHoverInlay = HudTheme.Hex(0x98612C);
        static readonly Color RicardoCloakSepInk = new Color(0.14f, 0.06f, 0.02f, 0.92f);

        static readonly Color RicardoEyeIdle = HudTheme.Hex(0xF688F2);
        static readonly Color RicardoFlareIdle = HudTheme.Hex(0xFA9AF6);
        static readonly Color RicardoEyeAvail = HudTheme.Hex(0xF66698);
        static readonly Color RicardoFlareAvail = HudTheme.Hex(0xFF88B0);
        static readonly Color RicardoEyeHover = HudTheme.Hex(0xFF4256);
        static readonly Color RicardoFlareHover = HudTheme.Hex(0xFF949E);
        static readonly Color RicardoEyeUnlocked = HudTheme.Hex(0xEC2234);
        static readonly Color RicardoFlareUnlocked = HudTheme.Hex(0xFF707C);
        static readonly Color RicardoEyeExcluded = new Color(0.13f, 0.06f, 0.11f, 1.00f);
        static readonly Color RicardoFlareExcluded = new Color(0.21f, 0.09f, 0.15f, 1.00f);

        static readonly Color RicardoGlowOrchid = HudTheme.Hex(0xD468FF);
        static readonly Color RicardoGlowYellow = HudTheme.Hex(0xF6B82A);
        static readonly Color RicardoGlowMagenta = HudTheme.Hex(0xEB5CEE);
        static readonly Color RicardoGlowRed = HudTheme.Hex(0xF2283A);
        static readonly Color RicardoRejectFill = new Color(0.92f, 0.22f, 0.26f, 1.00f);

        static EmblemSpace RicardoSpace(float stageW, float stageH)
        {
            float scale = Mathf.Min(stageH * 0.94f, stageW * 0.88f) / RicardoLogoSpan;
            return new EmblemSpace(stageW, stageH, scale, scale, RicardoLogoCenterY, 500f);
        }

        static int HitTestRicardoEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = RicardoSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.03f || p.x > 0.97f || p.y < 0.02f || p.y > 0.97f) return -1;

            // 1. Exact polygon containment in front-to-back visual depth order: Eyes -> Cloak Spikes -> Hair Spikes -> Outer Flames.
            if (PointInPolygon(p, RicardoEyeUnifiedLeft, false)) return RicardoTalents.TheFamily;
            if (PointInPolygon(p, RicardoEyeUnifiedRight, false)) return RicardoTalents.TheMiddle;
            for (int c = 0; c < RicardoCloakPolys.Length; c++)
                if (PointInPolygon(p, RicardoCloakPolys[c], false)) return 8 + c;
            for (int s = 0; s < RicardoSpikePolys.Length; s++)
                if (PointInPolygon(p, RicardoSpikePolys[s], false)) return 4 + s;
            for (int f = 0; f < RicardoFlamePolys.Length; f++)
                if (PointInPolygon(p, RicardoFlamePolys[f], false)) return f;

            // 2. Subtle outer edge forgiveness for sharp spike points, flame tips, and eye glare needles.
            if (PointInPolygonOrNear(p, RicardoEyeUnifiedLeft, false, 0.008f)) return RicardoTalents.TheFamily;
            if (PointInPolygonOrNear(p, RicardoEyeUnifiedRight, false, 0.008f)) return RicardoTalents.TheMiddle;
            for (int c = 0; c < RicardoCloakPolys.Length; c++)
                if (PointInPolygonOrNear(p, RicardoCloakPolys[c], false, 0.008f)) return 8 + c;
            for (int s = 0; s < RicardoSpikePolys.Length; s++)
                if (PointInPolygonOrNear(p, RicardoSpikePolys[s], false, 0.008f)) return 4 + s;
            for (int f = 0; f < RicardoFlamePolys.Length; f++)
                if (PointInPolygonOrNear(p, RicardoFlamePolys[f], false, 0.008f)) return f;

            // 3. Nearest diamond marker fallback.
            return HitTestNearestAnchor(p, TalentCatalog.RicardoTree, 0.022f);
        }

        static void DrawRicardoEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = RicardoSpace(rect.width, rect.height);
            float scale = space.ScaleNorm;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.Ricardo, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Unified electric-violet aura behind the entire fiery silhouette.
            DrawEmblemPolygonGlow(p, space, RicardoWispLowerLeft, false, 0.95f, RicardoAuraViolet);
            DrawEmblemPolygonGlow(p, space, RicardoWispUpperRight, false, 0.85f, RicardoAuraViolet);
            for (int f = 0; f < RicardoFlamePolys.Length; f++)
                DrawEmblemPolygonGlow(p, space, RicardoFlamePolys[f], false, 1.20f, RicardoAuraViolet);
            DrawEmblemPolygonGlow(p, space, RicardoHairCrownUnified, false, 1.20f, RicardoAuraViolet);
            DrawEmblemPolygonGlow(p, space, RicardoHeadFace, false, 1.20f, RicardoAuraViolet);
            for (int c = 0; c < RicardoCloakPolys.Length; c++)
                DrawEmblemPolygonGlow(p, space, RicardoCloakPolys[c], false, 1.20f, RicardoAuraViolet);

            // 2. Ambient decorative flame wisps + 4 interactive outer flames (White 0..3; base pass then focus pass).
            FillEmblemPolygon(p, space, RicardoWispLowerLeft, false, RicardoFlameIdle);
            StrokeEmblemPolygon(p, space, RicardoWispLowerLeft, false, RicardoRimViolet, 1.9f * scale);
            FillEmblemPolygon(p, space, RicardoWispUpperRight, false, RicardoFlameIdle);
            StrokeEmblemPolygon(p, space, RicardoWispUpperRight, false, RicardoRimViolet, 1.7f * scale);

            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int f = 0; f < RicardoFlamePolys.Length; f++)
                {
                    var s = states[f];
                    if ((s.Hovered || s.Rejected) != focusPass) continue;
                    DrawRicardoFlame(p, space, f, scale, s);
                }
            }

            // 3. Back collar tufts peeking behind the foreground cloak blades.
            FillEmblemPolygon(p, space, RicardoBackCollarLeft, false, RicardoBackCollarFill);
            StrokeEmblemPolygon(p, space, RicardoBackCollarLeft, false, RicardoRimViolet, 1.7f * scale);
            FillEmblemPolygon(p, space, RicardoBackCollarRight, false, RicardoBackCollarFill);
            StrokeEmblemPolygon(p, space, RicardoBackCollarRight, false, RicardoRimViolet, 1.7f * scale);

            // 4. Seamless obsidian pompadour dome + face/jawline with fading 45-deg halftone dots.
            FillEmblemPolygon(p, space, RicardoHeadFace, false, RicardoObsidian);
            DrawRicardoHalftoneDots(p, space, RicardoHeadHalftone, RicardoHairDotIdle);
            StrokeEmblemPath(p, space, RicardoLeftTempleRim, false, RicardoRimVioletBright, 2.1f * scale);

            // 5. Seamless spiky hair crown + 4 interactive top hair spikes (White 4..7; base pass then focus pass).
            FillEmblemPolygon(p, space, RicardoHairCrownUnified, false, RicardoObsidian);
            DrawRicardoHalftoneDots(p, space, RicardoCrownHalftone, RicardoHairDotIdle);
            StrokeEmblemPath(p, space, RicardoHairOuterRim, false, RicardoRimVioletBright, 2.1f * scale);

            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int k = 0; k < RicardoSpikePolys.Length; k++)
                {
                    var s = states[4 + k];
                    if ((s.Hovered || s.Rejected) != focusPass) continue;
                    DrawRicardoHairSpikeOverlay(p, space, k, scale, s);
                }
            }
            StrokeEmblemPath(p, space, RicardoForeheadArc, false, RicardoRimVioletBright, 2.4f * scale);

            // 6. 4 Interactive lower cloak collar spikes (Yellow 8..11; base pass then focus pass) + crisp jawline contour.
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int c = 0; c < RicardoCloakPolys.Length; c++)
                {
                    var s = states[8 + c];
                    if ((s.Hovered || s.Rejected) != focusPass) continue;
                    DrawRicardoCloakSpike(p, space, c, scale, s);
                }
            }
            StrokeEmblemPath(p, space, RicardoJawlineRim, false, RicardoRimVioletBright, 2.5f * scale);

            // 7. Twin glowing eyes + sweeping energy glare flares (Red 12 Left The Family, Red 13 Right The Middle).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                if ((states[12].Hovered || states[12].Rejected) == focusPass)
                    DrawRicardoEye(p, space, RicardoEyeUnifiedLeft, RicardoEyeCoreLeft, scale, states[12]);
                if ((states[13].Hovered || states[13].Rejected) == focusPass)
                    DrawRicardoEye(p, space, RicardoEyeUnifiedRight, RicardoEyeCoreRight, scale, states[13]);
            }

            // 8. Post-factum conduits & concentric diamond gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Ricardo, RicardoConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.Ricardo, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.88f);
            }
        }

        static void DrawRicardoFlame(Painter2D p, in EmblemSpace space, int f, float scale, EmblemPartState s)
        {
            var poly = RicardoFlamePolys[f];
            if (s.Rejected || s.Unlocked || s.Hovered)
            {
                Color glow = s.Rejected ? RicardoGlowRed : RicardoGlowOrchid;
                float boost = s.Rejected ? 1.85f : s.Hovered ? 1.80f : 1.60f;
                DrawEmblemPolygonGlow(p, space, poly, false, boost, glow);
            }

            Color fill = s.Rejected ? RicardoRejectFill
                : s.Hovered ? RicardoFlameHover
                : s.Unlocked ? RicardoFlameUnlocked
                : s.Available ? RicardoFlameAvail
                : RicardoFlameIdle;
            Color dotCol = s.Rejected ? new Color(0.55f, 0.08f, 0.12f, 0.45f)
                : (s.Unlocked || s.Hovered) ? RicardoFlameDotLit
                : RicardoFlameDotIdle;
            Color rim = s.Rejected ? new Color(1.00f, 0.62f, 0.60f, 1.00f)
                : s.Hovered ? Color.white
                : s.Unlocked ? RicardoFlameRimLit
                : s.Available ? new Color(0.84f, 0.72f, 1.00f, 0.94f)
                : RicardoRimViolet;

            FillEmblemPolygon(p, space, poly, false, fill);
            DrawRicardoHalftoneDots(p, space, RicardoFlameHalftones[f], dotCol);
            float rw = (s.Hovered || s.Rejected ? 2.65f : s.Unlocked ? 2.35f : 1.90f) * scale;
            StrokeEmblemPolygon(p, space, poly, false, rim, rw);
        }

        static void DrawRicardoHairSpikeOverlay(Painter2D p, in EmblemSpace space, int k, float scale, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered && !s.Available) return;
            var poly = RicardoSpikePolys[k];

            if (!s.Rejected && !s.Unlocked && !s.Hovered)
            {
                // Subtle available lift while preserving the iconic dark spiky pompadour silhouette.
                FillEmblemPolygon(p, space, poly, false, RicardoSpikeAvail);
                DrawRicardoHalftoneDots(p, space, RicardoSpikeHalftones[k], RicardoHairDotAvail);
                StrokeEmblemPolygon(p, space, poly, false, new Color(0.76f, 0.66f, 1.00f, 0.85f), 1.85f * scale);
                return;
            }

            Color glow = s.Rejected ? RicardoGlowRed : RicardoGlowOrchid;
            float boost = s.Rejected ? 1.80f : s.Hovered ? 1.75f : 1.50f;
            DrawEmblemPolygonGlow(p, space, poly, false, boost, glow);

            // Deep obsidian-violet ink separation keeps electrified amethyst hair spikes sharp over roaring flames.
            StrokeEmblemPolygon(p, space, poly, false, RicardoSpikeSepInk, 3.8f * scale);

            Color fill = s.Rejected ? RicardoRejectFill
                : s.Hovered ? RicardoSpikeHover
                : RicardoSpikeUnlocked;
            Color dotCol = s.Rejected ? new Color(0.55f, 0.08f, 0.12f, 0.45f)
                : s.Hovered ? RicardoHairDotHover
                : RicardoHairDotUnlocked;
            Color rim = s.Rejected ? new Color(1.00f, 0.62f, 0.60f, 1.00f)
                : s.Hovered ? Color.white
                : RicardoSpikeRimLit;

            FillEmblemPolygon(p, space, poly, false, fill);
            DrawRicardoHalftoneDots(p, space, RicardoSpikeHalftones[k], dotCol);
            float rw = (s.Hovered || s.Rejected ? 2.55f : 2.20f) * scale;
            StrokeEmblemPolygon(p, space, poly, false, rim, rw);
        }

        static void DrawRicardoCloakSpike(Painter2D p, in EmblemSpace space, int c, float scale, EmblemPartState s)
        {
            var poly = RicardoCloakPolys[c];
            if (s.Rejected || s.Unlocked || s.Hovered)
            {
                Color glow = s.Rejected ? RicardoGlowRed : RicardoGlowYellow;
                float boost = s.Rejected ? 1.85f : s.Hovered ? 1.90f : 1.75f;
                DrawEmblemPolygonGlow(p, space, poly, false, boost, glow);
                StrokeEmblemPolygon(p, space, poly, false, RicardoCloakSepInk, 3.8f * scale);
            }

            Color fill = s.Rejected ? RicardoRejectFill
                : s.Hovered ? RicardoCloakHover
                : s.Unlocked ? RicardoCloakUnlocked
                : s.Available ? RicardoCloakAvail
                : RicardoObsidian;
            Color rim = s.Rejected ? new Color(1.00f, 0.62f, 0.60f, 1.00f)
                : s.Hovered ? new Color(1.00f, 0.94f, 0.70f, 1.00f)
                : s.Unlocked ? new Color(0.99f, 0.81f, 0.34f, 1.00f)
                : s.Available ? RicardoCloakAvailRim
                : RicardoRimViolet;

            FillEmblemPolygon(p, space, poly, false, fill);
            if (!s.Rejected && (s.Unlocked || s.Hovered))
                FillEmblemPolygon(p, space, RicardoCloakInlays[c], false, s.Hovered ? RicardoCloakHoverInlay : RicardoCloakUnlockedInlay);
            float rw = (s.Hovered || s.Rejected ? 2.80f : s.Unlocked ? 2.60f : 2.10f) * scale;
            StrokeEmblemPolygon(p, space, poly, false, rim, rw);
        }

        static void DrawRicardoEye(Painter2D p, in EmblemSpace space, Vector2[] unifiedPoly, Vector2[] corePoly, float scale, EmblemPartState s)
        {
            if (!s.Excluded || s.Hovered || s.Rejected)
            {
                Color glow = s.Rejected ? RicardoGlowRed
                    : (s.Unlocked || s.Hovered) ? RicardoGlowRed
                    : s.Available ? new Color(0.95f, 0.30f, 0.56f, 1.00f)
                    : RicardoGlowMagenta;
                float boost = s.Rejected ? 1.90f
                    : s.Excluded ? 0.35f
                    : s.Hovered ? 1.85f
                    : s.Unlocked ? 1.65f
                    : s.Available ? 1.20f
                    : 0.95f;
                DrawEmblemPolygonGlow(p, space, unifiedPoly, false, boost, glow);
            }

            Color flareFill, coreFill;
            if (s.Rejected)
            {
                flareFill = new Color(1.00f, 0.54f, 0.56f, 1.00f);
                coreFill = RicardoRejectFill;
            }
            else if (s.Excluded)
            {
                flareFill = s.Hovered ? new Color(0.32f, 0.14f, 0.22f, 1.00f) : RicardoFlareExcluded;
                coreFill = s.Hovered ? new Color(0.22f, 0.10f, 0.16f, 1.00f) : RicardoEyeExcluded;
            }
            else if (s.Hovered)
            {
                flareFill = RicardoFlareHover;
                coreFill = RicardoEyeHover;
            }
            else if (s.Unlocked)
            {
                flareFill = RicardoFlareUnlocked;
                coreFill = RicardoEyeUnlocked;
            }
            else if (s.Available)
            {
                flareFill = RicardoFlareAvail;
                coreFill = RicardoEyeAvail;
            }
            else
            {
                flareFill = RicardoFlareIdle;
                coreFill = RicardoEyeIdle;
            }

            FillEmblemPolygon(p, space, unifiedPoly, false, flareFill);
            FillEmblemPolygon(p, space, corePoly, false, coreFill);

            if (s.Rejected || s.Unlocked || s.Hovered || s.Excluded)
            {
                Color rim = s.Rejected ? new Color(1.00f, 0.72f, 0.70f, 1.00f)
                    : s.Excluded ? (s.Hovered ? new Color(0.68f, 0.36f, 0.42f, 0.80f) : new Color(0.44f, 0.20f, 0.25f, 0.62f))
                    : s.Hovered ? new Color(1.00f, 0.92f, 0.90f, 1.00f)
                    : new Color(1.00f, 0.78f, 0.80f, 0.96f);
                float rw = (s.Hovered || s.Rejected ? 2.15f : s.Unlocked ? 1.65f : 1.40f) * scale;
                StrokeEmblemPolygon(p, space, unifiedPoly, false, rim, rw);
            }
        }

        static void DrawRicardoHalftoneDots(Painter2D p, in EmblemSpace space, RicardoDot[] dots, Color color)
        {
            if (dots == null || dots.Length == 0) return;
            float s = space.ScaleY;
            for (int i = 0; i < dots.Length; i++)
            {
                float r = dots[i].Radius * s;
                if (r < 0.75f) continue;
                FillDiamond(p, space.Map(dots[i].Pos), r, color);
            }
        }

        // --- Static geometry & halftone builders ---

        static Vector2[] ShrinkRicardoPoly(Vector2[] poly, Vector2 center, float sx, float sy)
        {
            var res = new Vector2[poly.Length];
            for (int i = 0; i < poly.Length; i++)
                res[i] = new Vector2(center.x + (poly[i].x - center.x) * sx, center.y + (poly[i].y - center.y) * sy);
            return res;
        }

        static Vector2[] SmoothClosedRicardo(Vector2[] ctrl, int sub)
        {
            int n = ctrl.Length;
            var res = new List<Vector2>(n * sub);
            for (int i = 0; i < n; i++)
            {
                var p0 = ctrl[(i - 1 + n) % n];
                var p1 = ctrl[i];
                var p2 = ctrl[(i + 1) % n];
                var p3 = ctrl[(i + 2) % n];
                if (p1 == p2) continue;
                for (int s = 0; s < sub; s++)
                {
                    float t = s / (float)sub;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    float x = 0.5f * ((2f * p1.x) + (-p0.x + p2.x) * t + (2f * p0.x - 5f * p1.x + 4f * p2.x - p3.x) * t2 + (-p0.x + 3f * p1.x - 3f * p2.x + p3.x) * t3);
                    float y = 0.5f * ((2f * p1.y) + (-p0.y + p2.y) * t + (2f * p0.y - 5f * p1.y + 4f * p2.y - p3.y) * t2 + (-p0.y + 3f * p1.y - 3f * p2.y + p3.y) * t3);
                    res.Add(new Vector2(x, y));
                }
            }
            return res.ToArray();
        }

        static RicardoDot[] BuildRicardoHalftone(Vector2[] poly, float step, float rMin, float rMax, float yFadeStart, float yFadeEnd)
        {
            var dots = new List<RicardoDot>(96);
            const float invSqrt2 = 0.70710678f;
            float span = Mathf.Max(1e-4f, yFadeEnd - yFadeStart);
            for (int u = -24; u <= 48; u++)
            {
                for (int v = -24; v <= 48; v++)
                {
                    float x = 0.5f + (u - v) * step * invSqrt2;
                    float y = 0.5f + (u + v) * step * invSqrt2;
                    if (x < 0.05f || x > 0.94f || y < 0.04f || y > yFadeEnd) continue;
                    float t = y <= yFadeStart ? 1f : 1f - (y - yFadeStart) / span;
                    float r = rMin + (rMax - rMin) * Mathf.Clamp01(t);
                    if (r < 0.0018f) continue;
                    var pt = new Vector2(x, y);
                    if (PointInPolygon(pt, poly, false))
                        dots.Add(new RicardoDot(pt, r));
                }
            }
            return dots.ToArray();
        }

        // --- Russian titles & structured DescriptionBlocks tooltips for all 14 Ricardo talents ---

        static bool TryGetRicardoTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                RicardoTalents.ThickSkin => "Толстая кожа",
                RicardoTalents.HeavyKnuckles => "Тяжёлые костяшки",
                RicardoTalents.StreetStride => "Уличная поступь",
                RicardoTalents.JaggedStrikes => "Рваные удары",
                RicardoTalents.IronGuard => "Железная стойка",
                RicardoTalents.RelentlessBrawler => "Неутомимый боец",
                RicardoTalents.LongGrudge => "Долгая обида",
                RicardoTalents.CrushingImpact => "Сокрушительный вбив",
                RicardoTalents.Vengeance => "Vengeance",
                RicardoTalents.DontResist => "Don't Resist and Accept Your Punishments",
                RicardoTalents.BrushItOff => "Brush it Off",
                RicardoTalents.StrictRules => "Strict Rules",
                RicardoTalents.TheFamily => "The Family",
                RicardoTalents.TheMiddle => "The Middle",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetRicardoDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                RicardoTalents.ThickSkin => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает максимальный запас здоровья Рикардо.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.ThickSkinHpBonus, "0")}")} {DescriptionBlocks.Muted($"(2100 → {2100 + RicardoTalents.ThickSkinHpBonus:0})")}")
                    .ToString(),
                RicardoTalents.HeavyKnuckles => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает Силу Рикардо, увеличивая урон базовых атак, всех способностей и Кровотечения.")
                    .Stat("Сила", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RicardoTalents.HeavyKnucklesStrBonus, "0")}")} {DescriptionBlocks.Muted("(72 → 82)")}")
                    .ToString(),
                RicardoTalents.StreetStride => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает скорость передвижения Рикардо.")
                    .Stat("Скорость", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.StreetStrideMsBonus, "0")}")} {DescriptionBlocks.Muted($"(320 → {320 + RicardoTalents.StreetStrideMsBonus:0})")}")
                    .ToString(),
                RicardoTalents.JaggedStrikes => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ricardo_bleed", "Кровотечение")
                    .Summary("Усиливает все способности Рикардо, накладывающие Кровотечение: каждое наложение добавляет дополнительный заряд.")
                    .Stat("Доп. Кровотечение", $"{DescriptionBlocks.Accent($"+{RicardoTalents.JaggedStrikesExtraBleed}")} {DescriptionBlocks.Muted("заряд за каждое срабатывание (до макс. 10)")}")
                    .ToString(),
                RicardoTalents.IronGuard => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/ricardo_g", "Стойка Среднего")
                    .Summary("Увеличивает прочность барьера, получаемого при срабатывании «Стойки Среднего» (F), и его минимальное значение.")
                    .Stat("Барьер F", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.IronGuardBarrierMissingHpPctBonus, "0")}%")} недостающего здоровья {DescriptionBlocks.Muted("(18% → 26%)")}")
                    .Stat("Мин. барьер F", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.IronGuardBarrierMinBonus, "0")}")} {DescriptionBlocks.Muted("(140 → 220)")}")
                    .ToString(),
                RicardoTalents.RelentlessBrawler => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/ricardo_q", "Уличная серия")
                    .AbilityIcon("W", "Hud/ricardo_w", "Брутальный натиск")
                    .Summary("Каждый удар Q и W, включая финальный пинок, наносит дополнительный урон от Силы.")
                    .Stat("Урон Q и W", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.RelentlessBrawlerStrMult, "0.##")} × СИЛ")} {DescriptionBlocks.Muted("к каждому удару")}")
                    .ToString(),
                RicardoTalents.LongGrudge => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ricardo_vendetta", "Книга мести")
                    .Summary("Продлевает действие Метки мести на врагах и время удержания максимума зарядов Мести (10) без получения урона.")
                    .Stat("Метка мести", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(RicardoTalents.LongGrudgeMarkDurationBonus, "0")}")} {DescriptionBlocks.Muted("(25 → 33\u00A0с)")}")
                    .Stat("Удержание 10 зарядов", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(RicardoTalents.LongGrudgeDecayDurationBonus, "0")}")} {DescriptionBlocks.Muted("(10 → 13\u00A0с)")}")
                    .ToString(),
                RicardoTalents.CrushingImpact => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/ricardo_q", "Уличная серия")
                    .AbilityIcon("E", "Hud/ricardo_e", "Watch Your Back")
                    .AbilityIcon("G", "Hud/ricardo_t2", "Комбо")
                    .Summary("Усиливает урон и длительность оглушения при вбивании врага в стену финальным пинком Q, усиленным вторым ударом E и броском Комбо (G).")
                    .Stat("Урон от удара о стену", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.CrushingImpactWallDamagePct, "0")}%")} {DescriptionBlocks.Muted("к дополнительному урону вбивания")}")
                    .Stat("Оглушение о стену", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(RicardoTalents.CrushingImpactWallStunBonus, "0.##")}")} {DescriptionBlocks.Muted("(Q: 0.75 → 1.0\u00A0с · E/G: 0.85 → 1.1\u00A0с)")}")
                    .ToString(),
                RicardoTalents.Vengeance => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ricardo_vendetta", "Книга мести")
                    .Summary("Превращает вражеский контроль в топливо для расправы и резко усиливает удары по целям с Меткой мести.")
                    .TalentPoints("yellow", "VENGEANCE · КНИГА ОБИД", "Hud/ricardo_vendetta",
                        $"Если вражеский герой оглушает Рикардо или прерывает подготовку его способности, обидчик сразу получает {DescriptionBlocks.Ctrl("Метку мести")}, а Рикардо — {DescriptionBlocks.Guard($"+{RicardoTalents.VengeanceTriggerStacks}")} заряда Мести {DescriptionBlocks.Muted($"(не чаще раза в {DescriptionBlocks.Sec(RicardoTalents.VengeanceTriggerCooldown, "0")} на каждого врага)")}.",
                        $"Способности Рикардо наносят дополнительно {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RicardoTalents.VengeanceMarkedDamagePct, "0")}%")} урона по целям с Меткой мести {DescriptionBlocks.Muted("(10% → 30%)")}.",
                        $"Накладываемое Кровотечение по отмеченной цели удваивается ({DescriptionBlocks.Accent($"×{RicardoTalents.VengeanceMarkedBleedMultiplier}")} зарядов).")
                    .ToString(),
                RicardoTalents.DontResist => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/ricardo_q", "Уличная серия")
                    .Summary("Расширяет цепочку повторных ударов «Уличной серии» (Q) на всех порогах зарядов Мести, позволяя дольше избивать цель перед финальным пинком.")
                    .TalentPoints("yellow", "DON'T RESIST (Q)", "Hud/ricardo_q",
                        $"При 0–4 зарядах Мести: {DescriptionBlocks.Val($"{RicardoTalents.DontResistBaseHits} удара")} {DescriptionBlocks.Muted("(вместо 2)")}.",
                        $"При 5–9 зарядах Мести: {DescriptionBlocks.Val($"{RicardoTalents.DontResistMidHits} удара")} {DescriptionBlocks.Muted("(вместо 3)")}.",
                        $"При 10 зарядах Мести: {DescriptionBlocks.Accent($"{RicardoTalents.DontResistMaxHits} ударов")} {DescriptionBlocks.Muted("(вместо 3)")}; завершающий удар по-прежнему отбрасывает цель с уроном о стену.")
                    .ToString(),
                RicardoTalents.BrushItOff => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/ricardo_e", "Watch Your Back")
                    .Summary("Даёт постоянное восстановление здоровья и открывает свободный рывок способностью E сквозь препятствия.")
                    .TalentPoints("yellow", "BRUSH IT OFF", "Hud/ricardo_e",
                        $"Постоянно восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RicardoTalents.BrushItOffRegenPctPerSec, "0.##")}%")} макс. здоровья в секунду.",
                        $"Способность {DescriptionBlocks.Val("E")} можно применять в точку на земле: быстрый рывок на {DescriptionBlocks.Val("560")} сквозь стены и препятствия с сокращённой перезарядкой {DescriptionBlocks.Guard(DescriptionBlocks.Sec(RicardoTalents.BrushItOffPointDashCooldown, "0"))} {DescriptionBlocks.Muted("(вместо 14\u00A0с; направленное в цель применение работает как обычно)")}.",
                        $"Если рывок в точку проходит через врага, Рикардо сразу применяет обычную {DescriptionBlocks.Val("E")} в первого задетого врага, а способность уходит на обычную перезарядку.")
                    .ToString(),
                RicardoTalents.StrictRules => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ricardo_strict_face", "Правило Среднего")
                    .Summary($"В начале каждого раунда (во время закупа и первые {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRulePickWindow, "0"))}) позволяет установить один из {DescriptionBlocks.Val($"{RicardoTalents.RuleCount} запретов")} Кодекса Среднего и тайно выбрать момент его активации. Пока Рикардо мёртв, правило можно заранее назначить на следующий раунд.")
                    .TalentPoints("yellow", "STRICT RULES · ЗАКОН СРЕДНЕГО", "Hud/ricardo_strict_face",
                        $"Выбор из {DescriptionBlocks.Val($"{RicardoTalents.RuleCount} правил")} (запрет Мастера и Печатей, Комбо G, Пива, простоя дольше {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRuleStillThreshold, "0.#"))}, всех вариантов свиней, нанесения Рикардо более {DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.StrictRuleDamageThreshold, "0"))} урона или применения способностей контратаки и защитных/контр-предметов) и времени активации {DescriptionBlocks.Val($"{RicardoTalents.StrictRuleMinActivationSeconds}–{RicardoTalents.StrictRuleMaxActivationSeconds}\u00A0с")} от начала раунда (не раньше чем через {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRuleMinActivationSeconds, "0"))} после выбора).",
                        $"Правило видят все игроки, но таймер до включения видят только Рикардо и его команда; активное правило действует {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRuleActiveDuration, "0"))}. Нарушителей может быть сколько угодно, но каждое нарушение сокращает оставшуюся длительность правила на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.StrictRuleViolationDurationPenalty, "0"))}.",
                        $"Нарушение врагом: мгновенное оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.StrictRuleEnemyStunDuration, "0.#"))}, неснимаемая {DescriptionBlocks.Ctrl("Метка мести")}, раскрытие сквозь туман войны, {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RicardoTalents.StrictRulePenaltyAllStats, "0")} ко всем характеристикам")} и {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(RicardoTalents.StrictRulePenaltyMr * 100f)}% маг. сопротивления")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRulePenaltyDuration, "0"))}; Рикардо может мгновенно переноситься к нарушителю через {DescriptionBlocks.Val("A")} на расстоянии до {DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.StrictRuleBlinkRange, "0"))} с перезарядкой {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRuleBlinkCooldown, "0"))} на цель (индикатор отображается рядом с полосой здоровья цели).",
                        $"Нарушение союзником: раскрытие, {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RicardoTalents.StrictRulePenaltyAllStats, "0")} характеристик")} и {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(RicardoTalents.StrictRulePenaltyMr * 100f)}% маг. сопротивления")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.StrictRulePenaltyDuration, "0"))} (без оглушения). Нарушение самим Рикардо: сброс зарядов Мести до 0, {DescriptionBlocks.Ctrl($"оглушение {DescriptionBlocks.Sec(RicardoTalents.StrictRuleSelfStunDuration, "0")}")} и то же ослабление характеристик.")
                    .ToString(),
                RicardoTalents.TheFamily => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ricardo_family", "БРАТАААН!")
                    .AbilityIcon("F", "Hud/ricardo_g", "Стойка Среднего")
                    .Summary("Превращает Рикардо в несокрушимого старшего брата команды: заменяет D на активную защиту союзника «БРАТАААН!» и связывает команду общим долгом возмездия.")
                    .TalentPoints("red", "D · БРАТАААН! (АКТИВНО)", "Hud/ricardo_family",
                        $"Охраняет союзного героя {DescriptionBlocks.Guard(DescriptionBlocks.Sec(RicardoTalents.TheFamilyGuardDuration, "0.#"))}. Дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.TheFamilyGuardRange, "0"))} · перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.TheFamilyGuardCooldown, "0"))}.",
                        $"При первом вражеском уроне по охраняемому союзнику Рикардо мгновенно телепортируется к нему, отталкивает союзника в безопасную сторону ({DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.TheFamilyPushDistance, "0"))}) и принимает весь удар на себя.",
                        $"Если в момент перехвата у Рикардо {DescriptionBlocks.Accent("10 зарядов Мести")} и полученный урон {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(RicardoF.DefaultCounterMinDamage, "0")}")}, сразу срабатывает бесплатная контратака {DescriptionBlocks.Val("Стойки Среднего (F)")}.")
                    .TalentPoints("red", "СЕМЕЙНЫЙ ДОЛГ (ПАССИВНО)", "Hud/ricardo_vendetta",
                        $"Радиус пассивной ауры D увеличен до {DescriptionBlocks.Val(DescriptionBlocks.Num(RicardoTalents.TheFamilyAuraRadius, "0"))} {DescriptionBlocks.Muted("(вместо 600)")}.",
                        $"Урон по союзным героям в радиусе D даёт Рикардо {DescriptionBlocks.Accent($"×{RicardoTalents.TheFamilyAllyStackMultiplier}")} зарядов Мести.",
                        $"Рикардо автоматически перенаправляет на себя {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RicardoTalents.TheFamilyPassiveRedirectPct, "0")}%")} урона, получаемого союзниками в радиусе D.",
                        $"Пока все живые союзные герои находятся в радиусе D, Рикардо получает {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RicardoTalents.TheFamilyAllAlliesStrBonus, "0")} Силы")}.")
                    .Note("Нельзя выбрать, если Рикардо — единственный герой в своей команде.")
                    .ToString(),
                RicardoTalents.TheMiddle => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/ricardo_tattoo", "Tatoos Overload")
                    .Summary("Раскрывает всю мощь татуировок Среднего: заменяет D на активную перегрузку «Tatoos Overload» и усиливает накопление Меток мести.")
                    .TalentPoints("red", "D · TATOOS OVERLOAD (АКТИВНО)", "Hud/ricardo_tattoo",
                        $"Сразу даёт {DescriptionBlocks.Accent("10 зарядов Мести")}. Перезарядка D — {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.TheMiddleOverloadCooldown, "0"))}.",
                        $"На {DescriptionBlocks.Val(DescriptionBlocks.Sec(RicardoTalents.TheMiddleOverloadDuration, "0"))} останавливает спад зарядов и даёт Рикардо {DescriptionBlocks.Guard($"+{Mathf.RoundToInt(RicardoTalents.TheMiddleOverloadMrBonus * 100f)}% магического сопротивления")}. Скорость перезарядки предметов и способностей героя и Мастера {DescriptionBlocks.Guard($"×{DescriptionBlocks.Num(RicardoTalents.TheMiddleOverloadCdRate, "0.#")}")}.",
                        $"По окончании перегрузки наступает истощение на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RicardoTalents.TheMiddleCrashDuration, "0"))}: {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RicardoTalents.TheMiddleCrashAllStats, "0")} ко всем характеристикам")}, {DescriptionBlocks.Ctrl($"{Mathf.RoundToInt(RicardoTalents.TheMiddleCrashMr * 100f)}% маг. сопротивления")} и {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RicardoTalents.TheMiddleCrashMs, "0")} скорости")}.")
                    .TalentPoints("red", "ДОЛГИ СРЕДНЕГО (ПАССИВНО)", "Hud/ricardo_vendetta",
                        $"Метки мести на врагах могут складываться до {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} зарядов")} (вместо 1).",
                        $"В начале следующего раунда вражеский герой, нанёсший Рикардо больше всего урона в прошлом раунде, сразу получает {DescriptionBlocks.Accent($"{RicardoTalents.TheMiddleMaxMarks} бессрочные Метки мести")} (держатся до расходования).")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
