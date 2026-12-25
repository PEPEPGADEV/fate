using UnityEngine;
using Random = UnityEngine.Random;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    // T: many small shots a second, so each one is only a few sprites.
    sealed partial class LancelotFx
    {
        /// <summary>One shot of a stream at the muzzle.</summary>
        public void Burst(Vector3 at, Vector3 forward, float size)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = at + forward * (0.10f * size), Roll = Random.Range(0f, 90f), SizeFrom = Vector2.one * (Random.Range(0.75f, 1.05f) * size), SizeTo = Vector2.one * (0.15f * size),
                Life = 0.06f, From = Steel, To = HotRed, Cover = 0.1f,
            });
            // The tongue of the flame, longer than it is wide.
            for (int i = 0; i < 2; i++)
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Dot, Stretch = true, Position = at + forward * ((0.25f + 0.2f * i) * size), Velocity = forward * 3f, Life = 0.05f + 0.02f * i,
                    SizeFrom = new Vector2(0.22f - 0.08f * i, 0.8f + 0.4f * i) * size, SizeTo = new Vector2(0.04f, 0.3f) * size, From = i == 0 ? Steel : HotRed, To = Red, Cover = 0.1f,
                });
            for (int i = 0; i < 2; i++) Shard(at, forward * Random.Range(7f, 15f) + Random.insideUnitSphere * 2f, 0f, hot: true);
            Smoke(at, forward * Random.Range(1f, 3f) + Vector3.up * 0.7f, 0.14f * size, 0.5f * size);
            layer.Flash(at, new Color(1f, 0.35f, 0.28f), 4f * size, 3.5f, 0.06f);
        }

        /// <summary>The case that jumps out of the gun.</summary>
        public void Shell(Vector3 at, Vector3 side)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Stretch = true, Position = at, Velocity = side * Random.Range(1.6f, 2.6f) + Vector3.up * Random.Range(1.8f, 2.8f), Gravity = 9f, Drag = 0.4f,
                SizeFrom = new Vector2(0.035f, 0.10f), SizeTo = new Vector2(0.03f, 0.08f), Life = Random.Range(0.45f, 0.6f), From = HotRed, To = Blood, Cover = 0.6f,
            });
        }

        /// <summary>A bullet of a stream this frame: a hot thread in a black sleeve with its head at <paramref name="head"/>.</summary>
        public void Streak(Vector3 head, Vector3 forward, float length, float size, float dt)
        {
            if (length < 0.1f) return;
            var middle = head - forward * (length * 0.5f);
            // The smoke stays behind, so it is laid about 60 times a second at any frame rate and not at all in a pause; the hot core is drawn anew every frame.
            if (Random.value < dt * 60f) Thread(middle, forward, length, size, hot: false);
            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Stretch = true, Position = middle, Velocity = forward * 0.15f,
                SizeFrom = new Vector2(0.12f * size, length * 1.4f), SizeTo = new Vector2(0.12f * size, length * 1.4f), From = HotRed, To = HotRed, Cover = 0.1f,
            });
        }

        void Thread(Vector3 middle, Vector3 forward, float length, float size, bool hot) =>
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Stretch = true, Position = middle, Velocity = forward * 0.15f, Life = hot ? 0.035f : 0.09f,
                SizeFrom = new Vector2((hot ? 0.10f : 0.17f) * size, length * (hot ? 1.25f : 1.5f)), SizeTo = new Vector2((hot ? 0.06f : 0.05f) * size, length * 1.2f),
                From = hot ? HotRed : Black, To = hot ? Red : Black, Cover = hot ? 0.1f : 0.9f,
            });

        /// <summary>A bullet meets a body.</summary>
        public void Prick(Vector3 at, Vector3 forward)
        {
            at += Random.insideUnitSphere * 0.25f;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = at, Roll = Random.Range(0f, 90f), SizeFrom = Vector2.one * 0.8f, SizeTo = Vector2.one * 0.15f, Life = 0.10f, From = Steel, To = HotRed, Cover = 0.1f,
            });
            for (int i = 0; i < 5; i++) Shard(at, -forward * Random.Range(2f, 6f) + Random.insideUnitSphere * 3f, 0f, hot: i < 2);
            Smoke(at, forward * 2f, 0.2f, 0.6f);
        }

        /// <summary>The line of sight of the rifle, drawn anew every frame.</summary>
        public void Laser(Vector3 from, Vector3 forward, float length, float width)
        {
            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Stretch = true, Position = from + forward * (length * 0.5f), Velocity = forward * 0.01f,
                SizeFrom = new Vector2(width, length * 1.1f), SizeTo = new Vector2(width, length * 1.1f), From = Red, To = Red, Cover = 0.1f,
            });
            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Position = from, SizeFrom = Vector2.one * (width * 5f), SizeTo = Vector2.one * (width * 5f), From = HotRed, To = HotRed, Cover = 0.1f,
            });
        }

        /// <summary>The shot at point blank: a cone of fire and splinters.</summary>
        public void Scatter(Vector3 at, Quaternion rotation, float reach, float angle)
        {
            Shock(at + rotation * Vector3.forward * 0.5f, rotation, 0.8f);
            for (int i = 0; i < 26; i++)
            {
                var way = rotation * Quaternion.Euler(Random.Range(-9f, 9f), Random.Range(-0.5f, 0.5f) * angle, 0f) * Vector3.forward;
                Shard(at, way * (reach * Random.Range(3.5f, 7f)), 0f, hot: i < 12);
                if (i % 3 == 0) Smoke(at, way * (reach * Random.Range(1.2f, 2.6f)), 0.35f, 1.1f);
            }
            for (int i = -2; i <= 2; i++)
            {
                var way = rotation * Quaternion.Euler(0f, i * angle * 0.22f, 0f) * Vector3.forward;
                for (int k = 0; k < 2; k++) Thread(at + way * (reach * 0.55f), way, reach * 0.9f, 1.4f, hot: k == 1);
            }
        }

        /// <summary>A thin wisp of the fog that never leaves him: it creeps up along the armour.</summary>
        public void Mist(Vector3 at, float size)
        {
            var c = Black;
            c.a = 0.30f;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Smoke, Position = at, Velocity = Vector3.up * Random.Range(0.25f, 0.6f) + Random.insideUnitSphere * 0.15f, Drag = 0.8f, Delay = 0f,
                SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 1.9f), Life = Random.Range(0.8f, 1.3f), Roll = Random.Range(0f, 360f), Spin = Random.Range(-40f, 40f), From = c, To = c, Cover = 1f,
            });
        }
    }
}