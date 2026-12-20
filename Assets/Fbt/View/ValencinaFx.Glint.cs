using Fbt.Core;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// The glint at her hand (Skill 1 L19-28): a star with a thin level line. It is the golden zone itself, seen by everyone:
    /// gold while a press counts, red once it is late. Drawn from the scale every frame, so it never opens early and goes out
    /// with the press. The drum does not matter: a press outside the zone costs the same without rounds.
    /// </summary>
    sealed partial class ValencinaFx
    {
        // Scale seconds for which the red line of a missed zone fades.
        const float GlintLate = 0.16f;
        const float GlintFrom = 2.4f, GlintTo = 4.8f;

        /// <summary>Call every frame before <see cref="Step"/> while the rhythm scale runs.</summary>
        public void Glint(Vector3 hand, in RhythmScaleState scale)
        {
            if (camera == null || scale.Position < scale.ZoneStart - 1e-4f) return;
            bool open = scale.InZone;
            float late = open ? 0f : (scale.Position - scale.ZoneEnd) / GlintLate;
            if (late >= 1f) return;
            float zone = Mathf.Clamp01((scale.Position - scale.ZoneStart) / Mathf.Max(0.01f, scale.ZoneEnd - scale.ZoneStart));

            // In front of her body, or the hat and the coat would hide the hand from the game camera.
            var at = hand + (camera.transform.position - hand).normalized * 1.1f;
            float length = Mathf.Lerp(GlintFrom, GlintTo, Mathf.Sqrt(zone));
            if (!open)
            {
                // Late is red at once, without the star: it must not read as "press".
                Mark(Tile.Dot, length * 1.05f, 0.14f * (1f - 0.6f * late), Hdr(0xFF2A1E, 2.2f), (1f - late) * 0.95f, 0.9f);
                return;
            }
            float pop = 1f + 0.45f * (1f - Mathf.Clamp01(zone / 0.3f)); // the first frames jump out
            Mark(Tile.Dot, 1.9f * pop, 1.9f * pop, Hdr(0xFFB020, 1.6f), 0.50f, 0.15f);
            Mark(Tile.Dot, length, 0.30f, Hdr(0xFFA316, 2.4f), 0.95f, 0.85f);
            Mark(Tile.Dot, length * 0.8f, 0.10f, Hdr(0xFFF1C0, 4f), 1f, 1f);
            Mark(Tile.Star, 1.35f * pop, 1.35f * pop, Hdr(0xFFE9A0, 4.5f), 1f, 0.8f);

            void Mark(Tile tile, float width, float height, Color color, float alpha, float cover)
            {
                color.a = alpha;
                layer.EmitOnce(new SkillFxLayer.Sprite { Tile = tile, Position = at, SizeFrom = new Vector2(width, height), SizeTo = new Vector2(width, height), From = color, To = color, Cover = cover });
            }
        }
    }
}