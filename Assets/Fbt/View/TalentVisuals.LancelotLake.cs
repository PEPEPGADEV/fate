using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Lancelot's talent emblem, the user's own picture: the Berserker kneels on a black lake, the water shows the knight he was.
    /// Head and chest are the red of each of them, shoulders the yellows, arms and legs the whites. The sword belongs to both.
    /// </summary>
    public static partial class TalentVisual
    {
        static readonly RasterEmblemCompositor LakeCompositor = new RasterEmblemCompositor(
            Loadouts.Lancelot,
            "Hud/lancelot_lake_emblem",
            "Hud/lancelot_lake_parts",
            "LancelotLakeEmblemComposite",
            aspect: 1f,
            centerY: 0.5f,
            LakeAuraColor,
            ApplyLakeGrading);

        readonly struct LakePart
        {
            public readonly int Talent;
            public readonly Vector2[] Shape;

            public LakePart(int talent, params float[] xy)
            {
                Talent = talent;
                Shape = new Vector2[xy.Length / 2];
                for (int i = 0; i < Shape.Length; i++) Shape[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            }
        }

        // The same outlines the part map is cut with; a later one lies over an earlier one.
        static readonly LakePart[] LakeParts =
        {
            new LakePart(LancelotTalents.BlackPlate,
                0.436f, 0.328f, 0.419f, 0.344f, 0.400f, 0.363f, 0.384f, 0.392f, 0.367f, 0.421f, 0.354f, 0.467f,
                0.353f, 0.490f, 0.365f, 0.515f, 0.407f, 0.515f, 0.423f, 0.504f, 0.436f, 0.485f, 0.448f, 0.452f,
                0.465f, 0.421f, 0.465f, 0.386f, 0.461f, 0.362f, 0.448f, 0.366f, 0.439f, 0.355f),
            new LakePart(LancelotTalents.BlackerThanBlack,
                0.563f, 0.328f, 0.580f, 0.344f, 0.599f, 0.363f, 0.615f, 0.392f, 0.632f, 0.421f, 0.645f, 0.467f,
                0.646f, 0.490f, 0.634f, 0.515f, 0.592f, 0.515f, 0.576f, 0.504f, 0.563f, 0.485f, 0.551f, 0.452f,
                0.534f, 0.421f, 0.534f, 0.386f, 0.538f, 0.362f, 0.551f, 0.366f, 0.560f, 0.355f),
            new LakePart(LancelotTalents.Unchained,
                0.360f, 0.161f, 0.403f, 0.152f, 0.422f, 0.148f, 0.428f, 0.134f, 0.442f, 0.156f, 0.444f, 0.187f,
                0.449f, 0.212f, 0.434f, 0.235f, 0.420f, 0.228f, 0.407f, 0.239f, 0.400f, 0.253f, 0.393f, 0.272f,
                0.382f, 0.271f, 0.365f, 0.277f, 0.362f, 0.268f, 0.367f, 0.245f, 0.357f, 0.225f, 0.347f, 0.219f,
                0.367f, 0.202f, 0.367f, 0.179f),
            new LakePart(LancelotTalents.HurlPrey,
                0.639f, 0.161f, 0.596f, 0.152f, 0.577f, 0.148f, 0.571f, 0.134f, 0.557f, 0.156f, 0.555f, 0.187f,
                0.550f, 0.212f, 0.565f, 0.235f, 0.579f, 0.228f, 0.592f, 0.239f, 0.599f, 0.253f, 0.606f, 0.272f,
                0.617f, 0.271f, 0.634f, 0.277f, 0.637f, 0.268f, 0.632f, 0.245f, 0.642f, 0.225f, 0.652f, 0.219f,
                0.632f, 0.202f, 0.632f, 0.179f),
            new LakePart(LancelotTalents.BlackBeast,
                0.500f, 0.063f, 0.477f, 0.073f, 0.463f, 0.096f, 0.456f, 0.110f, 0.458f, 0.137f, 0.465f, 0.154f,
                0.452f, 0.156f, 0.448f, 0.179f, 0.451f, 0.208f, 0.447f, 0.228f, 0.444f, 0.253f, 0.465f, 0.262f,
                0.485f, 0.253f, 0.500f, 0.251f, 0.514f, 0.253f, 0.534f, 0.262f, 0.555f, 0.253f, 0.552f, 0.228f,
                0.548f, 0.208f, 0.551f, 0.179f, 0.547f, 0.156f, 0.534f, 0.154f, 0.541f, 0.137f, 0.543f, 0.110f,
                0.536f, 0.096f, 0.522f, 0.073f),
            new LakePart(LancelotTalents.BeastGrip,
                0.347f, 0.278f, 0.365f, 0.278f, 0.384f, 0.271f, 0.425f, 0.276f, 0.465f, 0.262f, 0.463f, 0.282f,
                0.448f, 0.295f, 0.441f, 0.306f, 0.417f, 0.318f, 0.391f, 0.327f, 0.374f, 0.340f, 0.359f, 0.322f,
                0.341f, 0.344f, 0.337f, 0.322f, 0.344f, 0.303f, 0.328f, 0.282f),
            new LakePart(LancelotTalents.LongCables,
                0.659f, 0.278f, 0.635f, 0.280f, 0.614f, 0.282f, 0.589f, 0.295f, 0.554f, 0.299f, 0.546f, 0.297f,
                0.540f, 0.322f, 0.550f, 0.336f, 0.572f, 0.330f, 0.626f, 0.347f, 0.639f, 0.320f, 0.659f, 0.348f,
                0.662f, 0.322f, 0.651f, 0.299f, 0.670f, 0.284f),
            new LakePart(LancelotTalents.LivingVeins,
                0.359f, 0.529f, 0.407f, 0.526f, 0.419f, 0.562f, 0.448f, 0.593f, 0.445f, 0.611f, 0.439f, 0.630f,
                0.456f, 0.662f, 0.441f, 0.676f, 0.441f, 0.683f, 0.461f, 0.693f, 0.442f, 0.699f, 0.417f, 0.699f,
                0.400f, 0.682f, 0.388f, 0.653f, 0.371f, 0.622f, 0.365f, 0.584f, 0.353f, 0.570f),
            new LakePart(LancelotTalents.FullMagazine,
                0.640f, 0.529f, 0.592f, 0.526f, 0.580f, 0.562f, 0.551f, 0.593f, 0.554f, 0.611f, 0.560f, 0.630f,
                0.543f, 0.662f, 0.558f, 0.676f, 0.558f, 0.683f, 0.538f, 0.693f, 0.557f, 0.699f, 0.582f, 0.699f,
                0.599f, 0.682f, 0.611f, 0.653f, 0.628f, 0.622f, 0.634f, 0.584f, 0.646f, 0.570f),
            new LakePart(LancelotTalents.ThiefDebt,
                0.363f, 0.752f, 0.391f, 0.756f, 0.391f, 0.773f, 0.407f, 0.783f, 0.419f, 0.806f, 0.431f, 0.800f,
                0.448f, 0.821f, 0.442f, 0.848f, 0.444f, 0.873f, 0.432f, 0.897f, 0.419f, 0.881f, 0.405f, 0.879f,
                0.365f, 0.864f, 0.367f, 0.839f, 0.367f, 0.823f, 0.357f, 0.812f, 0.371f, 0.808f, 0.365f, 0.777f),
            new LakePart(LancelotTalents.EternalMastery,
                0.636f, 0.752f, 0.608f, 0.756f, 0.608f, 0.773f, 0.592f, 0.783f, 0.580f, 0.806f, 0.568f, 0.800f,
                0.551f, 0.821f, 0.557f, 0.848f, 0.555f, 0.873f, 0.567f, 0.897f, 0.580f, 0.881f, 0.594f, 0.879f,
                0.634f, 0.864f, 0.632f, 0.839f, 0.632f, 0.823f, 0.642f, 0.812f, 0.628f, 0.808f, 0.634f, 0.777f),
            new LakePart(LancelotTalents.KnightThief,
                0.500f, 0.974f, 0.471f, 0.964f, 0.456f, 0.935f, 0.461f, 0.906f, 0.463f, 0.881f, 0.446f, 0.866f,
                0.448f, 0.821f, 0.431f, 0.796f, 0.436f, 0.761f, 0.448f, 0.742f, 0.469f, 0.740f, 0.483f, 0.752f,
                0.500f, 0.782f, 0.516f, 0.752f, 0.530f, 0.740f, 0.551f, 0.742f, 0.563f, 0.761f, 0.568f, 0.796f,
                0.551f, 0.821f, 0.553f, 0.866f, 0.536f, 0.881f, 0.538f, 0.906f, 0.543f, 0.935f, 0.528f, 0.964f),
            new LakePart(LancelotTalents.HeavyHand,
                0.349f, 0.690f, 0.363f, 0.703f, 0.382f, 0.693f, 0.417f, 0.701f, 0.446f, 0.697f, 0.471f, 0.698f,
                0.471f, 0.738f, 0.448f, 0.742f, 0.436f, 0.736f, 0.403f, 0.754f, 0.378f, 0.752f, 0.348f, 0.753f,
                0.357f, 0.730f, 0.347f, 0.707f),
            new LakePart(LancelotTalents.ColdEye,
                0.651f, 0.690f, 0.637f, 0.703f, 0.617f, 0.694f, 0.591f, 0.711f, 0.554f, 0.725f, 0.526f, 0.730f,
                0.536f, 0.763f, 0.554f, 0.771f, 0.562f, 0.757f, 0.604f, 0.754f, 0.649f, 0.754f, 0.643f, 0.730f,
                0.652f, 0.707f),
        };

        const int LakeBerserkerMask = 1 << LancelotTalents.BlackBeast | 1 << LancelotTalents.Unchained | 1 << LancelotTalents.HurlPrey
            | 1 << LancelotTalents.BlackPlate | 1 << LancelotTalents.LongCables | 1 << LancelotTalents.BeastGrip | 1 << LancelotTalents.BlackerThanBlack;

        static readonly Color LakeGold = HudTheme.Hex(0xFFC64A);

        static EmblemSpace LancelotSpace(float stageW, float stageH)
        {
            LakeCompositor.ComputeBounds(stageW, stageH, out float w, out float h, out _, out _, out _);
            return new EmblemSpace(stageW, stageH, w, h, 0.5f, 432f);
        }

        static bool TryBuildLancelotBackdrop(
            Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex, out Texture2D texture, out Rect bounds) =>
            LakeCompositor.TryBuildBackdrop(rect, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);

        // Only the armour is a button: the part map also gives the air around a knight to his red.
        static int HitTestLancelotLake(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = LancelotSpace(rect.width, rect.height).Unmap(localPos);
            for (int pass = 0; pass < 2; pass++)
                for (int i = LakeParts.Length - 1; i >= 0; i--)
                    if (PointInPolygonOrNear(p, LakeParts[i].Shape, false, pass == 0 ? 0f : 0.010f)) return LakeParts[i].Talent;
            return -1;
        }

        static void LakeAuraColor(int part, RasterEmblemPartMode mode, out float r, out float g, out float b, out float strength)
        {
            r = g = b = 1f;
            strength = 0f;
        }

        /// <summary>Weight fades the air around a knight out at the water line; ember marks what glows red on them.</summary>
        static void ApplyLakeGrading(int part, RasterEmblemPartMode mode, float weight, float ember, ref float r, ref float g, ref float b)
        {
            bool red = part >= LancelotTalents.KnightThief, yellow = !red && part >= LancelotTalents.ThiefDebt;
            bool black = (LakeBerserkerMask & (1 << part)) != 0;
            // Black armour needs more light than white armour to look awake.
            float gain, colour = 1f, gold = 0f, flare = 0f;
            switch (mode)
            {
                case RasterEmblemPartMode.Available: gain = red ? 0.85f : black ? 0.95f : 0.58f; colour = 0.85f; gold = 0.35f; break;
                case RasterEmblemPartMode.Hovered: gain = red ? 1.10f : black ? 1.70f : 0.95f; gold = 0.60f; flare = 0.20f; break;
                case RasterEmblemPartMode.Unlocked: gain = red ? 1.20f : black ? 2.10f : 1.08f; colour = 1.10f; gold = 0.80f; flare = 0.35f; break;
                case RasterEmblemPartMode.UnlockedHovered: gain = red ? 1.30f : black ? 2.40f : 1.18f; colour = 1.10f; gold = 0.80f; flare = 0.45f; break;
                case RasterEmblemPartMode.Excluded: gain = 0.26f; colour = 0.15f; break;
                case RasterEmblemPartMode.ExcludedHovered: gain = 0.40f; colour = 0.20f; break;
                default: gain = red ? 0.68f : black ? 0.75f : 0.40f; colour = 0.60f; gold = 0.22f; break;
            }
            float grey = r * 0.30f + g * 0.59f + b * 0.11f;
            float nr = (grey + (r - grey) * colour) * gain, ng = (grey + (g - grey) * colour) * gain, nb = (grey + (b - grey) * colour) * gain;
            if (yellow)
            {
                float light = grey * gain * 1.15f;
                nr = Mathf.Lerp(nr, light * LakeGold.r, gold * (1f - ember));
                ng = Mathf.Lerp(ng, light * LakeGold.g, gold * (1f - ember));
                nb = Mathf.Lerp(nb, light * LakeGold.b, gold * (1f - ember));
            }
            if (mode == RasterEmblemPartMode.Rejected)
            {
                nr = grey * 0.9f + 0.22f;
                ng = grey * 0.22f;
                nb = grey * 0.25f;
            }
            nr += ember * flare;
            ng += ember * flare * 0.28f;
            nb += ember * flare * 0.26f;
            r = Mathf.Lerp(r, nr, weight);
            g = Mathf.Lerp(g, ng, weight);
            b = Mathf.Lerp(b, nb, weight);
        }

        // A learned part lights up in the picture itself, so there are no outlines and no lines over it.
        static void DrawLancelotLakeStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            if (tree == null || tree.Count == 0) return;
            var space = LancelotSpace(rect.width, rect.height);
            DrawEmblemGemMarkers(p, space, Loadouts.Lancelot, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.80f);
        }
    }
}
