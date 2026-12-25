using UnityEngine;
using Random = UnityEngine.Random;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    // The signature moves that leave the hand.
    sealed partial class LancelotFx
    {
        const float TracerStep = 0.28f, TracerLife = 0.2f, MaxTracer = 16f;

        /// <summary>A weapon leaves the hand: a push of black smoke with red splinters.</summary>
        public void Release(Vector3 hand, Quaternion rotation)
        {
            var forward = rotation * Vector3.forward;
            Shock(hand + forward * 0.5f, rotation, 0.4f);
            for (int i = 0; i < 6; i++) Smoke(hand, forward * Random.Range(2f, 6f) + Random.insideUnitSphere, 0.3f, 0.8f);
            for (int i = 0; i < 12; i++) Shard(hand, forward * Random.Range(6f, 14f) + Random.insideUnitSphere * 1.5f, 0f, hot: i < 3);
        }

        /// <summary>The shot itself, in red instead of yellow.</summary>
        public void MuzzleFlash(Vector3 at, Quaternion rotation)
        {
            var forward = rotation * Vector3.forward;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = at, Roll = Random.Range(0f, 90f), SizeFrom = Vector2.one * 1.6f, SizeTo = Vector2.one * 0.3f, Life = 0.09f, From = Steel, To = HotRed, Cover = 0.1f,
            });
            Shock(at + forward * 0.35f, rotation, 0.32f);
            for (int i = 0; i < 9; i++) Shard(at, forward * Random.Range(8f, 18f) + Random.insideUnitSphere * 2.5f, 0f, hot: true);
            for (int i = 0; i < 6; i++) Smoke(at, forward * Random.Range(1f, 4f) + Vector3.up * 0.6f, 0.2f, 0.7f);
            layer.Flash(at, new Color(1f, 0.35f, 0.28f), 9f, 6f, 0.1f);
        }

        /// <summary>A piece of the way of a bullet: a hot thread in a black sleeve.</summary>
        public void Tracer(Vector3 from, Vector3 to)
        {
            var way = to - from;
            float length = way.magnitude;
            if (length < 0.02f || length > MaxTracer) return;
            var dir = way / length;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / TracerStep));
            float piece = length / count;
            for (int i = 0; i < count; i++)
            {
                var at = from + dir * (piece * (i + 0.5f));
                for (int k = 0; k < 2; k++)
                    layer.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = Tile.Dot, Position = at, Velocity = dir * 0.15f, Stretch = true, Life = k == 0 ? TracerLife * 1.5f : TracerLife,
                        SizeFrom = new Vector2(k == 0 ? 0.20f : 0.09f, piece * 2.4f), SizeTo = new Vector2(k == 0 ? 0.10f : 0.01f, piece * 2.4f),
                        From = k == 0 ? Black : HotRed, To = k == 0 ? Black : Red, Cover = k == 0 ? 1f : 0.1f,
                    });
            }
        }

        /// <summary>The bullet bounces.</summary>
        public void Spark(Vector3 at)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = at, Roll = Random.Range(0f, 90f), SizeFrom = Vector2.one * 1.5f, SizeTo = Vector2.one * 0.2f, Life = 0.16f, From = Steel, To = HotRed, Cover = 0.1f,
            });
            for (int i = 0; i < 14; i++) Shard(at, Random.insideUnitSphere * Random.Range(4f, 11f), 0f, hot: true);
            layer.Flash(at, new Color(1f, 0.35f, 0.28f), 6f, 5f, 0.14f);
        }

        /// <summary>The held one is torn from the place towards him.</summary>
        public void Yank(Vector3 victim, Vector3 hero)
        {
            var dir = hero - victim;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            var chest = victim + Vector3.up * ChestHeight;
            Shock(chest + dir * 0.3f, Quaternion.LookRotation(dir), 0.6f);
            for (int i = 0; i < 8; i++) Smoke(victim + Vector3.up * Random.Range(0.1f, 0.6f), dir * Random.Range(1f, 5f), 0.3f, 1f);
            for (int i = 0; i < 14; i++) Shard(chest, dir * Random.Range(5f, 13f) + Random.insideUnitSphere * 1.5f, 0f, hot: i < 4);
        }
    }
}