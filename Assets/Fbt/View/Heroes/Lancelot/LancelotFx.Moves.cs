using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    // The signature moves stolen from heroes with bare hands: the owner's own picture in black matter and red veins.
    sealed partial class LancelotFx
    {
        const float SeamLife = 1.15f, SkyHeight = 5.5f;
        const int LightningPoints = 15, LightningShapes = 5;

        static readonly AnimationCurve SeamAge = AnimationCurve.Linear(0f, 0.15f, SeamLife, 0.75f);
        static readonly AnimationCurve SeamErode = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.85f, 0.1f), new Keyframe(SeamLife, 1f));
        static readonly Dictionary<int, Mesh> zippers = new Dictionary<int, Mesh>();

        /// <summary>A palm pushed the air through a body: rings that widen behind it.</summary>
        public void Palm(Vector3 at, Vector3 direction)
        {
            var point = at + Vector3.up * ChestHeight;
            var rotation = Quaternion.LookRotation(direction);
            for (int i = 0; i < 4; i++) Shock(point + direction * (0.5f * i), rotation, 0.5f + 0.38f * i);
            for (int i = 0; i < 22; i++)
            {
                var side = Random.insideUnitSphere * 0.5f;
                Smoke(point + side + direction * Random.Range(0f, 0.8f), direction * Random.Range(7f, 15f) + side * 5f, 0.35f, 1.3f);
                Shard(point + side, direction * Random.Range(9f, 18f) + side * 4f, 0f);
            }
            Slam(at, 0.8f);
        }

        /// <summary>Dust under the feet of a man who pushes another one along the ground.</summary>
        public void Drag(Vector3 feet, Vector3 direction)
        {
            var side = Random.insideUnitCircle * 0.4f;
            Smoke(feet + new Vector3(side.x, 0.15f, side.y), Vector3.up - direction * 1.5f, 0.4f, 1.1f);
            Shard(feet + new Vector3(side.x, 0.1f, side.y), Vector3.up * Random.Range(1f, 3f) - direction * 2f, 0f);
        }

        /// <summary>A black zipper opened along the ground on the way of the dash; it stays until the lightning.</summary>
        public void Seam(Vector3 from, Quaternion rotation, float length, float seconds)
        {
            var band = Teeth(length, SeamLife);
            band.Position = from + Vector3.up * 0.12f;
            band.Rotation = rotation;
            band.HeadSpeed = length / Mathf.Max(0.04f, seconds);
            band.HeadStops = true;
        }

        /// <summary>A rip on a body: a bolt from above and an open zipper across the chest.</summary>
        public void Rip(Vector3 at, Vector3 toCamera)
        {
            var point = at + Vector3.up * ChestHeight;
            for (int i = 0; i < 2; i++)
            {
                var bolt = layer.Ribbon(Lightning(Random.Range(0, LightningShapes), i == 0 ? 0.34f : 0.12f), SkillFxLayer.Anchor.World, 0.30f);
                bolt.Rotation = Quaternion.LookRotation(Vector3.down, toCamera) * Quaternion.Euler(0f, Random.Range(-9f, 9f), 0f);
                bolt.Position = at - bolt.Rotation * Vector3.forward * SkyHeight; // however it leans, it ends in the body
                Paint(bolt, SkyHeight, 1.5f);
                bolt.Colors = Bolt;
                bolt.HeadSpeed = SkyHeight / 0.05f;
                bolt.HeadStops = true;
            }
            const float Width = 1.5f;
            var wound = Teeth(Width, 0.42f);
            var along = Quaternion.AngleAxis(Random.Range(-50f, 50f), toCamera) * Vector3.Cross(Vector3.up, toCamera);
            wound.Position = point - along * (Width * 0.5f) + toCamera * 0.45f;
            wound.Rotation = Quaternion.LookRotation(along, toCamera);
            wound.AgeCurve = CutAge;
            wound.ErodeCurve = CutErode;
            wound.HeadSpeed = 0f;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = point, SizeFrom = Vector2.one * 2.4f, SizeTo = Vector2.one * 0.3f, Life = 0.2f, From = HotRed, To = Red, Cover = 0.2f,
            });
            for (int i = 0; i < 16; i++) Shard(point, Random.insideUnitSphere * Random.Range(4f, 11f), 0f, hot: i < 5);
            for (int i = 0; i < 6; i++) Flake(point, Random.insideUnitSphere * 3f);
            layer.Flash(point, new Color(1f, 0.24f, 0.2f), 9f, 7f, 0.2f);
        }

        /// <summary>Red threads on a marked body: a rip or a bomb that is still to come.</summary>
        public void Mark(Vector3 at, float power)
        {
            var point = at + Vector3.up * ChestHeight;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = point, SizeFrom = Vector2.one * (0.7f + 1.1f * power), SizeTo = Vector2.one * 0.2f, Life = 0.16f, From = HotRed, To = Red, Cover = 0.2f,
            });
            Veins(point, 4 + Mathf.RoundToInt(6f * power));
            Haze(point + Random.insideUnitSphere * 0.4f, 0.35f);
            layer.Flash(point, new Color(1f, 0.18f, 0.18f), 1.5f + 3f * power, 3.5f, 0.14f);
        }

        /// <summary>The bomb goes off.</summary>
        public void Blast(Vector3 at, float radius)
        {
            var point = at + Vector3.up * ChestHeight;
            Slam(at, radius);
            // A burning core inside the black cloud.
            for (int i = 0; i < 7; i++)
            {
                var way = Random.insideUnitSphere;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Smoke, Position = point + way * (radius * 0.3f), Velocity = way * 3f, Drag = 3f, SizeFrom = Vector2.one * (radius * 0.6f), SizeTo = Vector2.one * (radius * 1.3f),
                    Life = Random.Range(0.22f, 0.36f), Roll = Random.Range(0f, 360f), Spin = 90f, From = HotRed, To = Blood, Cover = 0.5f,
                });
            }
            Shock(point, Quaternion.LookRotation(Vector3.up), radius * 0.6f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = point, SizeFrom = Vector2.one * (radius * 2.2f), SizeTo = Vector2.one * 0.5f, Life = 0.24f, From = Hdr(0xFFD0C8, 3.2f), To = Red, Cover = 0.1f,
            });
            for (int i = 0; i < 26; i++)
            {
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y);
                Smoke(point + way * (radius * 0.25f), way * Random.Range(3f, 8f), 0.8f, 2.2f);
                Shard(point, way * Random.Range(8f, 18f), 0f, hot: i < 6);
                Flake(point + way * 0.4f, way * Random.Range(3f, 8f));
            }
            layer.Flash(point, new Color(1f, 0.3f, 0.22f), 14f, radius * 3f, 0.3f);
        }

        // A bolt with uneven bends. A few shapes are enough: each one also leans its own way.
        static Mesh Lightning(int shape, float width)
        {
            int key = -(shape * 100 + Mathf.RoundToInt(width * 100f)) - 1;
            if (zippers.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var dice = new System.Random(shape * 31 + 7);
            var inner = new Vector3[LightningPoints];
            var outer = new Vector3[LightningPoints];
            float x = 0f;
            for (int i = 0; i < LightningPoints; i++)
            {
                float f = i / (LightningPoints - 1f), half = width * 0.5f * Mathf.Lerp(0.5f, 1f, (float)dice.NextDouble()) * Mathf.Clamp01(0.05f + f * 4f) * Mathf.Lerp(1.2f, 0.3f, f);
                if (i > 0) x += ((float)dice.NextDouble() - 0.5f) * (i % 4 == 0 ? 1.5f : 0.5f);
                float bend = x * (1f - f); // it always ends in the body
                inner[i] = new Vector3(bend - half, 0f, f * SkyHeight);
                outer[i] = new Vector3(bend + half, 0f, f * SkyHeight);
            }
            return zippers[key] = Band("Lancelot lightning " + key, inner, outer, SkyHeight);
        }

        SkillFxLayer.Elem Teeth(float length, float seconds)
        {
            var band = layer.Ribbon(Zipper(length), SkillFxLayer.Anchor.World, seconds);
            Paint(band, length, 1.2f);
            band.AgeCurve = SeamAge;
            band.ErodeCurve = SeamErode;
            return band;
        }

        // Two edges along +Z and teeth that go into each other between them.
        static Mesh Zipper(float length)
        {
            const float Half = 0.13f, Edge = 0.05f, Step = 0.15f;
            int key = Mathf.RoundToInt(length * 100f);
            if (zippers.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var tris = new List<int>();
            for (int side = -1; side <= 1; side += 2)
            {
                Strip(new Vector3(side * Half, 0f, 0f), new Vector3(side * (Half + Edge), 0f, 0f), length, 12);
                for (float z = side > 0 ? Step * 0.5f : 0f; z + Step * 0.4f <= length; z += Step)
                    Strip(new Vector3(-side * Half * 0.35f, 0f, z), new Vector3(side * Half, 0f, z), Step * 0.4f, 2);
            }
            // The head of the ribbon opens the teeth one after another.
            for (int i = 0; i < v.Count; i++) uv[i] = new Vector2(v[i].z, uv[i].y);
            return zippers[key] = SkillFxLayer.BuildMesh("Lancelot zipper " + key, v, uv, uv1, tris);

            void Strip(Vector3 a, Vector3 b, float run, int points)
            {
                var inner = new Vector3[points];
                var outer = new Vector3[points];
                for (int i = 0; i < points; i++)
                {
                    var along = Vector3.forward * (run * i / (points - 1f));
                    inner[i] = a + along;
                    outer[i] = b + along;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, run);
            }
        }
    }
}