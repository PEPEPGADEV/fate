using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// G (Skill 3 and Skill 0 in game order): the draw, the chain of D three times, the thrust that stays in the target and
    /// the trigger that empties the drum. Five blows of the kit are five pieces of one clip.
    /// </summary>
    sealed partial class ValencinaFx
    {
        /// <summary>Size of the cross for the five blows.</summary>
        public static readonly float[] DisposalPower = { 1.15f, 1.3f, 1.8f, 1.55f, 2.2f };

        /// <summary>
        /// Clip times: where each piece is entered, where its blow lands, and the pose she waits in for the next press.
        /// The first piece is the pass; the draw before it runs from <see cref="DisposalDrawStart"/>.
        /// </summary>
        public static readonly float[] DisposalStart = { 0.66f, 1.50f, 2.70f, 3.80f, 4.617f }, DisposalHit = { 0.78f, 1.68f, 3.29f, 4.18f, 4.767f },
            DisposalHold = { 1.36f, 2.45f, 3.80f, 4.60f, 5.70f };
        public const float DisposalDrawStart = 0.10f;

        const float SpindleLength = 8.2f, FlatRingLength = 14f, BurstAhead = 2.0f, FarCrossAhead = 5.6f, ImpactAhead = 1.4f;

        static readonly SkillFxLayer.Ramp SpindleRamp = new SkillFxLayer.Ramp(Hdr(0xFFD9C8, 2.2f), Hdr(0xF79A94, 1.8f), Hdr(0xF05A58, 1.6f), Hdr(0xD02A28, 1.3f), Wine);
        static readonly AnimationCurve SpindleAge = Line(0f, 0f, 0.12f, 0.15f, 0.26f, 0.50f, 0.70f, 1f), SpindleOver = Line(0f, 0.55f, 0.70f, 1f), SpindleErode = Line(0f, 0f, 0.34f, 0.05f, 0.70f, 1f),
            TallAge = Line(0f, 0.05f, 0.12f, 0.30f, 0.30f, 0.70f, 0.75f, 1f), TallErode = Line(0f, 0f, 0.38f, 0.08f, 0.75f, 1f);

        // Heights of the lines that shake out of the shot (Skill 3 L127-144), one per two spent rounds.
        static readonly Vector2[] Needles = { new Vector2(0.22f, 1.62f), new Vector2(-0.30f, 0.78f), new Vector2(0.34f, 1.02f), new Vector2(-0.24f, 1.82f), new Vector2(0.10f, 0.62f) };

        static Mesh flatRingMesh, spindleMesh, tallRibMesh, sliverMesh;
        float drumShare;

        // The draw is no blow: never gold, though it is as bright as one, for it warns of the whole skill.
        static readonly Cue[] DisposalDraw =
        {
            new Cue(0.188f, fx => fx.Draw()),
        };

        static readonly Cue[][] Disposal =
        {
            new[]
            {
                new Cue(0.690f, fx => fx.Pass(false)),
                new Cue(0.691f, fx => fx.Powder(new Vector3(-0.05f, 1.10f, -0.30f), 1f)),
                new Cue(0.702f, fx => fx.Swing("g_saber_1", 1.1f, longest: Ring)),
                new Cue(0.712f, fx => fx.Swing("g_rapier_1", 0.9f, longest: Ring)),
                new Cue(0.867f, fx => fx.Slide("g_saber_1b")),
                new Cue(0.868f, fx => fx.Slide("g_rapier_1b")),
                new Cue(1.205f, fx => fx.Slide("g_saber_1c")),
                new Cue(1.206f, fx => fx.Slide("g_rapier_1c")),
            },
            new[]
            {
                new Cue(1.550f, fx => fx.PressPowder(new Vector3(-0.05f, 1.00f, -0.35f), 1.1f)),
                new Cue(1.613f, fx => fx.Swing("g_saber_2", 1.2f, longest: Ring)),
                new Cue(1.614f, fx => fx.Swing("g_rapier_2", 1f, longest: Ring)),
                new Cue(1.865f, fx => fx.Slide("g_saber_2b")),
                new Cue(1.866f, fx => fx.Slide("g_rapier_2b")),
                new Cue(2.233f, fx => fx.Slide("g_saber_2c")),
                new Cue(2.234f, fx => fx.Slide("g_rapier_2c")),
            },
            // The rest of the chain fits into the windup at twice the speed of the clip.
            new[]
            {
                new Cue(2.792f, fx => fx.Slide("g_saber_3a")),
                new Cue(2.793f, fx => fx.Slide("g_rapier_3a")),
                new Cue(3.040f, fx => fx.Pass(false)),
                new Cue(3.079f, fx => fx.Slide("g_saber_3b")),
                new Cue(3.180f, fx => fx.PressPowder(new Vector3(-0.05f, 0.95f, -0.35f), 1.4f)),
                new Cue(3.229f, fx => fx.Swing("g_saber_3", 1.6f, longest: Ring, hold: 0.16f, size: HeavySize)),
                new Cue(3.231f, fx => fx.Swing("g_rapier_3", 1.4f, longest: Ring, hold: 0.16f, size: HeavySize)),
                new Cue(3.690f, fx => fx.Slide("g_saber_3c")),
            },
            new[]
            {
                new Cue(4.040f, fx => fx.PressPowder(new Vector3(0f, 1.15f, 0.10f), 1.3f)),
                new Cue(4.083f, fx => fx.Swing("g_rapier_4", 1.2f, size: HeavySize)),
                new Cue(4.090f, fx => fx.Pass(true)),
                new Cue(4.140f, fx => fx.FlatRing()),
                new Cue(4.165f, fx => fx.Pierce(1.25f)),
                new Cue(4.166f, fx => fx.Ribs(3.4f, 180f)),
            },
        };

        static readonly Cue[] DisposalShot =
        {
            new Cue(4.768f, fx => fx.EmptyDrum()),
            new Cue(4.800f, fx => fx.BurstOnTarget()),
            new Cue(4.860f, fx => fx.FarCross()),
            // With the second beat of the bass (ValencinaAudio.DropDelay after the hit).
            new Cue(4.925f, fx => fx.Aftershock()),
        };

        /// <summary>G, the windup of the pass: one wheel of the saber as it leaves the scabbard.</summary>
        public void PlayDisposalDraw(ValencinaStrike strike)
        {
            layer.Detach(heroPosition, heroRotation);
            Begin(DisposalDraw, strike, false, DisposalDrawStart);
        }

        /// <summary>G, the pass and the three blows after it (1-4). The fifth has no windup of its own: only <see cref="PlayDisposalShot"/>.</summary>
        public void PlayDisposal(int strikeNumber, ValencinaStrike strike, bool spendsRound)
        {
            int i = Mathf.Clamp(strikeNumber, 1, 4) - 1;
            layer.Detach(heroPosition, heroRotation);
            Begin(Disposal[i], strike, spendsRound, DisposalStart[i]);
        }

        /// <summary>The blow landed, for the pass perhaps earlier than in the clip: what it has not drawn yet is shown at once, the rest of the chain goes on.</summary>
        public void LandDisposal(int strikeNumber, ValencinaStrike strike, bool spentRound)
        {
            int i = Mathf.Clamp(strikeNumber, 1, 4) - 1;
            Settle(strike, spentRound);
            Quake(ImpactAhead, 1f + 0.25f * i);
            if (cast != Disposal[i] || castTime > DisposalHit[i]) return;
            stepTime = 0f;
            castTime = DisposalHit[i];
            while (nextCue < cast.Length && cast[nextCue].Time <= castTime) cast[nextCue++].Run(this);
        }

        /// <summary>G, the trigger: the blade is in the target and the whole drum goes off. Without rounds only a short line shows.</summary>
        /// <param name="drum">Share of the drum the shot empties, 0 to 1: the size of the finale.</param>
        public void PlayDisposalShot(ValencinaStrike strike, float drum)
        {
            layer.Detach(heroPosition, heroRotation);
            drumShare = Mathf.Clamp01(drum);
            Begin(DisposalShot, strike, drum > 0f, DisposalHit[4]);
            castIsShot = true;
            hitScratch = false; // the floor line of the thrust already runs to the target
        }

        void Draw()
        {
            if (castStrike == ValencinaStrike.Golden) castStrike = ValencinaStrike.Normal;
            Swing("g_saber_0", 1.3f, longest: Ring);
            if (castStrike == ValencinaStrike.Overheat) return;
            // The glint on the bared blade and the star on the top of the wheel (L24-29).
            var hip = heroPosition + heroRotation * new Vector3(0f, 1.0f, 0.35f);
            layer.Emit(new SkillFxLayer.Sprite { Tile = Tile.Cross, Position = hip, SizeFrom = new Vector2(1.6f, 0.16f), SizeTo = new Vector2(3.2f, 0.07f), Life = 0.42f, From = Cream, To = Amber, Cover = 0.3f });
            Spark(hip, Vector3.zero, 0.9f, Cream, Gold);
            Spark(heroPosition + heroRotation * new Vector3(-0.2f, 2.9f, -0.1f), Vector3.zero, 1.1f, Cream, Gold, 0.10f);
        }

        /// <summary>The rapier round her, almost flat, running out into the line of the thrust, with the fire of the round inside (L88-100).</summary>
        void FlatRing()
        {
            var t = GetTrail("g_rapier_4", HeavySize);
            if (t == null) return;
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat;
            var ring = layer.Ribbon(flatRingMesh != null ? flatRingMesh : flatRingMesh = BuildFlatRing(), SkillFxLayer.Anchor.Hero, t.Erode.keys[t.Erode.length - 1].time);
            ring.PathLength = ring.TrailLength = FlatRingLength;
            ring.HeadSpeed = FlatRingLength / 0.05f;
            ring.HeadStops = true;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            ring.ShapeRect = new Vector4(0.10f, 0.93f, 0.10f, 0.885f);
            ring.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            ring.NoiseScale = new Vector4(0.30f, 0.9f, 0f, 0f);
            ring.Colors = RapierRamp;
            ring.AgeCurve = t.Age[(int)castStrike];
            ring.ErodeCurve = t.Erode;
            ring.Intensity = golden ? 1.2f : over ? 0.8f : 1f;
            ring.Cover = 0.85f;
            ring.Hold = golden ? 0.10f : 0.04f;
            if (!castSpendsRound) return;

            var fire = layer.Fire(SkillFxLayer.Anchor.Hero, 0.28f);
            fire.Position = new Vector3(0f, 1.05f, -0.5f);
            fire.Axis = Vector3.back;
            fire.SizeFrom = new Vector2(2.6f, 1.5f);
            fire.SizeTo = new Vector2(4.2f, 2.1f);
            Flames(fire, "LeiHeng/Fx_T_Shape_LineFlash_01", new Vector4(0.8f, 0.6f, -1.0f, 0f), new Vector4(0.6f, 0.5f, 0.4f, 0.08f));
            fire.AgeCurve = StreakAge;
            fire.ErodeCurve = StreakErode;
        }

        /// <summary>The line of the shot and everything it shakes loose: thin lines at other heights, a spindle of threads round both, tall ribs.</summary>
        void EmptyDrum()
        {
            float power = Mathf.Lerp(1.1f, 2f, drumShare);
            Shot(power, true);
            Quake(BurstAhead, 2f);
            if (!castSpendsRound) return;
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat;

            // All at once, or they would read as a flurry of stabs.
            if (sliverMesh == null) sliverMesh = BuildStrip("Valencina sliver", 5.4f, 0.22f, true, 0.35f, 0.5f);
            int lines = Mathf.CeilToInt(drumShare * Needles.Length);
            for (int i = 0; i < lines; i++)
            {
                var line = layer.Ribbon(sliverMesh, SkillFxLayer.Anchor.Hero, 0.34f);
                line.Position = new Vector3(Needles[i].x, Needles[i].y, -1.1f + (i * 0.37f) % 0.9f);
                line.PathLength = line.TrailLength = 5.4f;
                line.HeadSpeed = 5.4f / 0.04f;
                line.HeadStops = true;
                line.Colors = LineRamp;
                line.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
                line.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
                line.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                line.NoiseScale = new Vector4(0.35f, 0.8f, 0f, 0f);
                line.AgeCurve = over ? LineAge[2] : PlainShotAge;
                line.ErodeCurve = LineErode;
                line.Hold = 0.04f + i * 0.02f;
                line.Cover = 0.8f;
            }

            var spindle = layer.Ribbon(spindleMesh != null ? spindleMesh : spindleMesh = BuildSpindle(), SkillFxLayer.Anchor.World, 0.70f);
            spindle.Position = heroPosition;
            spindle.Rotation = heroRotation;
            spindle.PathLength = spindle.TrailLength = SpindleLength;
            spindle.HeadSpeed = SpindleLength / 0.09f;
            spindle.HeadStops = true;
            spindle.GrowTo = 0.10f;
            spindle.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            spindle.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            spindle.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            spindle.NoiseScale = new Vector4(0.25f, 0.6f, 0f, 0f);
            spindle.Colors = SpindleRamp;
            spindle.AgeCurve = over ? SpindleOver : SpindleAge;
            spindle.ErodeCurve = SpindleErode;
            spindle.Intensity = golden ? 1.15f : over ? 0.7f : 0.95f;
            spindle.Cover = 0.9f;

            var tall = layer.Ribbon(tallRibMesh != null ? tallRibMesh : tallRibMesh = BuildTallRibs(), SkillFxLayer.Anchor.World, 0.75f);
            tall.Position = heroPosition + heroRotation * new Vector3(0f, LineHeight, 1.3f);
            tall.Rotation = heroRotation;
            tall.PathLength = tall.TrailLength = TallLength;
            tall.HeadSpeed = TallLength / 0.08f;
            tall.HeadStops = true;
            tall.GrowTo = 0.35f;
            tall.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            tall.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            tall.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            tall.NoiseScale = new Vector4(0.3f, 0.7f, 0f, 0f);
            tall.Colors = CrescentRamp;
            tall.AgeCurve = TallAge;
            tall.ErodeCurve = TallErode;
            tall.Intensity = golden ? 1.1f : over ? 0.6f : 0.9f;
            tall.Cover = 0.85f;
        }

        /// <summary>The powder goes off inside the target, above and below the blade (L138).</summary>
        void BurstOnTarget()
        {
            if (!castSpendsRound) return;
            float size = Mathf.Lerp(0.8f, 1.7f, drumShare);
            for (int i = 0; i < 2; i++)
            {
                var ball = layer.Fire(SkillFxLayer.Anchor.World, 0.20f);
                ball.Position = heroPosition + heroRotation * new Vector3(0f, i == 0 ? 1.55f : 0.80f, BurstAhead + i * 0.25f);
                ball.Rotation = Quaternion.Euler(0f, 0f, i == 0 ? 70f : 110f);
                ball.SizeFrom = new Vector2(1.1f, 1.2f) * size;
                ball.SizeTo = new Vector2(2.1f, 2.3f) * size;
                Flames(ball, "LeiHeng/Fx_T_Shape_LineFlash_01", new Vector4(0.9f, 0.45f, 0.6f, 0f), new Vector4(0.35f, 0.5f, 0.35f, 0.06f));
                ball.AgeCurve = PuffAge;
                ball.ErodeCurve = PuffErode;
            }
            var at = heroPosition + heroRotation * new Vector3(0f, LineHeight, BurstAhead);
            var forward = heroRotation * Vector3.forward;
            bool over = castStrike == ValencinaStrike.Overheat;
            if (!over) Glow(at, 5.5f * size, 0.20f, 0f, Halo, HaloEnd);
            for (int i = 0; i < Mathf.RoundToInt(26 * size); i++)
                Shard(at, (forward * 1.2f + UnityEngine.Random.insideUnitSphere).normalized * UnityEngine.Random.Range(5f, 15f), over ? Coral : Cream, over ? Wine : Amber);
            for (int i = 0; i < Mathf.RoundToInt(16 * size); i++)
                Flake(at + UnityEngine.Random.insideUnitSphere * 0.5f, (forward * 1.8f + UnityEngine.Random.insideUnitSphere) * 3.2f, over);
            for (int i = 0; i < 5; i++)
                Smoke(at + forward * (i * 0.45f - 0.4f) - Vector3.up * 0.5f, Vector3.up * 0.9f + forward * 0.8f, 0.6f, 1.6f * size, 0.5f, 0.06f + i * 0.02f);
            layer.Flash(at, over ? new Color(1f, 0.34f, 0.26f) : new Color(1f, 0.70f, 0.34f), 16f * size, 9f, 0.28f);
        }

        /// <summary>The floor answers a blow: a ring that runs out over it, dust, stones under the heavy ones.</summary>
        void Quake(float ahead, float power)
        {
            bool over = castStrike == ValencinaStrike.Overheat;
            var forward = heroRotation * Vector3.forward;
            var at = heroPosition + forward * ahead;
            ShakeRing(at + Vector3.up * 0.12f, Vector3.up, 1f + power * 0.6f, over);
            int dust = Mathf.RoundToInt(5 * power);
            for (int i = 0; i < dust; i++)
            {
                var side = Quaternion.Euler(0f, 360f * i / dust, 0f) * forward;
                Smoke(at + side * 0.5f + Vector3.up * 0.15f, side * (1.6f + power) + Vector3.up * 0.4f, 0.45f, 0.9f + 0.4f * power, 0.45f);
            }
            if (power >= 1.5f) BreakGround(at, -forward);
        }

        /// <summary>The second detonation of the last shot: the fire comes back through the line and rises where the target stood.</summary>
        void Aftershock()
        {
            if (!castSpendsRound) return;
            bool over = castStrike == ValencinaStrike.Overheat;
            var forward = heroRotation * Vector3.forward;
            var ground = heroPosition + forward * (BurstAhead + 0.6f);
            var at = ground + Vector3.up * LineHeight;
            for (int i = 0; i < 3; i++)
            {
                var pillar = layer.Fire(SkillFxLayer.Anchor.World, 0.28f);
                pillar.Position = ground + forward * ((i - 1) * 0.8f) + Vector3.up * (i == 1 ? 1.5f : 1.0f);
                pillar.Axis = Vector3.up;
                pillar.SizeFrom = new Vector2(1.6f, 1.0f);
                pillar.SizeTo = new Vector2(i == 1 ? 5.0f : 3.4f, 1.8f);
                Flames(pillar, "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.55f, 0.8f, -1.6f, 0f), new Vector4(0.8f, 0.45f, 0.5f, 0.10f));
                pillar.AgeCurve = StreakAge;
                pillar.ErodeCurve = StreakErode;
                pillar.FadeIn = 0.03f;
            }
            Quake(BurstAhead + 0.6f, 3f);
            ShakeRing(at, forward, 2.4f, over);
            if (!over)
            {
                Glow(at, 11f, 0.24f, 0f, Halo, HaloEnd);
                Cross(at, 1.8f, 2.6f, 0.40f, 0.12f, Gold, Amber, 0f);
            }
            Cross(at, 2.4f, 4.6f, 0.26f, 0.60f, over ? Scarlet : Hdr(0xF8241F, 2.1f), over ? Wine : Scarlet, 0.03f);
            for (int i = 0; i < 40; i++)
                Shard(at, (UnityEngine.Random.insideUnitSphere + Vector3.up * 0.5f).normalized * UnityEngine.Random.Range(7f, 18f), over ? Coral : Cream, over ? Wine : Amber);
            for (int i = 0; i < 26; i++)
                Ember(ground + UnityEngine.Random.insideUnitSphere * 1.4f + Vector3.up * 0.8f, Vector3.up * UnityEngine.Random.Range(0.5f, 2.5f), UnityEngine.Random.Range(0f, 0.12f));
            layer.Flash(at, over ? new Color(1f, 0.34f, 0.26f) : new Color(1f, 0.70f, 0.34f), 14f, 14f, 0.40f);
        }

        /// <summary>The line runs on and crosses itself far ahead, where the target is thrown (L157-165).</summary>
        void FarCross()
        {
            if (!castSpendsRound) return;
            bool over = castStrike == ValencinaStrike.Overheat;
            var at = heroPosition + heroRotation * new Vector3(0f, LineHeight, FarCrossAhead);
            if (!over) Cross(at, 1.0f, 1.3f, 0.22f, 0.10f, Gold, Amber, 0f);
            Cross(at, 1.5f, 3.0f, 0.18f, 0.55f, over ? Scarlet : Hdr(0xF8241F, 2.1f), over ? Wine : Scarlet, 0.03f);
            for (int i = 0; i < (over ? 0 : 12); i++)
                Spark(at + UnityEngine.Random.insideUnitSphere * 1.2f, heroRotation * Vector3.forward * UnityEngine.Random.Range(0.5f, 2.5f), UnityEngine.Random.Range(0.3f, 0.75f), Cream, Amber, UnityEngine.Random.Range(0f, 0.06f));
        }

        // ------------------------------------------------------------------ meshes

        static Mesh BuildFlatRing()
        {
            const int n = 64;
            var inner = new Vector3[n]; var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f), a = Mathf.Lerp(25f, 360f, f) * Mathf.Deg2Rad;
                // Lower behind her, higher in front; the end leaves the circle along the blade.
                float run = Mathf.Clamp01((f - 0.86f) / 0.14f), radius = 2.15f;
                var radial = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var p = radial * radius + Vector3.up * (1.12f + 0.22f * Mathf.Cos(a)) + Vector3.forward * (run * run * 0.9f);
                float half = 0.19f * Mathf.Sqrt(Mathf.Clamp01(f / 0.25f) * Mathf.Clamp01((1f - f) / 0.12f)) + 0.015f;
                inner[i] = p - radial * half; outer[i] = p + radial * half;
            }
            Begin(out var v, out var uv, out var uv1, out var tris);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, FlatRingLength);
            return SkillFxLayer.BuildMesh("Valencina flat ring", v, uv, uv1, tris);
        }

        /// <summary>Threads that leave from behind her, swell round both fighters and meet far ahead. They lie on the shell of the spindle, so the near side always faces the camera.</summary>
        static Mesh BuildSpindle()
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            const int arcs = 12, n = 40;
            for (int k = 0; k < arcs; k++)
            {
                // Mostly above and at the sides: what goes under the line would be hidden by the floor.
                float a = Mathf.Lerp(-30f, 210f, k / (arcs - 1f)) * Mathf.Deg2Rad, reach = 1.15f + (k * 0.37f) % 0.45f, tail = -2.4f - (k * 0.53f) % 1.0f;
                float half = 0.055f + (k % 3) * 0.018f, twist = (k % 2 == 0 ? 0.5f : -0.4f);
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f), turn = a + twist * f;
                    float swell = Mathf.Lerp(0.55f, 0f, f) + 1.15f * Mathf.Sin(f * Mathf.PI) * (1f - 0.35f * f);
                    var radial = new Vector3(Mathf.Cos(turn) * 1.1f, Mathf.Sin(turn), 0f);
                    var p = radial * (reach * swell) + new Vector3(0f, LineHeight, Mathf.Lerp(tail, 4.9f, f));
                    p.y = Mathf.Max(p.y, 0.12f);
                    var across = new Vector3(-Mathf.Sin(turn), Mathf.Cos(turn), 0f) * (half * Mathf.Sqrt(Mathf.Clamp01(f / 0.15f)) + 0.01f);
                    inner[i] = p - across; outer[i] = p + across;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, SpindleLength, (k * 0.41f) % 1.1f);
            }
            return SkillFxLayer.BuildMesh("Valencina spindle", v, uv, uv1, tris);
        }

        const float TallLength = 5.6f;

        /// <summary>Broken hoops round the line of the shot, leaning back, that stay in the air long after it (L138-165).</summary>
        static Mesh BuildTallRibs()
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            Rib(-20f, 170f, 1.75f, 0.1f, 0.20f, 0f);
            Rib(200f, 15f, 1.95f, 1.0f, 0.18f, 0.3f);
            Rib(-15f, 155f, 1.50f, 1.8f, 0.15f, 0.6f);
            Rib(195f, 35f, 1.20f, 2.7f, 0.13f, 0.4f);
            return SkillFxLayer.BuildMesh("Valencina tall ribs", v, uv, uv1, tris);

            void Rib(float from, float to, float radius, float z, float width, float lag)
            {
                const int n = 40;
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f), a = Mathf.Lerp(from, to, f) * Mathf.Deg2Rad;
                    var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    var p = radial * radius + Vector3.forward * (z - 0.75f * Mathf.Sin(a));
                    float half = width * 0.5f * Mathf.Sqrt(Mathf.Clamp01(f / 0.35f) * Mathf.Clamp01((1f - f) / 0.35f)) + 0.012f;
                    var across = (radial * 0.5f + Vector3.forward * 0.87f) * half;
                    inner[i] = p - across; outer[i] = p + across;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, TallLength, lag);
            }
        }
    }
}
