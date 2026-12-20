using System.Collections.Generic;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// The basic attack: a cut that shakes (Tremor) and the return that burns (Burn). Told apart by shape, not by light: the first
    /// leaves trembling lines around it, the second is torn into flames. No gold, stars or flash: those belong to the rhythm.
    /// </summary>
    sealed partial class ValencinaFx
    {
        const float BasicSize = 0.85f;

        static SkillFxLayer.Ramp EmberRamp => new SkillFxLayer.Ramp(Hdr(0xFF7028, 2.0f), Hdr(0xF85A24, 1.9f), Hdr(0xE03A1C, 1.6f), Hdr(0x8E2416, 0.9f), Hdr(0x2A1512, 0.5f));
        static SkillFxLayer.Ramp ShakeRamp => new SkillFxLayer.Ramp(Hdr(0xFB7A66, 1.9f), Hdr(0xF24A42, 1.7f), Hdr(0xD82A28, 1.35f), Hdr(0x9C2420, 0.9f), Wine);

        // Ages under 0.17 are white-hot in the shader and read as gold.
        static readonly AnimationCurve FlameErode = Line(0f, 0.24f, 0.16f, 0.32f, 0.30f, 0.58f, 0.46f, 1f), FringeErode = Line(0f, 0.46f, 0.14f, 0.50f, 0.30f, 0.70f, 0.46f, 1f), FlameAge = Line(0f, 0.18f, 0.14f, 0.34f, 0.30f, 0.66f, 0.46f, 1f),
            ShakeErode = Line(0f, 0f, 0.26f, 0.08f, 0.50f, 1f), ShakeAge = Line(0f, 0.18f, 0.22f, 0.45f, 0.50f, 1f),
            LanceErode = Line(0f, 0.05f, 0.20f, 0.22f, 0.46f, 1f), LickErode = Line(0f, 0.05f, 0.14f, 0.20f, 0.34f, 1f), LickAge = Line(0f, 0.20f, 0.14f, 0.45f, 0.34f, 0.95f);

        static readonly Dictionary<(string id, bool burns), Mesh> edges = new Dictionary<(string, bool), Mesh>();
        static Mesh shakeRing;

        // Cues open the baked sweeps of attack_1 and attack_2; the blows land at 0.28 and 0.48 in both.
        static readonly Cue[][] Basic =
        {
            new[] { new Cue(0.200f, fx => fx.BasicCut("a1_saber_1", false)), new Cue(0.425f, fx => fx.BasicCut("a1_saber_2", true)) },
            new[] { new Cue(0.230f, fx => fx.BasicCut("a2_saber_1", false)), new Cue(0.425f, fx => fx.BasicCut("a2_saber_2", true)) },
        };

        /// <summary>The whole attack, both cuts. If she walks off after the first, the second is not drawn.</summary>
        /// <param name="variant">0 for the clip attack_1, 1 for attack_2.</param>
        public void PlayBasic(int variant, bool overheated) => Begin(Basic[variant & 1], overheated ? ValencinaStrike.Overheat : ValencinaStrike.Normal, false);

        static readonly AnimationCurve Veil = Line(0f, 0.60f, 0.08f, 0.50f, 0.18f, 0.28f, 1f, 0.28f);

        // After a read: one piercing dash on the pass of Q2. The line of the rapier leads and burns, the saber above her shakes behind it.
        static readonly Cue[] ReadSlash =
        {
            new Cue(0f, fx => fx.Pass(false)),
            new Cue(1.180f, fx => fx.BasicCut("q2_saber", false, 1f, Veil)),
            new Cue(1.217f, fx => fx.BurningLine()),
        };

        /// <summary>Where the pass of Q2 is entered at rate 1, so that its thrust (1.23) meets the target, about 0.1 s before the dash ends.</summary>
        public static float ReadSlashStart(float dashSeconds) => Mathf.Clamp(1.233f - (dashSeconds - 0.105f), Q2Start, 1.233f);

        /// <summary>The basic attack after a read: call at the start of the dash.</summary>
        /// <param name="clipTime"><see cref="ReadSlashStart"/>, the same for the clip.</param>
        public void PlayReadSlash(bool overheated, float clipTime)
        {
            Begin(ReadSlash, overheated ? ValencinaStrike.Overheat : ValencinaStrike.Normal, false, clipTime);
            nextCue = 0; // the floor line starts with the dash, wherever that is in the clip
        }

        /// <summary>The thrust of Q2 with fire along it.</summary>
        void BurningLine()
        {
            Pierce(1.2f, false);
            var fire = layer.Fire(SkillFxLayer.Anchor.Hero, 0.46f);
            fire.Position = new Vector3(0f, LineHeight, 2.5f);
            fire.Axis = Vector3.forward;
            fire.SizeFrom = new Vector2(3.4f, 1.25f);
            fire.SizeTo = new Vector2(5.6f, 1.70f);
            Flames(fire, "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.55f, 0.8f, -1.6f, 0f), new Vector4(0.8f, 0.45f, 0.3f, 0.10f));
            fire.Colors = EmberRamp;
            fire.AgeCurve = FlameAge;
            fire.ErodeCurve = LanceErode;
            fire.FadeIn = 0.03f;
            var forward = heroRotation * Vector3.forward;
            for (int i = 0; i < 46; i++)
            {
                float along = UnityEngine.Random.Range(0.3f, 5.0f);
                var at = heroPosition + forward * along + Vector3.up * LineHeight + UnityEngine.Random.insideUnitSphere * 0.22f;
                if (i < 26) Flame(at, forward * 2.5f, along * 0.02f); else Ember(at, forward * 2f, along * 0.02f);
            }
        }

        /// <summary>The dash went through the target: both marks at once, and the wide wave of the Tremor Burst.</summary>
        public void HitReadSlash(Vector3 point, Vector3 direction, bool overheated)
        {
            HitBasic(point, direction, false, overheated);
            HitBasic(point, direction, true, overheated);
            ShakeRing(point, direction, 1.7f, overheated);
            var forward = heroRotation * Vector3.forward;
            for (int i = 0; i < 12; i++) Flake(point + UnityEngine.Random.insideUnitSphere * 0.4f, (forward * 1.6f + UnityEngine.Random.insideUnitSphere) * 4f, true);
        }

        void BasicCut(string id, bool burns, float size = BasicSize, AnimationCurve alpha = null)
        {
            var t = GetTrail(id, size);
            if (t == null) return;
            var sweep = t.Sweep;
            bool over = castStrike == ValencinaStrike.Overheat;
            float life = t.Erode.keys[t.Erode.length - 1].time, span = sweep.end - sweep.start;

            var band = layer.Ribbon(t.Band, SkillFxLayer.Anchor.Hero, burns ? 0.46f : life);
            // A steep cut is a thin line from behind her: lay it down towards the floor, where the camera sees its face.
            float tilt = Mathf.Abs(t.Normal.x) < 0.6f ? 0f : Mathf.Clamp(Mathf.Atan(-t.Normal.x / t.Normal.y), -32f * Mathf.Deg2Rad, 32f * Mathf.Deg2Rad);
            Follow(band, sweep, tilt);
            band.TrailLength = sweep.length * 1.1f;
            band.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            band.ShapeRect = new Vector4(0.10f, 0.93f, 0.10f, 0.885f);
            band.Noise = SkillFxLayer.Texture(burns ? Folder + "fx_t_noise_21_hw" : "LeiHeng/fx_t_noise_15_hw");
            band.NoiseScale = burns ? new Vector4(0.85f, 1.0f, 0f, 0f) : new Vector4(0.30f, 0.9f, 0f, 0f);
            band.ChevTex = SkillFxLayer.Texture(Folder + "FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            // The ribs of her blade cover the whole shaking cut; the burning one has none.
            band.Chev = burns ? Vector4.zero : new Vector4(1.45f, 0.5f, 1.3f, 0.75f);
            band.Colors = burns ? EmberRamp : SaberRamp;
            band.AgeCurve = over ? t.Age[(int)ValencinaStrike.Overheat] : burns ? FlameAge : t.Age[(int)ValencinaStrike.Normal];
            band.ErodeCurve = burns ? FlameErode : t.Erode;
            band.Intensity = over ? 0.7f : 0.9f;
            band.AlphaCurve = alpha;
            band.Cover = 0.92f;

            var edge = layer.Ribbon(Edge(t, burns), SkillFxLayer.Anchor.Hero, burns ? 0.46f : 0.50f);
            Follow(edge, sweep, tilt);
            edge.TrailLength = sweep.length * (burns ? 1f : 0.9f);
            edge.GrowTo = burns ? 0.10f : 0.16f;
            edge.Shape = SkillFxLayer.Texture(burns ? "LeiHeng/Fx_T_Shape_Slash_16" : "LeiHeng/Fx_T_Shape_Slash_01_hw");
            edge.ShapeRect = burns ? new Vector4(0.10f, 0.93f, 0.885f, 0.30f) : new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            edge.Noise = SkillFxLayer.Texture(Folder + (burns ? "fx_t_noise_21_hw" : "fx_t_noise_08"));
            edge.NoiseScale = burns ? new Vector4(1.50f, 0.45f, 0f, 0f) : new Vector4(0.25f, 0.5f, 0f, 0f);
            edge.Colors = burns ? EmberRamp : ShakeRamp;
            edge.AgeCurve = burns ? FlameAge : ShakeAge;
            edge.ErodeCurve = burns ? FringeErode : ShakeErode;
            edge.Intensity = over ? 0.6f : 0.95f;
            edge.Cover = 0.85f;

            for (int i = 0; i < (burns ? 34 : 10); i++)
            {
                float f = UnityEngine.Random.Range(0.2f, 1f), at = f * sweep.length;
                var tip = sweep.TipAt(at);
                var along = heroRotation * (sweep.TipAt(at + 0.15f) - sweep.TipAt(at - 0.15f)).normalized;
                var pos = heroPosition + heroRotation * Vector3.Lerp(tip, sweep.centre, UnityEngine.Random.Range(0f, 0.3f));
                if (burns && i < 16) Flame(heroPosition + heroRotation * Vector3.LerpUnclamped(tip, sweep.centre, UnityEngine.Random.Range(-0.12f, 0.25f)), along * 1.4f, f * span);
                else if (burns) Ember(pos, along * 1.8f, f * span);
                else Flake(pos, along * 1.6f, true, f * span);
            }
        }

        /// <summary>A confirmed cut: trembling rings around the target, or a lick of fire that climbs it.</summary>
        public void HitBasic(Vector3 point, Vector3 direction, bool burns, bool overheated)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
            Cross(point, 0.9f, 1.4f, 0.17f, 0.24f, overheated ? Scarlet : burns ? Hdr(0xF4602A, 1.9f) : Hdr(0xF8241F, 1.9f), overheated ? Wine : Scarlet, 0f);
            if (burns)
            {
                for (int i = 0; i < 3; i++)
                {
                    var lick = layer.Fire(SkillFxLayer.Anchor.World, 0.34f);
                    lick.Position = point + Quaternion.LookRotation(direction) * new Vector3((i - 1) * 0.30f, 0.05f + (i & 1) * 0.25f, 0f);
                    lick.Axis = (Vector3.up + Quaternion.LookRotation(direction) * Vector3.right * ((i - 1) * 0.25f)).normalized;
                    lick.SizeFrom = new Vector2(0.8f, 0.55f);
                    lick.SizeTo = new Vector2(i == 1 ? 1.9f : 1.4f, 0.60f);
                    Flames(lick, "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.6f, 0.8f, -1.6f, 0f), new Vector4(0.8f, 0.45f, 0.3f, 0.10f));
                    lick.Colors = EmberRamp;
                    lick.AgeCurve = LickAge;
                    lick.ErodeCurve = LickErode;
                    lick.FadeIn = 0.03f;
                }
                for (int i = 0; i < 10; i++) Ember(point + UnityEngine.Random.insideUnitSphere * 0.35f, direction * 1.2f, 0f);
                return;
            }
            ShakeRing(point, direction, 1f, overheated);
            for (int i = 0; i < 6; i++) Flake(point + UnityEngine.Random.insideUnitSphere * 0.3f, direction * 2f + UnityEngine.Random.insideUnitSphere * 2f, true);
        }

        void ShakeRing(Vector3 point, Vector3 direction, float power, bool overheated)
        {
            var ring = layer.Ribbon(shakeRing != null ? shakeRing : shakeRing = BuildShakeRing(), SkillFxLayer.Anchor.World, 0.50f);
            ring.Position = point;
            ring.Rotation = Quaternion.LookRotation(power > 1f ? -direction : direction);
            ring.PathLength = ring.TrailLength = RingLength;
            ring.GrowTo = 0.55f + (power - 1f) * 1.6f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            ring.ShapeRect = new Vector4(0.30f, 0.60f, 0.12f, 0.91f);
            ring.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            ring.NoiseScale = new Vector4(0.5f, 0.6f, 0f, 0f);
            ring.Colors = ShakeRamp;
            ring.AgeCurve = ShakeAge;
            ring.ErodeCurve = ShakeErode;
            ring.Intensity = overheated ? 0.6f : 0.95f;
            ring.Cover = 0.85f;
        }

        /// <summary>A tongue of fire torn off the blade: rises and darkens.</summary>
        void Flame(Vector3 at, Vector3 velocity, float delay)
        {
            float s = UnityEngine.Random.Range(0.28f, 0.52f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = (Tile)((int)Tile.Flake0 + UnityEngine.Random.Range(0, 4)), Position = at, Velocity = velocity + Vector3.up * UnityEngine.Random.Range(0.8f, 1.8f), Drag = 2.5f, Gravity = -1f, Delay = delay,
                SizeFrom = Vector2.one * s, SizeTo = Vector2.one * (s * 0.55f), Life = UnityEngine.Random.Range(0.22f, 0.42f),
                Roll = UnityEngine.Random.Range(0f, 360f), Spin = UnityEngine.Random.Range(-120f, 120f), From = Hdr(0xFF5C20, 1.8f), To = Hdr(0x8E1E14, 0.9f), Cover = 0.9f,
            });
        }

        /// <summary>A coal that floats up and goes out.</summary>
        void Ember(Vector3 at, Vector3 velocity, float delay)
        {
            float s = UnityEngine.Random.Range(0.07f, 0.13f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Position = at, Velocity = velocity + Vector3.up * UnityEngine.Random.Range(0.4f, 1.6f), Drag = 2.5f, Gravity = -1.6f, Delay = delay,
                SizeFrom = Vector2.one * s, SizeTo = Vector2.one * (s * 0.4f), Life = UnityEngine.Random.Range(0.30f, 0.60f),
                From = Hdr(0xFF8A3A, 2.2f), To = Hdr(0xB02A18, 1f), Cover = 0.4f,
            });
        }

        const float RingLength = 4.4f;

        /// <summary>What runs outside the tip: three trembling lines, or a fringe the noise tears into flames.</summary>
        static Mesh Edge(Trail t, bool burns)
        {
            var sweep = t.Sweep;
            var key = (sweep.id, burns);
            if (edges.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            int n = sweep.tips.Length;
            Begin(out var v, out var uv, out var uv1, out var tris);
            for (int a = 0; a < (burns ? 1 : 3); a++)
            {
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f), metres = f * sweep.length;
                    var rel = sweep.tips[i] - sweep.centre;
                    var dir = rel.normalized;
                    if (burns)
                    {
                        inner[i] = sweep.tips[i] - dir * 0.10f;
                        outer[i] = sweep.tips[i] + dir * 0.42f + Vector3.up * 0.50f;
                        continue;
                    }
                    // A plucked string: still at both ends, each next line shakes wider.
                    float wave = Mathf.Sin(metres * 11f + a * 2.1f) * Mathf.Sin(f * Mathf.PI) * (0.065f + a * 0.03f), half = 0.055f - a * 0.008f;
                    var mid = sweep.tips[i] + dir * (0.17f + a * 0.22f + wave);
                    inner[i] = mid - dir * half;
                    outer[i] = mid + dir * half;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, sweep.length, a * 0.5f, 1f - a * 0.14f);
            }
            return edges[key] = SkillFxLayer.BuildMesh(sweep.id + " edge", v, uv, uv1, tris);
        }

        /// <summary>Two flat trembling rings at chest height.</summary>
        static Mesh BuildShakeRing()
        {
            const int n = 97;
            Begin(out var v, out var uv, out var uv1, out var tris);
            for (int a = 0; a < 2; a++)
            {
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float angle = i / (n - 1f) * 2f * Mathf.PI, r = 0.66f + a * 0.28f + Mathf.Sin(angle * 11f + a * 1.6f) * 0.065f;
                    var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    inner[i] = dir * (r - 0.055f);
                    outer[i] = dir * (r + 0.055f);
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, RingLength);
            }
            return SkillFxLayer.BuildMesh("Valencina shake ring", v, uv, uv1, tris);
        }
    }
}
