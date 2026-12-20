using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// F (Skill 5 L29-114): two thrusts that stop in the target, each followed by a shot along the blade, and a heavy saber
    /// pass. The match plays them as separate pieces of one clip, so each piece is started on its own.
    /// </summary>
    sealed partial class ValencinaFx
    {
        /// <summary>Size of the cross for the two thrusts and the saber pass.</summary>
        public static readonly float[] BlastPower = { 1f, 1.15f, 1.4f };

        /// <summary>Clip times the pieces enter at: the dash of the first thrust, both triggers, the presses of the second thrust and of the saber.</summary>
        public const float Blast1Start = 0.17f, Shot1Start = 0.56f, Blast2Start = 0.98f, Shot2Start = 1.20f, Blast3Start = 1.69f;

        // The line of the shot is half as long again as the thrust of Q2.
        const float ShotFrom = 0.45f, ShotLength = 4.95f, DryLength = 2.8f, ShotStretch = 1.5f;

        // Every shot spends a round, so gold here means only the rhythm zone: a plain one starts with coral.
        static readonly AnimationCurve PlainShotAge = Line(0f, 0.46f, 0.10f, 0.56f, 0.22f, 0.76f, 0.34f, 1f);

        static Mesh shotMesh, dryMesh, shotThreads;

        static readonly Cue[] Blast1 =
        {
            new Cue(0.170f, fx => fx.Pass(false)),
            new Cue(0.171f, fx => fx.Powder(new Vector3(-0.05f, 1.10f, -0.30f), 1f)),
            new Cue(0.172f, fx => fx.Swing("f_rapier_1", 0.5f, Faint, 18f)),
            new Cue(0.185f, fx => fx.Swing("f_saber_1", 0.8f, Faint, 18f)),
        };

        // After the shot she slides side-on and the saber comes down to the floor: nothing in the kit, so dimmer.
        static readonly Cue[] Shot1 =
        {
            new Cue(0.595f, fx => fx.Shot(1f, false)),
            new Cue(0.805f, fx => fx.Slide("f_saber_2")),
        };

        static readonly Cue[] Blast2 =
        {
            new Cue(1.068f, fx => fx.Swing("f_saber_3", 0.9f, Faint, 18f)),
            new Cue(1.122f, fx => fx.Pass(false)),
            new Cue(1.123f, fx => fx.Powder(new Vector3(-0.05f, 1.00f, -0.35f), 1f)),
        };

        static readonly Cue[] Shot2 =
        {
            new Cue(1.201f, fx => fx.Shot(1.2f, true)),
            new Cue(1.455f, fx => fx.Slide("f_saber_4")),
        };

        // This piece runs half as fast again as the clip, hence the longer hold than in D.
        static readonly Cue[] Blast3 =
        {
            new Cue(1.702f, fx => fx.Slide("f_saber_5")),
            new Cue(2.001f, fx => fx.Pass(false)),
            new Cue(2.003f, fx => fx.PressPowder(new Vector3(-0.05f, 0.95f, -0.35f), 1.15f)),
            new Cue(2.088f, fx => fx.Swing("f_saber_6", 1.4f, longest: Ring, hold: 0.16f, size: HeavySize)),
            new Cue(2.090f, fx => fx.Swing("f_rapier_6", 1.2f, hold: 0.16f, size: HeavySize)),
        };

        /// <summary>F, a thrust or the saber pass (1-3). Call before she turns: what is already cut stays where it was.</summary>
        public void PlayBlast(int strikeNumber, ValencinaStrike strike, bool spendsRound)
        {
            layer.Detach(heroPosition, heroRotation);
            if (strikeNumber <= 1) Begin(Blast1, strike, spendsRound, Blast1Start);
            else if (strikeNumber == 2) Begin(Blast2, strike, spendsRound, Blast2Start);
            else Begin(Blast3, strike, spendsRound, Blast3Start);
        }

        /// <summary>F, the trigger pulled in the target (1-2), on the confirmed hit. Without a round only a short line shows.</summary>
        public void PlayBlastShot(int strikeNumber, ValencinaStrike strike, bool spentRound)
        {
            Begin(strikeNumber <= 1 ? Shot1 : Shot2, strike, spentRound, strikeNumber <= 1 ? Shot1Start : Shot2Start);
            castIsShot = true;
            hitScratch = false; // the floor line of the dash already runs to the target
        }

        /// <summary>The saber goes round between the blows: never gold, so that it does not read as one.</summary>
        void Slide(string sweep)
        {
            var strike = castStrike;
            if (strike == ValencinaStrike.Golden) castStrike = ValencinaStrike.Normal;
            Swing(sweep, 0.4f, Windup);
            castStrike = strike;
        }

        /// <summary>The shot: a line that stands out of the rapier, fire at the hilt, threads and ribs behind the target, on the heavy one a furrow with stones.</summary>
        void Shot(float power, bool heavy, bool muzzle = true)
        {
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat, dry = !castSpendsRound;
            float length = dry ? DryLength : ShotLength;
            var mesh = dry
                ? dryMesh != null ? dryMesh : dryMesh = BuildStrip("Valencina dry line", DryLength, 0.34f, true, 0.10f, 0.6f)
                : shotMesh != null ? shotMesh : shotMesh = BuildStrip("Valencina shot line", ShotLength, 0.85f, true, 0.05f, 0.6f);
            var line = layer.Ribbon(mesh, SkillFxLayer.Anchor.Hero, 0.34f);
            line.Position = new Vector3(-0.03f, LineHeight, ShotFrom);
            line.PathLength = line.TrailLength = length;
            line.HeadSpeed = length / 0.035f;
            line.HeadStops = true;
            line.Colors = LineRamp;
            line.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
            line.ShapeRect = new Vector4(0.40f, 0.92f, 0.12f, 0.92f); // the solid part of the stroke: the line is bright from the hilt on
            line.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            line.NoiseScale = new Vector4(0.30f, 0.7f, 0f, 0f);
            line.AgeCurve = dry ? LineAge[2] : golden || over ? LineAge[(int)castStrike] : PlainShotAge;
            line.ErodeCurve = LineErode;
            line.Hold = golden ? 0.12f : dry ? 0f : 0.06f;
            line.Intensity = golden ? 1.25f : over ? 0.9f : dry ? 1f : 1.1f;
            line.Cover = 0.85f;
            if (dry) return;

            if (muzzle) Muzzle(new Vector3(-0.03f, LineHeight, ShotFrom + 0.50f), power);
            LineGlow(ShotFrom, ShotFrom + ShotLength, 1.25f);
            Threads(shotThreads != null ? shotThreads : shotThreads = BuildThreads(ShotStretch), ThreadLength * ShotStretch, golden);
            Ribs(2.9f, 0f);
            if (heavy) Ribs(3.7f, 180f);
            Splinters(1.6f, ShotFrom + ShotLength, golden ? 30 : over ? 9 : 18, golden ? 18 : 14, power);
            if (heavy) BreakGround(heroPosition + heroRotation * new Vector3(0f, 0f, 1.9f), heroRotation * Vector3.forward);
        }

        /// <summary>Fire at the hilt that runs out along the blade.</summary>
        void Muzzle(Vector3 local, float power)
        {
            var ball = layer.Fire(SkillFxLayer.Anchor.Hero, 0.16f);
            ball.Position = local;
            ball.Rotation = Quaternion.Euler(0f, 0f, 90f);
            ball.SizeFrom = new Vector2(0.95f, 1.0f) * power;
            ball.SizeTo = new Vector2(1.7f, 1.75f) * power;
            Flames(ball, "LeiHeng/Fx_T_Shape_LineFlash_01", new Vector4(0.9f, 0.45f, 0.6f, 0f), new Vector4(0.35f, 0.5f, 0.35f, 0.06f));
            ball.AgeCurve = PuffAge;
            ball.ErodeCurve = PuffErode;

            var jet = layer.Fire(SkillFxLayer.Anchor.Hero, 0.28f);
            jet.Position = local + new Vector3(0f, 0f, 0.95f);
            jet.Axis = Vector3.forward;
            jet.SizeFrom = new Vector2(2.0f, 0.75f) * power;
            jet.SizeTo = new Vector2(3.8f, 1.05f) * power;
            Flames(jet, "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.55f, 0.8f, -1.6f, 0f), new Vector4(0.8f, 0.45f, 0.5f, 0.10f));
            jet.AgeCurve = StreakAge;
            jet.ErodeCurve = StreakErode;

            var world = heroPosition + heroRotation * local;
            if (castStrike == ValencinaStrike.Overheat)
                for (int i = 0; i < 2; i++) Smoke(world + heroRotation * Vector3.forward * (0.4f + i * 0.7f), Vector3.up * 0.7f, 0.35f, 0.8f, 0.45f, i * 0.05f);
            layer.Flash(world + heroRotation * Vector3.forward * 0.6f, new Color(1f, 0.68f, 0.32f), 10f * power, 7f, 0.20f);
        }
    }
}