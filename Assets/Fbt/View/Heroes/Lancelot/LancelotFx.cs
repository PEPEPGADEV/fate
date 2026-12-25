using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// Lancelot's effects: black matter with red veins, whatever the weapon is and whoever it was stolen from.
    /// One instance per drawn hero. Positions are metres, directions lie on the ground.
    /// </summary>
    // shortcut: a first working set for the playable stage, the final look is agreed with the user separately.
    sealed partial class LancelotFx : IDisposable
    {
        const string Atlas = "Valencina/valencina_sprites";
        const float ChestHeight = 1.15f;

        static readonly Color HotRed = Hdr(0xFF5A48, 2.6f), Red = Hdr(0xE0182C, 2.0f), Blood = Hdr(0x7C0A1C, 1.1f), Black = Hdr(0x14080C, 0.6f), Steel = Hdr(0xD8D4E8, 2.0f);
        static readonly SkillFxLayer.Ramp Dark = new SkillFxLayer.Ramp(HotRed, Red, Blood, Hdr(0x32060F, 0.8f), Black);
        static readonly SkillFxLayer.Ramp Bolt = new SkillFxLayer.Ramp(Hdr(0xFFD0C8, 3.2f), HotRed, Red, Blood, Black);
        // Every ramp made of these colours stays in this file: between the parts of a class the order of static fields is not defined.
        static readonly SkillFxLayer.Ramp Abyss = new SkillFxLayer.Ramp(HotRed, Blood, Hdr(0x32060F, 0.7f), Black, Black);
        static readonly SkillFxLayer.Ramp Magma = new SkillFxLayer.Ramp(HotRed, HotRed, Red, Blood, Black);
        static readonly SkillFxLayer.Ramp Pitch = new SkillFxLayer.Ramp(Hdr(0x32060F, 0.7f), Black, Black, Black, Black);

        static readonly AnimationCurve CutAge = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.14f, 0.35f), new Keyframe(0.40f, 1f));
        static readonly AnimationCurve CutErode = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.16f, 0.08f), new Keyframe(0.40f, 1f));

        static readonly Dictionary<(int radius, int angle, int side, int width), Mesh> arcs = new Dictionary<(int, int, int, int), Mesh>();
        static readonly Dictionary<(int length, bool jagged, int width), Mesh> lines = new Dictionary<(int, bool, int), Mesh>();

        /// <summary>What strikes: its kind and how big it is next to a sword (1).</summary>
        internal readonly struct Look
        {
            public readonly LancelotBlow Blow;
            public readonly float Size;

            public Look(LancelotBlow blow, float size)
            {
                Blow = blow;
                Size = size;
            }

            public bool IsBlunt => Blow == LancelotBlow.Crush || Blow == LancelotBlow.Fist;
        }

        // Metres from the lower to the upper edge of the drawn blow of a thing as big as a sword.
        static float SweepWidth(in Look look) => look.Size * (look.Blow switch { LancelotBlow.Crush => 0.95f, LancelotBlow.Fist => 0.6f, LancelotBlow.Pierce => 0.32f, _ => 0.62f });
        static float LanceWidth(in Look look) => look.Size * (look.Blow switch { LancelotBlow.Crush => 0.72f, LancelotBlow.Fist => 0.62f, LancelotBlow.Pierce => 0.18f, _ => 0.36f });

        // The middle of the stroke only: a ring has no thin ends.
        static readonly Vector4 Closed = new Vector4(0.50f, 0.54f, 0.10f, 0.885f);

        readonly SkillFxLayer layer;

        public LancelotFx(Transform parent) => layer = new SkillFxLayer("Lancelot FX", parent, Atlas);

        public void Clear() => layer.Clear();
        public void Cancel() => layer.FadeOut(0.1f);
        public void Dispose() => layer.Dispose();

        public void Step(float dt, Vector3 position, Quaternion rotation, Camera camera, bool dashing, bool visible)
        {
            layer.Riding = dashing;
            layer.Step(dt, position, rotation, camera, visible);
        }

        internal static void DisposeSharedAssets()
        {
            foreach (var m in arcs.Values) ViewRuntimeUtils.DestroySafe(m);
            foreach (var m in lines.Values) ViewRuntimeUtils.DestroySafe(m);
            arcs.Clear();
            lines.Clear();
            foreach (var m in zippers.Values) ViewRuntimeUtils.DestroySafe(m);
            zippers.Clear();
            foreach (var m in thorns.Values) ViewRuntimeUtils.DestroySafe(m);
            thorns.Clear();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif

        // ------------------------------------------------------------------ blows

        /// <summary>A sweep around the caster. <paramref name="side"/> is 1 when it runs from the right to the left, -1 back.</summary>
        public void Sweep(Vector3 position, Quaternion rotation, float radius, float angle, int side, bool heavy, in Look look)
        {
            float length = radius * angle * Mathf.Deg2Rad;
            // A blunt thing leaves one broad front with dust, an edge leaves two thin ones.
            for (int i = 0; i < (look.IsBlunt ? 1 : 2); i++)
            {
                var band = layer.Ribbon(Arc(radius, angle, side, Mathf.Min(SweepWidth(look), radius * 0.6f)), SkillFxLayer.Anchor.World, heavy ? 0.46f : 0.40f);
                band.Position = position + Vector3.up * (ChestHeight - i * 0.18f);
                band.Rotation = rotation * Quaternion.Euler(i == 0 ? 0f : 5f, 0f, i == 0 ? -4f * side : 6f * side);
                Paint(band, length, heavy ? 1.1f : 0.9f);
                band.HeadSpeed = length / 0.11f;
                band.Age = 0.06f; // the thing in hand is already past the middle of the arc when the blow counts
                band.TrailLength = length * (i == 0 ? 1.05f : 0.7f);
                band.GrowTo = i * 0.12f;
                band.Intensity *= i == 0 ? 1f : 0.6f;
            }
            var forward = rotation * Vector3.forward;
            for (int i = 0; i < (heavy ? 18 : 10); i++)
            {
                float a = Random.Range(-0.5f, 0.5f) * angle;
                var dir = rotation * Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Shard(position + Vector3.up * ChestHeight + dir * radius * Random.Range(0.7f, 1f), (dir + forward * 0.5f) * Random.Range(2f, 6f), 0.05f);
                if (look.IsBlunt) Smoke(position + Vector3.up * Random.Range(0.2f, 0.9f) + dir * radius * Random.Range(0.6f, 0.95f), dir * 2f, 0.3f * look.Size, 0.9f * look.Size);
            }
        }

        /// <summary>A straight cut from the caster: a thrust, a dash, or a red bolt.</summary>
        public void Lance(Vector3 from, Quaternion rotation, float length, float seconds, bool bolt, bool followsHero, in Look look)
        {
            float width = bolt ? 0.26f : LanceWidth(look);
            // A point draws a cross of two needles, a blade two flat cuts, a fist or a club one front of pushed air.
            for (int i = 0; i < (bolt ? 3 : look.IsBlunt ? 1 : 2); i++)
            {
                var band = layer.Ribbon(Line(length, bolt, width), SkillFxLayer.Anchor.World, seconds + 0.34f);
                band.Position = from + Vector3.up * (ChestHeight - i * (bolt ? 0.22f : width * 0.6f)) + rotation * Vector3.right * ((i - 0.5f) * (bolt ? 0.35f : look.IsBlunt ? 0f : width * 0.3f));
                band.Rotation = rotation * Quaternion.Euler(0f, 0f, i * (look.Blow == LancelotBlow.Pierce ? 90f : 40f));
                Paint(band, length, bolt ? 1.25f : 1f);
                if (bolt) band.Colors = Bolt;
                if (followsHero) { band.HeadAtHero = true; band.HeadAhead = 0.6f; band.Hold = seconds * 0.7f; }
                else { band.HeadSpeed = length / Mathf.Max(0.04f, seconds); band.HeadStops = true; }
            }
            var forward = rotation * Vector3.forward;
            for (int i = 0; i < (bolt ? 26 : 14); i++)
            {
                float f = Random.value;
                Shard(from + forward * (length * f) + Vector3.up * Random.Range(0.4f, 1.6f), forward * 3f + Random.insideUnitSphere * 3f, f * seconds, bolt);
            }
            if (bolt || !look.IsBlunt) return;
            for (int i = 0; i < 9; i++)
                Smoke(from + forward * (length * Random.value) + Vector3.up * Random.Range(0.6f, 1.4f), forward * 4f, 0.3f * look.Size, 0.8f * look.Size);
            if (!followsHero)
                for (int i = 1; i <= 2; i++) Shock(from + forward * (length * 0.45f * i) + Vector3.up * ChestHeight, rotation, 0.45f * i * look.Size);
        }

        // Pushed air: a ring that stands across the blow.
        void Shock(Vector3 at, Quaternion rotation, float radius)
        {
            var ring = layer.Ribbon(Arc(radius, 360f, 1, radius * 0.35f), SkillFxLayer.Anchor.World, 0.26f);
            ring.Position = at;
            ring.Rotation = rotation * Quaternion.Euler(90f, 0f, 0f);
            Paint(ring, radius * Mathf.PI * 2f, 0.9f);
            ring.TrailLength *= 10f;
            ring.ShapeRect = Closed;
            ring.HeadSpeed = 0f;
            ring.GrowTo = 0.6f;
        }

        /// <summary>A blow met a body.</summary>
        public void Hit(Vector3 at, Vector3 direction, float power, in Look look)
        {
            var point = at + Vector3.up * ChestHeight;
            power *= Mathf.Lerp(1f, look.Size, 0.6f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = point, SizeFrom = Vector2.one * (1.7f * power), SizeTo = Vector2.one * 0.3f, Life = 0.18f, From = HotRed, To = Red, Cover = 0.2f,
            });
            float lean = Random.Range(-30f, 30f);
            if (look.IsBlunt)
            {
                Shock(point - direction * 0.2f, Quaternion.LookRotation(direction), 0.75f * power);
                for (int i = 0; i < 7; i++) Smoke(point + Random.insideUnitSphere * 0.3f, (direction + Random.insideUnitSphere) * 2.5f, 0.35f * power, 1.1f * power);
            }
            else if (look.Blow == LancelotBlow.Pierce)
                // The point comes out behind the body.
                for (int i = 0; i < 10; i++) Shard(point + direction * (i * 0.12f), direction * Random.Range(8f, 14f) + Random.insideUnitSphere, 0f, hot: i < 3);
            else for (int i = 0; i < 2; i++)
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Cross, Position = point, Roll = lean + i * 85f, Life = 0.26f, From = i == 0 ? Black : Red, To = Blood, Cover = 1f,
                    SizeFrom = new Vector2(1.3f, 0.5f) * power, SizeTo = new Vector2(2.2f, 0.16f) * power,
                });
            for (int i = 0; i < 14 * power; i++) Shard(point, (direction + Random.insideUnitSphere) * Random.Range(3f, 9f), 0f);
            for (int i = 0; i < 8 * power; i++) Flake(point, (direction + Random.insideUnitSphere) * Random.Range(1.5f, 4f));
            layer.Flash(point, new Color(1f, 0.24f, 0.2f), 5f * power, 5f, 0.18f);
        }

        /// <summary>A heavy landing or a body thrown into a wall.</summary>
        public void Slam(Vector3 ground, float radius)
        {
            var ring = layer.Ribbon(Arc(radius, 360f, 1, Mathf.Min(0.9f, radius * 0.4f)), SkillFxLayer.Anchor.World, 0.42f);
            ring.Position = ground + Vector3.up * 0.10f;
            Paint(ring, radius * Mathf.PI * 2f, 1f);
            ring.TrailLength *= 10f; // one colour all around, without a seam
            ring.ErodeCurve = TornErode;
            ring.GrowTo = 0.25f;
            ring.ShapeRect = Closed;
            ring.HeadSpeed = 0f;
            for (int i = 0; i < 16; i++)
            {
                var dir = Quaternion.Euler(0f, i * 22.5f + Random.Range(-8f, 8f), 0f) * Vector3.forward;
                Smoke(ground + dir * (radius * 0.4f) + Vector3.up * 0.2f, dir * Random.Range(2f, 4f), 0.5f, 1.3f);
                Shard(ground + dir * 0.4f, dir * Random.Range(3f, 7f) + Vector3.up * Random.Range(2f, 5f), 0f);
            }
            layer.Flash(ground + Vector3.up * 0.6f, new Color(1f, 0.24f, 0.2f), 6f, 6f, 0.2f);
        }

        // ------------------------------------------------------------------ the weapon in hand

        /// <summary>Black matter runs over a thing that has just become his.</summary>
        public void Take(Vector3 hand, Vector3 source)
        {
            for (int i = 0; i < 18; i++)
            {
                var from = Vector3.Lerp(source, hand, Random.value) + Random.insideUnitSphere * 0.3f;
                Smoke(from, (hand - from) * 3f, 0.5f, 0.15f);
                Flake(from, (hand - from) * 3.5f + Random.insideUnitSphere);
            }
            Veins(hand, 10);
            layer.Flash(hand, new Color(1f, 0.18f, 0.18f), 4f, 4f, 0.25f);
        }

        /// <summary>The time is up: the thing falls apart.</summary>
        public void Crumble(Vector3 hand)
        {
            for (int i = 0; i < 16; i++) Flake(hand + Random.insideUnitSphere * 0.6f, Vector3.down + Random.insideUnitSphere * 1.4f);
            for (int i = 0; i < 5; i++) Smoke(hand + Random.insideUnitSphere * 0.4f, Vector3.up * 0.6f, 0.4f, 0.9f);
        }

        /// <summary>Red veins around the hand; more of them mean the weapon is about to go.</summary>
        public void Veins(Vector3 hand, int count)
        {
            for (int i = 0; i < count; i++) Shard(hand + Random.insideUnitSphere * 0.35f, Random.insideUnitSphere * 1.6f + Vector3.up, 0f);
        }

        /// <summary>A spark of the red light that runs along Arondight.</summary>
        public void Ember(Vector3 at, float size)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Position = at, SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 0.4f), Life = 0.07f, From = HotRed, To = Red, Cover = 0.15f,
            });
        }

        /// <summary>One puff of the thick black smoke that rises from a stolen weapon.</summary>
        public void Haze(Vector3 at, float size)
        {
            var c = Black;
            c.a = 0.75f;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Smoke, Position = at + Random.insideUnitSphere * (size * 0.2f), Velocity = Vector3.up * Random.Range(0.4f, 0.9f) + Random.insideUnitSphere * 0.25f,
                Drag = 1.5f, SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 2.2f), Life = Random.Range(0.5f, 0.8f),
                Roll = Random.Range(0f, 360f), Spin = Random.Range(-60f, 60f), From = c, To = c, Cover = 1f,
            });
        }

        /// <summary>A whole body goes up in black smoke: he takes a stolen shape, loses it, or it breaks at the end of its flight.</summary>
        public void Shroud(Vector3 center)
        {
            for (int i = 0; i < 16; i++)
            {
                var side = Random.insideUnitCircle * 0.4f;
                Haze(center + new Vector3(side.x, Random.Range(-0.85f, 0.75f), side.y), Random.Range(0.3f, 0.5f));
            }
            for (int i = 0; i < 12; i++) Flake(center + Random.insideUnitSphere * 0.7f, Vector3.up + Random.insideUnitSphere * 2f);
            for (int i = 0; i < 3; i++) Veins(center + Vector3.up * Random.Range(-0.6f, 0.6f), 5);
        }

        /// <summary>The stance of W: a dark half ring in front that shows the caught side.</summary>
        public void Guard(Vector3 position, Quaternion rotation, float angle, float seconds)
        {
            var band = layer.Ribbon(Arc(1.25f, angle, 1, 0.5f), SkillFxLayer.Anchor.Hero, seconds);
            band.Position = Vector3.up * ChestHeight;
            Paint(band, 1.25f * angle * Mathf.Deg2Rad, 0.9f);
            band.AgeCurve = AnimationCurve.Linear(0f, 0.15f, seconds, 0.7f);
            band.ErodeCurve = AnimationCurve.Linear(0f, 0f, seconds, 0.8f);
        }

        /// <summary>A skill met the stance.</summary>
        public void Clash(Vector3 position, Quaternion rotation, bool caught)
        {
            var point = position + rotation * Vector3.forward * 0.9f + Vector3.up * ChestHeight;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = point, SizeFrom = Vector2.one * (caught ? 3f : 1.8f), SizeTo = Vector2.one * 0.4f, Life = 0.25f, From = Steel, To = HotRed, Cover = 0.2f,
            });
            for (int i = 0; i < (caught ? 22 : 10); i++)
                Shard(point, Random.insideUnitSphere * Random.Range(4f, 10f), 0f, hot: true);
            layer.Flash(point, new Color(1f, 0.5f, 0.45f), caught ? 9f : 5f, 6f, 0.2f);
        }

        // ------------------------------------------------------------------ parts

        static void Paint(SkillFxLayer.Elem band, float length, float intensity)
        {
            band.PathLength = length;
            band.TrailLength = length;
            band.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            band.ShapeRect = new Vector4(0.10f, 0.93f, 0.10f, 0.885f);
            band.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            band.NoiseScale = new Vector4(0.35f, 0.9f, 0f, 0f);
            band.Colors = Dark;
            band.AgeCurve = CutAge;
            band.ErodeCurve = CutErode;
            band.Intensity = intensity;
            band.Cover = 0.95f;
        }

        void Shard(Vector3 at, Vector3 velocity, float delay, bool hot = false)
        {
            float length = Random.Range(0.18f, 0.45f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Stretch = true, Position = at, Velocity = velocity, Drag = 5f, Gravity = 2f, Delay = delay,
                SizeFrom = new Vector2(0.06f, length), SizeTo = new Vector2(0.03f, length * 0.4f), Life = Random.Range(0.18f, 0.40f),
                From = hot ? Steel : HotRed, To = Blood, Cover = 0.3f,
            });
        }

        void Flake(Vector3 at, Vector3 velocity)
        {
            float size = Random.Range(0.14f, 0.34f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = (Tile)((int)Tile.Flake0 + Random.Range(0, 4)), Position = at, Velocity = velocity, Drag = 3f, Gravity = 1.2f,
                SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 0.4f), Life = Random.Range(0.30f, 0.60f),
                Roll = Random.Range(0f, 360f), Spin = Random.Range(-240f, 240f), From = Random.value < 0.3f ? Red : Black, To = Black, Cover = 0.95f,
            });
        }

        void Smoke(Vector3 at, Vector3 velocity, float from, float to)
        {
            var c = Black;
            c.a = 0.55f;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Smoke, Position = at, Velocity = velocity, Drag = 2.5f, SizeFrom = Vector2.one * from, SizeTo = Vector2.one * to,
                Life = Random.Range(0.35f, 0.55f), Roll = Random.Range(0f, 360f), Spin = 40f, From = c, To = c, Cover = 1f,
            });
        }

        // ------------------------------------------------------------------ meshes

        static Mesh Arc(float radius, float angle, int side, float width)
        {
            var key = (Mathf.RoundToInt(radius * 100f), Mathf.RoundToInt(angle), side, Mathf.RoundToInt(width * 100f));
            if (arcs.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            const int n = 40;
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                var dir = Quaternion.Euler(0f, (0.5f - f) * angle * side, 0f) * Vector3.forward;
                outer[i] = dir * radius;
                inner[i] = dir * (radius - width);
            }
            return arcs[key] = Band($"Lancelot arc {key}", inner, outer, radius * angle * Mathf.Deg2Rad);
        }

        static Mesh Line(float length, bool jagged, float width)
        {
            length = Mathf.Max(0.25f, Mathf.Round(length * 4f) * 0.25f); // free distances share meshes
            var key = (Mathf.RoundToInt(length * 100f), jagged, Mathf.RoundToInt(width * 100f));
            if (lines.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            int n = jagged ? Mathf.Clamp(Mathf.RoundToInt(length * 2.2f), 8, 40) : 12;
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float half = width * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float shift = jagged && i > 0 && i < n - 1 ? 0.7f * (Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 437.58f, 1f) - 0.5f) : 0f;
                float z = length * i / (n - 1f);
                inner[i] = new Vector3(shift - half, 0f, z);
                outer[i] = new Vector3(shift + half, 0f, z);
            }
            return lines[key] = Band($"Lancelot line {key}", inner, outer, length);
        }

        static Mesh Band(string name, Vector3[] inner, Vector3[] outer, float length)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var tris = new List<int>();
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Color Hdr(int rgb, float brightness) => SkillFxLayer.Ramp.Hdr(rgb, brightness);
    }
}
