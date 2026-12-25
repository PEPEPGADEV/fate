using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    // Threat: broken ground, black thorns, black fire with red inside, lightning, the red gaze. Madness and the heavy landings use it.
    sealed partial class LancelotFx
    {
        const string FlameShape = "LeiHeng/Fx_T_Shape_Ground_Wind_01", StainShape = "LeiHeng/Fx_T_Shape_Smoke1",
            Cells = "LeiHeng/fx_t_noise_20_hw", Streaks = "LeiHeng/fx_t_noise_15_hw";
        const float CrackLife = 1.5f, RendLife = 0.62f, ThornLife = 0.72f, FlameLife = 0.48f, StainLife = 1.0f, SkyBoltLife = 0.30f, GazeStep = 0.07f;
        const int CrackShapes = 3;

        static readonly AnimationCurve CrackAge = new AnimationCurve(new Keyframe(0f, 0.17f), new Keyframe(0.5f, 0.32f), new Keyframe(CrackLife, 0.85f));
        static readonly AnimationCurve CrackErode = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.8f, 0.2f), new Keyframe(CrackLife, 1f));
        static readonly AnimationCurve RendAge = new AnimationCurve(new Keyframe(0f, 0.17f), new Keyframe(0.16f, 0.32f), new Keyframe(RendLife, 0.9f));
        static readonly AnimationCurve RendErode = new AnimationCurve(new Keyframe(0f, 0.24f), new Keyframe(0.2f, 0.42f), new Keyframe(RendLife, 1f));
        // Torn from the very beginning: a clean ring looks like a mark on the map.
        static readonly AnimationCurve TornErode = new AnimationCurve(new Keyframe(0f, 0.42f), new Keyframe(0.5f, 0.66f), new Keyframe(1.1f, 0.9f));
        static readonly AnimationCurve ThornAge = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.16f, 0.45f), new Keyframe(ThornLife, 0.9f));
        static readonly AnimationCurve ThornErode = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.42f, 0.06f), new Keyframe(ThornLife, 1f));
        static readonly AnimationCurve FlameAge = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(FlameLife, 0.55f));
        static readonly AnimationCurve FlameErode = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.2f, 0.15f), new Keyframe(FlameLife, 1f));
        static readonly AnimationCurve StainAlpha = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.75f), new Keyframe(StainLife, 0f));

        static readonly Dictionary<int, Mesh> thorns = new Dictionary<int, Mesh>();

        // ------------------------------------------------------------------ the form

        /// <summary>The windup of the form or of its last blow: everything around is drawn into him.</summary>
        public void Gather(Vector3 ground, float radius, float seconds)
        {
            var center = ground + Vector3.up * ChestHeight;
            for (int i = 0; i < 3; i++)
            {
                var ring = Wave(ground + Vector3.up * (0.12f + i * 0.5f), radius * (1f - i * 0.2f), -0.85f, seconds * 0.95f, Quaternion.identity);
                ring.Colors = i == 1 ? Dark : Abyss;
                ring.AgeCurve = null; // it gets darker over the whole windup
            }
            for (int i = 0; i < 60; i++)
            {
                float delay = Random.Range(0f, seconds * 0.7f), life = Random.Range(0.25f, 0.4f);
                var side = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (radius * Random.Range(0.6f, 1f));
                var from = ground + side + Vector3.up * Random.Range(0.1f, 2.4f);
                bool dark = i % 3 != 0;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Dot, Stretch = true, Position = from, Velocity = (center - from) / life, Life = life, Delay = delay,
                    SizeFrom = new Vector2(dark ? 0.2f : 0.09f, 1.2f), SizeTo = new Vector2(0.05f, 0.35f), From = dark ? Black : HotRed, To = dark ? Black : Red, Cover = dark ? 1f : 0.2f,
                });
            }
            layer.Flash(center, new Color(1f, 0.14f, 0.14f), 5f, radius * 2f, seconds);
        }

        /// <summary>The form breaks out: the ground bursts in every direction.</summary>
        public void Outbreak(Vector3 ground)
        {
            Stain(ground, 4.6f);
            Cracks(ground, 4.2f);
            Cracks(ground, 2.4f);
            ThornRing(ground, 1.5f, 9, 1.5f, 0f);
            ThornRing(ground, 2.9f, 13, 1.0f, 0.09f);
            FlameRing(ground, 1.1f, 9, 3.4f);
            for (int i = 0; i < 3; i++) Wave(ground + Vector3.up * 0.14f, 1.5f, 1.6f + i * 0.9f, 0.40f + i * 0.09f, Quaternion.identity);
            for (int i = 0; i < 5; i++) SkyBolt(ground + Quaternion.Euler(0f, i * 72f + Random.Range(-20f, 20f), 0f) * Vector3.forward * Random.Range(1.6f, 3.2f), 0.04f + i * 0.05f);
            Debris(ground, 1.2f, 26, 9f);
            layer.Flash(ground + Vector3.up * 1.2f, new Color(1f, 0.16f, 0.14f), 14f, 16f, 0.55f);
        }

        /// <summary>A glowing speck of himself that rises and goes out: the form eats his health.</summary>
        public void Cinder(Vector3 at, float size)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Position = at, Velocity = Vector3.up * Random.Range(0.9f, 1.8f) + Random.insideUnitSphere * 0.5f, Drag = 1.2f,
                SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 0.2f), Life = Random.Range(0.45f, 0.8f), From = HotRed, To = Red, Cover = 0.15f,
            });
        }

        /// <summary>One tongue of the black fire that stands around him all the time. Goes with him.</summary>
        public void Aura(float power)
        {
            var side = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            float height = Random.Range(1.2f, 2f) * power;
            Flame(SkillFxLayer.Anchor.Hero, side * Random.Range(0.18f, 0.42f) + Vector3.up * (height * 0.36f) + side * (height * 0.2f), Vector3.up * 0.8f + side * 0.75f, height, Random.Range(0.5f, 0.8f), 0f, Dark);
        }

        /// <summary>The red light of the visor leaves a streak in the air.</summary>
        public void Gaze(Vector3 from, Vector3 to)
        {
            var way = to - from;
            float length = way.magnitude;
            if (length > 3f) length = 0f;
            int count = Mathf.Max(1, Mathf.CeilToInt(length / GazeStep));
            var dir = length > 1e-3f ? way / length : Vector3.right;
            for (int i = 0; i < count; i++)
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Dot, Position = to - dir * (length * i / count), Velocity = dir * 0.1f, Stretch = length > 0.02f, Life = length > 0.02f ? 0.30f : 0.06f,
                    SizeFrom = new Vector2(0.13f, Mathf.Max(0.16f, length / count * 2.6f)), SizeTo = new Vector2(0.02f, Mathf.Max(0.10f, length / count * 2.2f)), From = Hdr(0xFF3A2C, 3.4f), To = Red, Cover = 0.1f,
                });
        }

        // ------------------------------------------------------------------ Arondight

        /// <summary>A cut of Arondight: a wide black tear with a burning edge.</summary>
        public void Rend(Vector3 position, Quaternion rotation, float reach, float angle, int side, float lean, float power)
        {
            float length = reach * angle * Mathf.Deg2Rad;
            for (int i = 0; i < 2; i++)
            {
                var band = layer.Ribbon(Arc(reach * (i == 0 ? 1.06f : 1f), angle, side, i == 0 ? Mathf.Min(1.3f * power, reach * 0.7f) : 0.22f * power), SkillFxLayer.Anchor.World, i == 0 ? RendLife : 0.36f);
                band.Position = position + Vector3.up * (ChestHeight + i * 0.03f);
                band.Rotation = rotation * Quaternion.Euler(0f, 0f, lean * side);
                Paint(band, length, i == 0 ? 1.2f : 2.2f);
                Tear(band, edge: i == 1);
                band.HeadSpeed = length / 0.09f;
                band.HeadStops = i == 0; // the tear stays in the air and falls apart
                band.Age = 0.045f;
                band.TrailLength = length * 1.1f;
                band.GrowTo = 0.1f;
            }
            for (int i = 0; i < 12 * power; i++)
            {
                var dir = rotation * Quaternion.Euler(0f, Random.Range(-0.5f, 0.5f) * angle, 0f) * Vector3.forward;
                Flake(position + Vector3.up * (ChestHeight + Random.Range(-0.4f, 0.4f)) + dir * (reach * Random.Range(0.6f, 1f)), dir * Random.Range(2f, 6f));
            }
        }

        // The body of the cut is black with a little blood in it, the edge burns.
        static void Tear(SkillFxLayer.Elem band, bool edge)
        {
            band.Colors = edge ? Bolt : Abyss;
            if (edge) return;
            band.AgeCurve = RendAge;
            band.ErodeCurve = RendErode;
        }

        /// <summary>The blade comes down in front of him and the ground breaks along the blow.</summary>
        public void Execution(Vector3 position, Quaternion rotation, float reach, float power)
        {
            const float Angle = 165f;
            float length = reach * Angle * Mathf.Deg2Rad;
            for (int i = 0; i < 2; i++)
            {
                var band = layer.Ribbon(Arc(reach * (i == 0 ? 1.08f : 1f), Angle, 1, i == 0 ? Mathf.Min(1.3f * power, reach * 0.7f) : 0.26f * power), SkillFxLayer.Anchor.World, i == 0 ? RendLife : 0.40f);
                band.Position = position + Vector3.up * 0.9f;
                band.Rotation = rotation * Quaternion.Euler(-35f, 0f, -90f);
                Paint(band, length, i == 0 ? 1.4f : 2.6f);
                Tear(band, edge: i == 1);
                band.HeadSpeed = length / 0.08f;
                band.HeadStops = i == 0;
                band.Age = 0.03f;
                band.TrailLength = length * 1.1f;
            }
            var ahead = rotation * Vector3.forward;
            var hit = position + ahead * (reach * 0.7f);
            Cracks(hit, 1.9f * power);
            Slam(hit, 1.3f * power);
            ThornFan(position + ahead * 0.5f, rotation, 46f, reach * 1.05f, 1.1f * power, 0.10f);
            Debris(hit, 0.6f, Mathf.RoundToInt(12f * power), 7f);
            layer.Flash(hit + Vector3.up * 0.8f, new Color(1f, 0.2f, 0.16f), 10f, 9f, 0.28f);
        }

        /// <summary>He runs and the ground tears behind him: thorns on both sides and a burning furrow.</summary>
        public void Wake(Vector3 from, Quaternion rotation, float length, float seconds, float power)
        {
            Vector3 forward = rotation * Vector3.forward, right = rotation * Vector3.right;
            seconds = Mathf.Max(0.05f, seconds);
            for (int i = 0; i < 2; i++)
            {
                var furrow = layer.Ribbon(FurrowMesh(length, core: i == 1), SkillFxLayer.Anchor.World, seconds + 0.9f);
                furrow.Position = from + Vector3.up * (0.08f + i * 0.02f);
                furrow.Rotation = rotation;
                Broken(furrow, length, length / seconds, core: i == 1);
            }
            int count = Mathf.Clamp(Mathf.RoundToInt(length / 0.62f), 3, 14);
            for (int i = 0; i < count; i++)
            {
                float f = (i + 0.5f) / count;
                var side = right * ((i & 1) == 0 ? 1f : -1f);
                Thorn(from + forward * (length * f) + side * Random.Range(0.35f, 0.6f), Vector3.up + side * Random.Range(0.4f, 0.8f) + forward * 0.5f, Random.Range(0.7f, 1.25f) * power, f * seconds + 0.02f);
                if (i % 3 == 0) Flame(SkillFxLayer.Anchor.World, from + forward * (length * f) + Vector3.up * 0.6f, Vector3.up - forward * 0.8f, 1.7f * power, 0.8f, f * seconds);
            }
        }

        /// <summary>A cable has come down like a paw: a small red crack and dust.</summary>
        public void Paw(Vector3 ground, Vector3 way)
        {
            Cracks(ground, 0.75f);
            Smoke(ground + Vector3.up * 0.15f, -way * 2f + Vector3.up * 0.6f, 0.35f, 1.1f);
            for (int i = 0; i < 4; i++) Shard(ground + Vector3.up * 0.1f, -way * Random.Range(1f, 4f) + Vector3.up * Random.Range(2f, 5f) + Random.insideUnitSphere * 1.5f, 0f);
        }

        /// <summary>He missed and brakes with his hands: two torn furrows behind him and dust thrown ahead.</summary>
        public void Skid(Vector3 end, Quaternion rotation, float length, float seconds)
        {
            Vector3 forward = rotation * Vector3.forward, right = rotation * Vector3.right;
            for (int i = 0; i < 4; i++)
            {
                var furrow = layer.Ribbon(FurrowMesh(length, core: (i & 1) == 1), SkillFxLayer.Anchor.World, seconds + 0.9f);
                furrow.Position = end - forward * (length - 0.5f) + right * (i < 2 ? -0.42f : 0.42f) + Vector3.up * (0.08f + (i & 1) * 0.02f);
                furrow.Rotation = rotation;
                Broken(furrow, length, length / Mathf.Max(0.05f, seconds), core: (i & 1) == 1);
            }
            for (int i = 0; i < 12; i++)
                Smoke(end + forward * Random.Range(-0.6f, 0.6f) + right * Random.Range(-0.7f, 0.7f) + Vector3.up * 0.2f, forward * Random.Range(2f, 5f) + Vector3.up * Random.Range(0.3f, 1.4f), 0.45f, 1.5f);
            for (int i = 0; i < 12; i++) Shard(end + right * Random.Range(-0.5f, 0.5f) + Vector3.up * 0.1f, forward * Random.Range(3f, 7f) + Vector3.up * Random.Range(1f, 4f), i * 0.012f);
        }

        /// <summary>The front of the ram: black horns that go ahead of him.</summary>
        public void Ram(float seconds)
        {
            for (int i = 0; i < 3; i++)
            {
                var band = layer.Ribbon(Arc(1.5f + i * 0.35f, 150f - i * 20f, 1, 0.6f), SkillFxLayer.Anchor.Hero, seconds + 0.18f);
                band.Position = new Vector3(0f, ChestHeight, 0.1f - i * 0.1f);
                band.Rotation = Quaternion.Euler(0f, 0f, i * 60f);
                Paint(band, 3f, 1.5f);
                if (i == 0) band.Colors = Bolt;
                band.AgeCurve = AnimationCurve.Linear(0f, 0.18f, seconds + 0.18f, 0.7f);
                band.ErodeCurve = AnimationCurve.Linear(0f, 0f, seconds + 0.18f, 0.9f);
                band.HeadSpeed = 0f;
                band.FadeIn = 0.04f;
            }
        }

        /// <summary>A body has broken a wall or the ground hard enough to stop the fight.</summary>
        public void Ruin(Vector3 ground, float radius)
        {
            Crater(ground, radius);
            for (int i = 0; i < 2; i++) SkyBolt(ground + Random.insideUnitSphere * 0.5f, i * 0.07f);
        }

        /// <summary>The whole form in one blow.</summary>
        public void Cataclysm(Vector3 position, Quaternion rotation, float reach, float angle)
        {
            var ahead = rotation * Vector3.forward;
            var hit = position + ahead * (reach * 0.55f);
            Stain(hit, reach * 1.5f);
            Execution(position, rotation, reach * 1.15f, 2f);
            for (int side = -1; side <= 1; side += 2) Rend(position, rotation, reach, angle, side, 14f, 1.5f);
            Cracks(hit, reach * 1.25f);
            Cracks(position + ahead * (reach * 1.1f), reach * 0.7f);
            // The ground stands up in waves that run away from him.
            ThornFan(position, rotation, angle, reach * 0.55f, 1.3f, 0.05f);
            ThornFan(position + ahead * (reach * 0.35f), rotation, angle * 0.75f, reach * 1.05f, 2.6f, 0.22f);
            FlameRing(hit, reach * 0.35f, 10, 4.6f);
            for (int i = 0; i < 8; i++)
            {
                var spot = Quaternion.Euler(0f, Random.Range(-0.5f, 0.5f) * angle, 0f) * ahead;
                SkyBolt(position + spot * (reach * Random.Range(0.35f, 1.25f)), i < 2 ? 0f : 0.05f * i);
            }
            for (int i = 0; i < 4; i++) Wave(hit + Vector3.up * (0.14f + i * 0.05f), reach * 0.5f, 1.2f + i * 0.8f, 0.36f + i * 0.12f, Quaternion.identity);
            Wave(position + ahead * reach * 0.4f + Vector3.up * ChestHeight, 1.1f, 2.2f, 0.34f, rotation * Quaternion.Euler(90f, 0f, 0f));
            Debris(hit, reach * 0.5f, 46, 13f);
            for (int i = 0; i < 26; i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Smoke(hit + way * (reach * Random.Range(0.2f, 0.9f)) + Vector3.up * 0.4f, way * Random.Range(3f, 8f) + Vector3.up * Random.Range(1f, 4f), 1.1f, 3.2f);
            }
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = hit + Vector3.up, SizeFrom = Vector2.one * (reach * 2.6f), SizeTo = Vector2.one * 0.6f, Life = 0.26f, From = Hdr(0xFFD0C8, 3.6f), To = Red, Cover = 0.1f,
            });
            layer.Flash(hit + Vector3.up * 1.5f, new Color(1f, 0.2f, 0.16f), 14f, 24f, 0.7f);
        }

        // ------------------------------------------------------------------ the ground

        /// <summary>Something heavy has come down: broken ground, thorns around the edge, stones and a wave of dust.</summary>
        public void Crater(Vector3 ground, float radius)
        {
            Stain(ground, radius * 1.2f);
            Cracks(ground, radius * 1.25f);
            Slam(ground, radius);
            ThornRing(ground, radius * 0.75f, Mathf.Clamp(Mathf.RoundToInt(radius * 5f), 7, 14), Mathf.Clamp(radius * 0.5f, 0.6f, 1.2f), 0.02f);
            for (int i = 0; i < 2; i++) Wave(ground + Vector3.up * 0.12f, radius * 0.5f, 1.4f + i, 0.34f + i * 0.1f, Quaternion.identity);
            Debris(ground, radius * 0.4f, 24, 8f);
            for (int i = 0; i < 14; i++)
            {
                var way = Quaternion.Euler(0f, i * 25.7f, 0f) * Vector3.forward;
                Smoke(ground + way * (radius * 0.6f) + Vector3.up * 0.3f, way * Random.Range(3f, 6f) + Vector3.up * Random.Range(0.5f, 2.5f), 0.7f, 2f);
            }
            layer.Flash(ground + Vector3.up * 0.7f, new Color(1f, 0.22f, 0.18f), 11f, radius * 4f, 0.32f);
        }

        // The ground splits from the middle: black cracks with a red light deep inside.
        void Cracks(Vector3 ground, float radius)
        {
            radius = Mathf.Max(0.75f, Mathf.Round(radius * 2f) * 0.5f); // in steps, so that the meshes are shared
            int shape = Random.Range(0, CrackShapes);
            var turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            for (int i = 0; i < 2; i++)
            {
                var crack = layer.Ribbon(CrackMesh(radius, shape, core: i == 1), SkillFxLayer.Anchor.World, CrackLife);
                crack.Position = ground + Vector3.up * (0.06f + i * 0.02f);
                crack.Rotation = turn;
                Broken(crack, radius, radius / 0.11f, core: i == 1);
            }
        }

        static void Broken(SkillFxLayer.Elem crack, float length, float speed, bool core)
        {
            crack.PathLength = crack.TrailLength = length;
            crack.HeadSpeed = speed;
            crack.HeadStops = true;
            crack.Noise = SkillFxLayer.Texture(Streaks);
            crack.NoiseScale = new Vector4(0.5f, 0.4f, 0f, 0f);
            crack.Colors = core ? Magma : Pitch;
            crack.AgeCurve = CrackAge;
            crack.ErodeCurve = CrackErode;
            crack.Cover = core ? 0.5f : 1f;
            crack.Intensity = core ? 1.6f : 1f;
            crack.Order = core ? -1 : -2;
        }
        // The ground under it goes dark, so the red is seen in daylight too.
        void Stain(Vector3 ground, float radius)
        {
            var stain = Flat(ground + Vector3.up * 0.04f, Random.Range(0f, 360f), radius * 2.1f, StainLife, StainShape);
            stain.SizeFrom *= 0.7f;
            stain.NoiseScale = new Vector4(1.6f, 1.6f, 0f, 0.2f);
            stain.Colors = Pitch;
            stain.AlphaCurve = StainAlpha;
            stain.Cover = 0.75f;
            stain.Order = -3;
        }

        SkillFxLayer.Elem Flat(Vector3 at, float yaw, float size, float life, string shape)
        {
            var quad = layer.Fire(SkillFxLayer.Anchor.World, life);
            quad.FaceCamera = false;
            quad.Position = at;
            quad.Rotation = Quaternion.Euler(90f, yaw, 0f);
            quad.SizeFrom = quad.SizeTo = Vector2.one * size;
            quad.Shape = SkillFxLayer.Texture(shape);
            quad.Noise = SkillFxLayer.Texture(Cells);
            quad.FadeIn = 0.03f;
            return quad;
        }

        // A ring along the ground (or across a blow) that runs out, or in with a negative growth.
        SkillFxLayer.Elem Wave(Vector3 at, float radius, float growth, float seconds, Quaternion rotation)
        {
            var ring = layer.Ribbon(Arc(radius, 360f, 1, radius * 0.3f), SkillFxLayer.Anchor.World, seconds);
            ring.Position = at;
            ring.Rotation = rotation;
            Paint(ring, radius * Mathf.PI * 2f, 1.3f);
            ring.TrailLength *= 10f; // one colour all around, without a seam
            ring.ErodeCurve = TornErode;
            ring.ShapeRect = Closed;
            ring.HeadSpeed = 0f;
            ring.GrowTo = growth;
            return ring;
        }

        void ThornRing(Vector3 ground, float radius, int count, float height, float delay)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = Quaternion.Euler(0f, (i + Random.Range(-0.3f, 0.3f)) * 360f / count, 0f) * Vector3.forward;
                Thorn(ground + dir * (radius * Random.Range(0.85f, 1.1f)), Vector3.up + dir * Random.Range(0.45f, 0.9f), height * Random.Range(0.7f, 1.25f), delay + Random.Range(0f, 0.04f));
            }
        }

        void ThornFan(Vector3 from, Quaternion rotation, float angle, float reach, float height, float seconds)
        {
            const int Rows = 4;
            for (int row = 1; row <= Rows; row++)
            {
                float f = row / (float)Rows;
                int count = 2 + row;
                for (int i = 0; i < count; i++)
                {
                    float turn = ((i + 0.5f) / count - 0.5f + Random.Range(-0.06f, 0.06f)) * angle;
                    var dir = rotation * Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                    Thorn(from + dir * (reach * f), Vector3.up + dir * Random.Range(0.4f, 0.9f), height * Mathf.Lerp(0.55f, 1f, f) * Random.Range(0.75f, 1.2f), seconds * f);
                }
            }
        }

        void Thorn(Vector3 ground, Vector3 way, float height, float delay)
        {
            height = Mathf.Max(0.5f, Mathf.Round(height * 4f) * 0.25f); // in steps, so that the meshes are shared
            var thorn = layer.Ribbon(ThornMesh(height), SkillFxLayer.Anchor.World, ThornLife);
            thorn.Position = ground - Vector3.up * 0.1f;
            thorn.Rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            thorn.PathLength = thorn.TrailLength = height;
            thorn.HeadSpeed = height / 0.07f;
            thorn.HeadStops = true;
            thorn.Noise = SkillFxLayer.Texture(Streaks);
            thorn.NoiseScale = new Vector4(0.8f, 0.6f, 0f, 0f);
            thorn.Colors = Dark;
            thorn.AgeCurve = ThornAge;
            thorn.ErodeCurve = ThornErode;
            thorn.Intensity = 1.2f;
            thorn.Age = -delay;
        }

        void FlameRing(Vector3 ground, float radius, int count, float height)
        {
            for (int i = 0; i < count; i++)
            {
                var side = Quaternion.Euler(0f, (i + Random.Range(-0.3f, 0.3f)) * 360f / count, 0f) * Vector3.forward;
                float h = height * Random.Range(0.7f, 1.2f);
                Flame(SkillFxLayer.Anchor.World, ground + side * radius + Vector3.up * (h * 0.4f), Vector3.up + side * 0.25f, h, h * 0.42f, Random.Range(0f, 0.12f));
            }
        }

        void Flame(SkillFxLayer.Anchor anchor, Vector3 middle, Vector3 way, float height, float width, float delay, SkillFxLayer.Ramp? colors = null)
        {
            var flame = layer.Fire(anchor, FlameLife);
            flame.Position = middle;
            flame.Axis = way.normalized;
            flame.SizeFrom = new Vector2(height * 0.55f, width);
            flame.SizeTo = new Vector2(height, width * 1.25f);
            flame.Shape = SkillFxLayer.Texture(FlameShape);
            flame.Noise = SkillFxLayer.Texture(Cells);
            flame.NoiseScale = new Vector4(0.6f, 0.8f, -1.6f, 0f);
            flame.Chev = new Vector4(0.8f, 0.45f, 0f, 0.12f);
            flame.Colors = colors ?? Abyss;
            flame.AgeCurve = FlameAge;
            flame.ErodeCurve = FlameErode;
            flame.FadeIn = 0.05f;
            flame.Cover = 0.92f;
            flame.Age = -delay;
        }

        void SkyBolt(Vector3 at, float delay)
        {
            for (int i = 0; i < 2; i++)
            {
                var bolt = layer.Ribbon(Lightning(Random.Range(0, LightningShapes), i == 0 ? 0.42f : 0.14f), SkillFxLayer.Anchor.World, SkyBoltLife);
                bolt.Rotation = Quaternion.LookRotation(Vector3.down, Vector3.back) * Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(-14f, 14f), 0f);
                bolt.Position = at - bolt.Rotation * Vector3.forward * SkyHeight;
                Paint(bolt, SkyHeight, 1.8f);
                bolt.Colors = Bolt;
                bolt.HeadSpeed = SkyHeight / 0.05f;
                bolt.HeadStops = true;
                bolt.Age = -delay;
            }
            for (int i = 0; i < 7; i++) Shard(at + Vector3.up * 0.1f, Random.insideUnitSphere * 5f + Vector3.up * Random.Range(3f, 8f), delay + 0.05f, hot: i < 2);
        }

        // Pieces of the ground: they fly up and fall back.
        void Debris(Vector3 ground, float spread, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                float size = Random.Range(0.16f, 0.42f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = (Tile)((int)Tile.Flake0 + Random.Range(0, 4)), Position = ground + way * (spread * Random.value) + Vector3.up * 0.1f,
                    Velocity = way * (speed * Random.Range(0.15f, 0.5f)) + Vector3.up * (speed * Random.Range(0.4f, 1f)), Gravity = 22f, Drag = 0.4f,
                    SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 0.8f), Life = Random.Range(0.5f, 0.85f), Roll = Random.Range(0f, 360f), Spin = Random.Range(-600f, 600f),
                    From = i % 5 == 0 ? Red : Black, To = Black, Cover = 1f,
                });
            }
        }

        static Mesh CrackMesh(float radius, int shape, bool core)
        {
            int key = -(Mathf.RoundToInt(radius * 10f) * 10 + shape * 2 + (core ? 1 : 0)) - 1;
            if (thorns.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            const int Rays = 9;
            var crack = new CrackBuilder(shape * 57 + 13, core);
            for (int i = 0; i < Rays; i++)
                crack.Add(Vector3.zero, (i + (crack.Next() - 0.5f) * 0.7f) * 360f / Rays, radius * Mathf.Lerp(0.5f, 1f, crack.Next()), radius * 0.075f, 0f, 2);
            return thorns[key] = crack.Build("Lancelot crack " + key);
        }

        // One long crack along +Z with short ones off its sides.
        static Mesh FurrowMesh(float length, bool core)
        {
            int key = -(1000000 + Mathf.RoundToInt(length * 20f) * 2 + (core ? 1 : 0));
            if (thorns.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var crack = new CrackBuilder(29, core);
            crack.Add(Vector3.zero, 0f, length, 0.24f, 0f, Mathf.Clamp(Mathf.RoundToInt(length * 1.6f), 3, 14), straight: true);
            return thorns[key] = crack.Build("Lancelot furrow " + key);
        }

        sealed class CrackBuilder
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>(), uv1 = new List<Vector2>();
            readonly List<int> tris = new List<int>();
            // How much of the black crack is lit from inside.
            const float CoreShare = 0.30f;
            readonly System.Random dice;
            readonly bool core;

            public CrackBuilder(int seed, bool core)
            {
                dice = new System.Random(seed);
                this.core = core;
            }

            public float Next() => (float)dice.NextDouble();

            public void Add(Vector3 from, float angle, float length, float width, float lag, int branches, bool straight = false)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(length / 0.28f), 5, 40);
                var inner = new Vector3[n];
                var outer = new Vector3[n];
                var at = from;
                float step = length / (n - 1), heading = angle, side = 1f;
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f);
                    float half = width * 0.5f * Mathf.Pow(1f - f, straight ? 0.35f : 0.75f) * Mathf.Lerp(0.55f, 1.25f, Next()) * (core ? CoreShare : 1f);
                    var dir = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                    var across = new Vector3(dir.z, 0f, -dir.x);
                    inner[i] = at - across * half;
                    outer[i] = at + across * half;
                    if (branches > 0 && i > 0 && i < n - 1 && Next() < (branches + 1f) / n)
                    {
                        branches--;
                        side = -side;
                        Add(at, heading + side * Mathf.Lerp(28f, 65f, Next()), straight ? Mathf.Lerp(0.4f, 1f, Next()) : length * (1f - f) * Mathf.Lerp(0.5f, 0.85f, Next()), half * 1.5f / (core ? CoreShare : 1f), lag + f * length, 0);
                    }
                    at += dir * step;
                    // A furrow keeps to its line, a crack wanders.
                    heading = straight ? angle + (Next() - 0.5f) * 70f - at.x * 60f : heading + (Next() - 0.5f) * 58f;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag);
            }

            public Mesh Build(string name) => SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        // Two crossed blades that end in one point, along +Z: seen from every side.
        static Mesh ThornMesh(float height)
        {
            const int Points = 9;
            int key = Mathf.RoundToInt(height * 100f);
            if (thorns.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var tris = new List<int>();
            for (int blade = 0; blade < 2; blade++)
            {
                var across = blade == 0 ? Vector3.right : Vector3.up;
                var inner = new Vector3[Points];
                var outer = new Vector3[Points];
                for (int i = 0; i < Points; i++)
                {
                    float f = i / (Points - 1f), half = height * 0.11f * Mathf.Pow(1f - f, 0.8f);
                    var middle = new Vector3(0f, 0f, f * height) + across * (Mathf.Sin(f * 2.6f) * height * 0.05f);
                    inner[i] = middle - across * half;
                    outer[i] = middle + across * half;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, height);
            }
            return thorns[key] = SkillFxLayer.BuildMesh("Lancelot thorn " + key, v, uv, uv1, tris);
        }
    }
}
