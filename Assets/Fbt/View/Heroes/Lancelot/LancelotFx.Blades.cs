using UnityEngine;
using Random = UnityEngine.Random;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    // The signature moves stolen together with a blade.
    sealed partial class LancelotFx
    {
        /// <summary>One cut of the web: a thin line through a random place of the circle, at its own height and lean.</summary>
        public void WebCut(Vector3 center, float radius)
        {
            float yaw = Random.Range(0f, 360f), lean = Random.Range(-38f, 38f), length = radius * Random.Range(1.5f, 2.2f);
            // Lengths in steps, so that the meshes are shared.
            length = Mathf.Round(length * 4f) * 0.25f;
            var rotation = Quaternion.Euler(lean, yaw, 0f) * Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));
            var side = Random.insideUnitCircle * (radius * 0.35f);
            var middle = center + new Vector3(side.x, ChestHeight + Random.Range(-0.4f, 0.5f), side.y);
            for (int i = 0; i < 2; i++)
            {
                // A black cut and a thinner hot one inside it.
                var band = layer.Ribbon(Line(length, false, i == 0 ? 0.15f : 0.05f), SkillFxLayer.Anchor.World, 0.42f);
                band.Position = middle - rotation * Vector3.forward * (length * 0.5f);
                band.Rotation = rotation;
                Paint(band, length, i == 0 ? 1f : 1.5f);
                if (i == 1) band.Colors = Bolt;
                band.HeadSpeed = 0f; // the whole cut at once, with thin ends
            }
            var dir = rotation * Vector3.forward;
            for (int i = 0; i < 2; i++) Shard(middle + dir * Random.Range(-0.8f, 0.8f), dir * Random.Range(4f, 9f), 0.03f, hot: i == 0);
        }

        /// <summary>A cut from the ground to the sky in front of him.</summary>
        public void Uppercut(Vector3 position, Quaternion rotation, float reach, in Look look)
        {
            const float Angle = 130f;
            float length = reach * Angle * Mathf.Deg2Rad;
            for (int i = 0; i < 2; i++)
            {
                var band = layer.Ribbon(Arc(reach, Angle, -1, Mathf.Min(SweepWidth(look) * 1.3f, reach * 0.6f)), SkillFxLayer.Anchor.World, 0.52f);
                band.Position = position + Vector3.up * 1f;
                band.Rotation = rotation * Quaternion.Euler(-30f, i * 7f, 90f + i * 8f);
                Paint(band, length, i == 0 ? 1.3f : 0.8f);
                band.HeadSpeed = length / 0.12f;
                band.Age = 0.05f;
                band.TrailLength = length * (i == 0 ? 1.05f : 0.7f);
                band.GrowTo = i * 0.12f;
            }
            var feet = position + rotation * Vector3.forward * (reach * 0.7f);
            Slam(feet, 0.9f);
            for (int i = 0; i < 16; i++) Shard(feet + Random.insideUnitSphere * 0.4f, Vector3.up * Random.Range(6f, 13f) + Random.insideUnitSphere * 2f, i * 0.006f, hot: i < 4);
        }

        /// <summary>The blade shines for a moment: press now.</summary>
        public void Gleam(Vector3 at, float seconds)
        {
            for (int i = 0; i < 2; i++)
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Star, Position = at, Roll = i * 45f, Spin = 120f, SizeFrom = Vector2.one * (i == 0 ? 2.6f : 1.5f), SizeTo = Vector2.one * 0.5f, Life = seconds,
                    From = i == 0 ? HotRed : Steel, To = HotRed, Cover = 0.1f,
                });
            layer.Flash(at, new Color(1f, 0.4f, 0.35f), 8f, 5f, seconds);
        }

        /// <summary>Red fire along a pass made exactly on the beat.</summary>
        public void Burn(Vector3 from, Quaternion rotation, float length, float seconds)
        {
            var forward = rotation * Vector3.forward;
            var band = layer.Ribbon(Line(length, false, 0.5f), SkillFxLayer.Anchor.World, seconds + 0.5f);
            band.Position = from + Vector3.up * ChestHeight;
            band.Rotation = rotation * Quaternion.Euler(0f, 0f, 90f);
            Paint(band, length, 1.6f);
            band.Colors = Bolt;
            band.HeadSpeed = length / Mathf.Max(0.04f, seconds);
            band.HeadStops = true;
            for (int i = 0; i < 24; i++)
            {
                float f = i / 24f, size = Random.Range(0.5f, 0.9f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Smoke, Position = from + forward * (length * f) + Vector3.up * Random.Range(0.3f, 1.5f), Velocity = Vector3.up * Random.Range(1f, 2.5f) + forward * 2f, Drag = 2f,
                    SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 0.3f), Life = Random.Range(0.3f, 0.55f), Delay = f * seconds,
                    Roll = Random.Range(0f, 360f), Spin = 90f, From = HotRed, To = Blood, Cover = 0.4f,
                });
            }
        }
    }
}