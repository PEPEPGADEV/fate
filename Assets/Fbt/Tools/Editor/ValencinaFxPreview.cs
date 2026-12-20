using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fbt.Tools
{
    /// <summary>
    /// Valencina's skill effects on her clips without a match: bakes blade paths and plays a skill in the open scene
    /// under the game camera. Objects are never saved into the scene.
    /// </summary>
    public sealed class ValencinaFxPreview : EditorWindow
    {
        /// <summary>Golden strikes in a row for <see cref="Render"/>.</summary>
        public static int Streak;

        const string ModelPath = "Assets/Art/Heroes/valencina/valencina.fbx";
        const string SkillsPath = "Assets/Art/Heroes/valencina/valencina_skills.fbx";
        const string DummyPath = "Assets/Art/Heroes/lei_heng/lei_heng.fbx";
        const string PathsAsset = "Assets/Fbt/View/Resources/Vfx/Valencina/blade_paths.asset";
        // Blade tips on the +Z axis of the sword bones, in bone units.
        const float TipZ = 0.0147f, RootZ = 0.003f;

        // floor lifts the path of a blade that scrapes the ground, or the trail would hide under it.
        // rounding: smoothing passes, more where a wheel breaks into a low cut within one or two keys.
        static readonly (string id, string clip, string bone, float start, float end, float floor, int rounding)[] Sweeps =
        {
            ("q1_saber_1", "skill_1_q1", "Sword_2", 0.195f, 0.288f, -9f, 1),
            ("q1_rapier_1", "skill_1_q1", "Sword_1", 0.213f, 0.288f, -9f, 1),
            ("q1_saber_2", "skill_1_q1", "Sword_2", 0.432f, 0.602f, -9f, 1),
            ("q1_rapier_2", "skill_1_q1", "Sword_1", 0.437f, 0.612f, -9f, 1),
            ("q2_saber", "skill_1_q2", "Sword_2", 1.180f, 1.283f, -9f, 1),
            ("w_rapier_1", "skill_2_w", "Sword_1", 0.250f, 0.362f, 0.08f, 1),
            ("w_saber_1", "skill_2_w", "Sword_2", 0.262f, 0.367f, 0.08f, 1),
            ("w_saber_2", "skill_2_w", "Sword_2", 0.633f, 0.783f, 0.08f, 1),
            ("w_rapier_2", "skill_2_w", "Sword_1", 0.650f, 0.787f, 0.08f, 1),
            ("w_saber_3", "skill_2_w", "Sword_2", 1.233f, 1.333f, 0.08f, 1),
            ("d_saber_1", "skill_3_d", "Sword_2", 0.217f, 0.340f, 0.08f, 1),
            ("d_rapier_1", "skill_3_d", "Sword_1", 0.225f, 0.340f, 0.08f, 1),
            ("d_saber_2a", "skill_3_d", "Sword_2", 0.640f, 0.705f, 0.08f, 1),
            ("d_saber_2", "skill_3_d", "Sword_2", 0.737f, 0.833f, 0.08f, 4),
            ("d_rapier_2", "skill_3_d", "Sword_1", 0.740f, 0.833f, 0.08f, 4),
            ("d_rapier_3", "skill_3_d", "Sword_1", 1.055f, 1.190f, 0.08f, 1),
            ("d_saber_3", "skill_3_d", "Sword_2", 1.083f, 1.203f, 0.08f, 1),
            ("d_saber_4a", "skill_3_d", "Sword_2", 1.840f, 1.885f, 0.08f, 1),
            ("d_saber_4", "skill_3_d", "Sword_2", 1.937f, 2.033f, 0.08f, 4),
            ("d_rapier_4", "skill_3_d", "Sword_1", 1.940f, 2.033f, 0.08f, 4),
            ("f_rapier_1", "skill_4_f", "Sword_1", 0.172f, 0.232f, 0.08f, 1),
            ("f_saber_1", "skill_4_f", "Sword_2", 0.185f, 0.272f, 0.08f, 1),
            ("f_saber_2", "skill_4_f", "Sword_2", 0.805f, 0.905f, 0.08f, 1),
            ("f_saber_3", "skill_4_f", "Sword_2", 1.068f, 1.162f, 0.08f, 1),
            ("f_saber_4", "skill_4_f", "Sword_2", 1.455f, 1.550f, 0.08f, 1),
            ("f_saber_5", "skill_4_f", "Sword_2", 1.702f, 1.862f, 0.08f, 2),
            ("f_saber_6", "skill_4_f", "Sword_2", 2.088f, 2.190f, 0.08f, 7),
            ("f_rapier_6", "skill_4_f", "Sword_1", 2.090f, 2.190f, 0.08f, 5),
            ("r_rapier_1", "skill_5_r", "Sword_1", 0.172f, 0.232f, 0.08f, 1),
            ("r_saber_1a", "skill_5_r", "Sword_2", 0.183f, 0.262f, 0.08f, 1),
            ("r_saber_1", "skill_5_r", "Sword_2", 0.268f, 0.367f, 0.08f, 4),
            ("r_saber_2", "skill_5_r", "Sword_2", 0.538f, 0.625f, 0.08f, 1),
            ("r_saber_3a", "skill_5_r", "Sword_2", 1.684f, 1.785f, 0.08f, 2),
            ("r_rapier_3a", "skill_5_r", "Sword_1", 1.686f, 1.785f, 0.08f, 2),
            ("r_saber_3b", "skill_5_r", "Sword_2", 1.840f, 1.905f, 0.08f, 1),
            ("r_saber_3", "skill_5_r", "Sword_2", 1.937f, 2.033f, 0.08f, 5),
            ("r_rapier_3", "skill_5_r", "Sword_1", 1.940f, 2.033f, 0.08f, 5),
            ("r_saber_4a", "skill_5_r", "Sword_2", 2.217f, 2.375f, 0.08f, 2),
            ("r_rapier_4a", "skill_5_r", "Sword_1", 2.256f, 2.385f, 0.08f, 2),
            ("r_saber_4b", "skill_5_r", "Sword_2", 2.565f, 2.735f, 0.08f, 2),
            ("r_rapier_4b", "skill_5_r", "Sword_1", 2.585f, 2.735f, 0.08f, 2),
            ("r_saber_4c", "skill_5_r", "Sword_2", 2.937f, 3.035f, 0.08f, 2),
            ("r_saber_4", "skill_5_r", "Sword_2", 3.087f, 3.185f, 0.08f, 7),
            ("r_rapier_4", "skill_5_r", "Sword_1", 3.090f, 3.185f, 0.08f, 5),
            ("g_saber_0", "skill_6_g", "Sword_2", 0.188f, 0.279f, 0.08f, 2),
            ("g_saber_1", "skill_6_g", "Sword_2", 0.700f, 0.800f, 0.08f, 1),
            ("g_rapier_1", "skill_6_g", "Sword_1", 0.710f, 0.808f, 0.08f, 1),
            ("g_saber_1b", "skill_6_g", "Sword_2", 0.867f, 0.958f, 0.08f, 2),
            ("g_rapier_1b", "skill_6_g", "Sword_1", 0.867f, 0.971f, 0.08f, 2),
            ("g_saber_1c", "skill_6_g", "Sword_2", 1.205f, 1.313f, 0.08f, 2),
            ("g_rapier_1c", "skill_6_g", "Sword_1", 1.180f, 1.292f, 0.08f, 2),
            ("g_saber_2", "skill_6_g", "Sword_2", 1.613f, 1.725f, 0.08f, 1),
            ("g_rapier_2", "skill_6_g", "Sword_1", 1.613f, 1.713f, 0.08f, 1),
            ("g_saber_2b", "skill_6_g", "Sword_2", 1.865f, 1.971f, 0.08f, 2),
            ("g_rapier_2b", "skill_6_g", "Sword_1", 1.866f, 1.971f, 0.08f, 2),
            ("g_saber_2c", "skill_6_g", "Sword_2", 2.233f, 2.338f, 0.08f, 2),
            ("g_rapier_2c", "skill_6_g", "Sword_1", 2.210f, 2.321f, 0.08f, 2),
            ("g_saber_3a", "skill_6_g", "Sword_2", 2.792f, 2.892f, 0.08f, 2),
            ("g_rapier_3a", "skill_6_g", "Sword_1", 2.790f, 2.896f, 0.08f, 2),
            ("g_saber_3b", "skill_6_g", "Sword_2", 3.079f, 3.200f, 0.08f, 2),
            ("g_saber_3", "skill_6_g", "Sword_2", 3.229f, 3.345f, 0.08f, 4),
            ("g_rapier_3", "skill_6_g", "Sword_1", 3.231f, 3.345f, 0.08f, 4),
            ("g_saber_3c", "skill_6_g", "Sword_2", 3.690f, 3.805f, 0.08f, 2),
            ("g_rapier_4", "skill_6_g", "Sword_1", 4.083f, 4.171f, 0.08f, 2),
            ("a1_saber_1", "attack_1", "Sword_2", 0.200f, 0.333f, 0.08f, 2),
            ("a1_saber_2", "attack_1", "Sword_2", 0.425f, 0.545f, 0.08f, 2),
            ("a2_saber_1", "attack_2", "Sword_2", 0.230f, 0.340f, 0.08f, 2),
            ("a2_saber_2", "attack_2", "Sword_2", 0.425f, 0.545f, 0.08f, 2),
        };

        /// <summary>A skill as the match plays it: the used part of the clip, its rate, the caster's path and the hits (clip seconds).</summary>
        struct Skill
        {
            public string Clip;
            public float From, To, Rate, MoveFrom, MoveTo, MoveMeters, Target, Focus;
            public bool Dash;
            /// <summary>A second pass back through the target: the moment of the press, when she turns, and the run.</summary>
            public float ReturnAt, ReturnFrom, ReturnTo;
            public Action<ValencinaFx, ValencinaStrike> PlayReturn;
            /// <summary>A skill posed by stages: match time to clip time, to metres along the first direction and to the turn in degrees.</summary>
            public Func<float, float> ClipAt, MetersAt, TurnAt;
            /// <summary>Moments of the presses; gold belongs to them.</summary>
            public float[] Presses, Power;
            /// <summary>A skill of separate pieces: what starts when, the rate of the effect clock, the pushed target, and how far behind the spot it begins.</summary>
            public (float at, Action<ValencinaFx, ValencinaStrike, bool> run)[] Steps;
            public Func<float, float> RateAt, TargetAt;
            /// <summary>Rhythm scales: when each starts, where its golden zone begins, and when a press ends it.</summary>
            public (float start, float zone, float press)[] Rhythm;
            public float Back;
            /// <summary>The side camera runs along with her: the skill is longer than its frame.</summary>
            public bool SideFollows;
            public float[] Hits;
            public Action<ValencinaFx, ValencinaStrike> Play;
            /// <summary>Hits drawn by their own method: the point, the direction and the number of the hit.</summary>
            public Action<ValencinaFx, Vector3, Vector3, int> HitBy;
            /// <summary>A counter-hit in place of the first blow.</summary>
            public ClashOutcome? Counter;
            public bool Overload;
            /// <summary>Her resources over the match time, and how long the mark of the hunt has left.</summary>
            public Func<float, ValencinaMood> MoodAt;
            public Func<float, float> HuntAt, IncisionAt;
        }

        static ValencinaMood Mood(int eye, int future, bool overheated = false) =>
            new ValencinaMood(future / 10f, future >= ValencinaMood.HotStacks, !overheated && future >= 10, overheated, ValencinaMood.AuraOf(future));

        static Skill Countered(ClashOutcome outcome, bool overload) => new Skill
        {
            Clip = "skill_1_q1", To = 1.2f, Rate = 1f, MoveFrom = 0.15f, MoveTo = 0.25f, MoveMeters = 1.2f, Target = 3.2f, Focus = 1.2f, Counter = outcome, Overload = overload,
            Hits = outcome == ClashOutcome.Won ? new[] { 0.233f, 0.483f } : new[] { 0.233f }, Play = (fx, s) => fx.PlayQ1(s, s != ValencinaStrike.Normal), MoodAt = t => overload ? Mood(30, 10) : Mood(30, 4),
        };

        static readonly Skill[] Skills =
        {
            new Skill
            {
                Clip = "skill_1_q1", To = 1.2f, Rate = 1f, MoveFrom = 0.15f, MoveTo = 0.25f, MoveMeters = 1.2f, Target = 2.7f, Focus = 1.2f,
                Hits = new[] { 0.233f, 0.483f }, Play = (fx, s) => fx.PlayQ1(s, s != ValencinaStrike.Normal),
            },
            new Skill
            {
                // cast 0.15 s, pass 350 u at 1800 u/s, the thrust lands a third of the way in
                Clip = "skill_1_q2", From = 0.92f, To = 2.2f, Rate = 1.443f, MoveFrom = 1.136f, MoveTo = 1.417f, MoveMeters = 3.5f, Target = 2.6f, Focus = 2.2f, Dash = true,
                Hits = new[] { 1.233f }, Play = (fx, s) => fx.PlayQ2(s, s != ValencinaStrike.Normal),
            },
            new Skill
            {
                // two passes of 450 u at 1800 u/s; the round and the rhythm belong to the second one
                Clip = "skill_2_w", To = 2.1f, Rate = 1f, MoveFrom = 0.53f, MoveTo = 0.78f, MoveMeters = 4.5f, Target = 2.6f, Focus = 2.2f, Dash = true,
                ReturnAt = ValencinaFx.WReturnStart, ReturnFrom = 1.205f, ReturnTo = 1.455f, Hits = new[] { 0.675f, 1.300f },
                Play = (fx, s) => fx.PlayW(s, s != ValencinaStrike.Normal), PlayReturn = (fx, s) => fx.PlayWReturn(s, s != ValencinaStrike.Normal),
            },
            new Skill
            {
                // Lunge 400 u at 1400 u/s through the target, a turn back, then blows 0.14 / 0.14 / 0.2 s after presses in the golden zones.
                // The same clip pieces as ValencinaLoadoutView poses.
                Clip = "skill_3_d", To = 3.1f, Rate = 1f, Target = 2.6f, Focus = 2.2f,
                ClipAt = t => t < 0.286f ? Mathf.Lerp(0.20f, 0.34f, t / 0.286f) : t < 0.64f ? 0.34f
                    : t < 0.78f ? Mathf.Lerp(0.60f, 0.79f, (t - 0.64f) / 0.14f) : t < 1.23f ? Out(0.79f, 0.88f, t - 0.78f)
                    : t < 1.37f ? Mathf.Lerp(0.93f, 1.08f, (t - 1.23f) / 0.14f) : t < 1.92f ? Out(1.08f, 1.38f, t - 1.37f)
                    : t < 2.12f ? Mathf.Lerp(1.84f, 1.98f, (t - 1.92f) / 0.20f) : Out(1.98f, 2.10f, t - 2.12f),
                MetersAt = t => t < 0.78f ? 4f * Mathf.Clamp01(t / 0.286f) : Mathf.Lerp(4f, 3.24f, (t - 0.78f) / 0.06f),
                TurnAt = t => t < 0.286f ? 0f : 180f,
                Presses = new[] { 0.64f, 1.23f, 1.92f }, Hits = new[] { 0.15f, 0.78f, 1.37f, 2.12f }, Power = ValencinaFx.CervoPower,
                Play = (fx, s) => fx.PlayCervo(s, s != ValencinaStrike.Normal),
            },
            new Skill
            {
                // Cast 0.25 s, thrust at 1900 u/s into a target 5.4 m away, shot, push 150 u; press, the same at 1800 u/s; press, a 450 u pass.
                // The same clip pieces and rates as ValencinaLoadoutView plays. Every shot spends a round, gold needs a press.
                Clip = "skill_4_f", To = 2.9f, Rate = 1f, Back = 5f, Focus = 0.6f,
                ClipAt = t => t < 0.25f ? t * 0.68f : t < 0.464f ? 0.17f + (t - 0.25f) * 0.855f : t < 0.884f ? Mathf.Min(0.56f + t - 0.464f, 0.98f)
                    : t < 1.117f ? 0.98f + (t - 0.884f) * 0.943f : t < 1.617f ? Mathf.Min(1.20f + t - 1.117f, 1.66f) : Mathf.Min(1.69f + (t - 1.617f) * 1.553f, 2.70f),
                RateAt = t => t < 0.464f ? 0.855f : t < 0.884f ? 1f : t < 1.117f ? 0.943f : t < 1.617f ? 1f : 1.553f,
                MetersAt = t => t < 1.034f ? 4.06f * Mathf.Clamp01((t - 0.25f) / 0.214f) : t < 1.817f ? 4.06f + 1.5f * Mathf.Clamp01((t - 1.034f) / 0.083f)
                    : 5.56f + 4.5f * Mathf.Clamp01((t - 1.817f) / 0.25f),
                TargetAt = t => 5.4f + 1.5f * Mathf.Clamp01((t - 0.464f) / 0.15f) + 1.5f * Mathf.Clamp01((t - 1.117f) / 0.15f),
                Hits = new[] { 0.464f, 1.117f, 1.900f }, Power = ValencinaFx.BlastPower,
                Play = (fx, s) => { },
                Rhythm = new[] { (0.464f, 0.35f, 0.884f), (1.117f, 0.45f, 1.617f) },
                Steps = new (float, Action<ValencinaFx, ValencinaStrike, bool>)[]
                {
                    (0.250f, (fx, s, round) => fx.PlayBlast(1, s, round)),
                    (0.464f, (fx, s, round) => fx.PlayBlastShot(1, s, round)),
                    (0.884f, (fx, s, round) => fx.PlayBlast(2, s, round)),
                    (1.117f, (fx, s, round) => fx.PlayBlastShot(2, s, round)),
                    (1.617f, (fx, s, round) => fx.PlayBlast(3, s, s != ValencinaStrike.Normal)),
                },
            },
            new Skill
            {
                // The glint alone: F after its first shot with no press, so the zone runs out.
                Clip = "skill_4_f", To = 1.5f, Rate = 1f, Focus = 0.6f, Back = 1f,
                ClipAt = t => Mathf.Min(0.56f + t, 0.98f), MetersAt = t => 0f, TargetAt = t => 1.34f + 1.5f * Mathf.Clamp01(t / 0.15f),
                Hits = new float[0], Play = (fx, s) => { }, Rhythm = new[] { (0f, 0.35f, 9f) },
                Steps = new (float, Action<ValencinaFx, ValencinaStrike, bool>)[] { (0f, (fx, s, round) => fx.PlayBlastShot(1, s, round)) },
            },
            new Skill
            {
                // Cast 0.25 s, 1900 u/s into a target 5.4 m away, push 150 u; casts 0.15 and 0.2 s with the same at 1800 u/s; cast 0.35 s, a 450 u pass.
                // The same clip pieces and rates as ValencinaLoadoutView plays.
                Clip = "skill_5_r", To = 3.9f, Rate = 1f, Back = 6f, Focus = 0.3f,
                ClipAt = t => t < 0.25f ? t * 0.68f : t < 0.464f ? 0.17f + (t - 0.25f) * 0.507f : t < 0.884f ? Mathf.Min(0.33f + t - 0.464f, 0.50f)
                    : t < 1.117f ? 0.53f + (t - 0.884f) * 0.429f : t < 1.537f ? 0.80f + t - 1.117f : t < 1.820f ? 1.50f + (t - 1.537f) * 1.694f
                    : t < 2.340f ? Mathf.Min(1.98f + t - 1.820f, 2.12f) : t < 2.940f ? 2.12f + (t - 2.340f) * 2.333f : Out(3.13f, 3.30f, t - 2.940f),
                RateAt = t => t < 0.464f ? 0.507f : t < 0.884f ? 1f : t < 1.117f ? 0.429f : t < 1.537f ? 1f : t < 1.820f ? 1.694f : t < 2.340f ? 1f : t < 2.940f ? 2.333f : 1f,
                MetersAt = t => 4.06f * Mathf.Clamp01((t - 0.25f) / 0.214f) + 1.5f * Mathf.Clamp01((t - 1.034f) / 0.083f) + 1.5f * Mathf.Clamp01((t - 1.737f) / 0.083f)
                    + 4.5f * Mathf.Clamp01((t - 2.690f) / 0.25f),
                TargetAt = t => 5.4f + 1.5f * (Mathf.Clamp01((t - 0.464f) / 0.15f) + Mathf.Clamp01((t - 1.117f) / 0.15f) + Mathf.Clamp01((t - 1.820f) / 0.15f)),
                Hits = new[] { 0.464f, 1.117f, 1.820f, 2.773f }, Power = ValencinaFx.ElefantePower,
                Play = (fx, s) => { },
                Rhythm = new[] { (0.464f, 0.35f, 0.884f), (1.117f, 0.35f, 1.537f), (1.820f, 0.45f, 2.340f) },
                Steps = new (float, Action<ValencinaFx, ValencinaStrike, bool>)[]
                {
                    (0.250f, (fx, s, round) => fx.PlayElefante(1, s, round)),
                    (0.464f, (fx, s, round) => fx.PlayElefanteShot(1, s, round)),
                    (0.884f, (fx, s, round) => fx.PlayElefante(2, s, round)),
                    (1.117f, (fx, s, round) => fx.PlayElefanteShot(2, s, round)),
                    (1.537f, (fx, s, round) => fx.PlayElefante(3, s, round)),
                    (1.820f, (fx, s, round) => fx.PlayElefanteShot(3, s, round)),
                    (2.340f, (fx, s, round) => fx.PlayElefante(4, s, round)),
                },
            },
            Countered(ClashOutcome.Won, false), Countered(ClashOutcome.Tied, false), Countered(ClashOutcome.Lost, false), Countered(ClashOutcome.Won, true),
            new Skill
            {
                // Her states outside skills: momentum 0, 6, 9, 10 (at the line), eye 30, 15, 6, then overheat and the eye that opens again.
                Clip = "stand", MetersAt = t => 0f, To = 9.5f, Rate = 1f, Target = 3.2f, Focus = 1.2f, Hits = new float[0], Play = (fx, s) => { },
                MoodAt = t => t < 1f ? Mood(30, 0) : t < 2f ? Mood(30, 6) : t < 3f ? Mood(30, 9) : t < 4f ? Mood(30, 10) : t < 5f ? Mood(15, 0) : t < 6f ? Mood(6, 0) : t < 8.5f ? Mood(0, 0, true) : Mood(30, 0),
                Steps = new (float, Action<ValencinaFx, ValencinaStrike, bool>)[] { (6f, (fx, s, round) => fx.EnterOverheat(fx.HeroPosition + Vector3.up * 1.15f)), (8.5f, (fx, s, round) => fx.EyeFlash(true)) },
            },
            new Skill
            {
                Clip = "stand", MetersAt = t => 0f, To = 3.5f, Rate = 1f, Target = 3.2f, Focus = 1.6f, Hits = new float[0], Play = (fx, s) => { }, MoodAt = t => Mood(30, 0), HuntAt = t => t < 0.2f ? 0f : Mathf.Max(0f, 3.2f - t),
            },
        };

        /// <summary>D with momentum growing to the line.</summary>
        static Skill WithMomentum()
        {
            var s = Skills[3];
            s.MoodAt = t => t < 0.78f ? Mood(30, 6) : t < 1.37f ? Mood(30, 8) : Mood(30, 10);
            return s;
        }

        /// <summary>
        /// G before its code exists, with the timing of R: cast 0.4 s, 1900 u/s into a target 5.4 m away, then presses; blows 2-4 push 150 u, the last one 400 u.
        /// </summary>
        static Skill Disposal() => new Skill
        {
            Clip = "skill_6_g", To = 4.4f, Rate = 1f, Back = 8f, Focus = -1.2f, SideFollows = true,
            ClipAt = t => t < 0.40f ? 0.10f + t * 1.4f : t < 0.614f ? 0.66f + (t - 0.40f) * 0.561f : t < 1.034f ? Mathf.Min(0.78f + t - 0.614f, 1.36f)
                : t < 1.267f ? 1.50f + (t - 1.034f) * 0.773f : t < 1.687f ? Mathf.Min(1.68f + t - 1.267f, 2.45f) : t < 1.970f ? 2.70f + (t - 1.687f) * 2.085f
                : t < 2.470f ? Mathf.Min(3.29f + t - 1.970f, 3.80f) : t < 2.753f ? 3.80f + (t - 2.470f) * 1.343f : t < 3.253f ? Mathf.Min(4.18f + t - 2.753f, 4.60f)
                : t < 3.403f ? 4.617f + t - 3.253f : 4.767f + t - 3.403f,
            RateAt = t => t < 0.40f ? 1.4f : t < 0.614f ? 0.561f : t < 1.034f ? 1f : t < 1.267f ? 0.773f : t < 1.687f ? 1f : t < 1.970f ? 2.085f : t < 2.470f ? 1f : t < 2.753f ? 1.343f : 1f,
            MetersAt = t => 4.06f * Mathf.Clamp01((t - 0.40f) / 0.214f) + 1.5f * (Mathf.Clamp01((t - 1.887f) / 0.083f) + Mathf.Clamp01((t - 2.670f) / 0.083f) + Mathf.Clamp01((t - 2.753f) / 0.15f)),
            TargetAt = t => 5.4f + 1.5f * (Mathf.Clamp01((t - 1.267f) / 0.15f) + Mathf.Clamp01((t - 1.970f) / 0.15f) + Mathf.Clamp01((t - 2.753f) / 0.15f)) + 4f * (1f - Mathf.Pow(1f - Mathf.Clamp01((t - 3.403f) / 0.30f), 2f)),
            Hits = new[] { 0.614f, 1.267f, 1.970f, 2.753f, 3.403f }, Power = ValencinaFx.DisposalPower,
            Play = (fx, s) => { }, MoodAt = t => Mood(30, 4),
            Rhythm = new[] { (0.614f, 0.35f, 1.034f), (1.267f, 0.35f, 1.687f), (1.970f, 0.45f, 2.470f), (2.753f, 0.45f, 3.253f) },
            Steps = new (float, Action<ValencinaFx, ValencinaStrike, bool>)[]
            {
                (0.000f, (fx, s, round) => fx.PlayDisposalDraw(s)),
                (0.400f, (fx, s, round) => fx.PlayDisposal(1, s, false)),
                (0.614f, (fx, s, round) => fx.LandDisposal(1, s, false)),
                (1.034f, (fx, s, round) => fx.PlayDisposal(2, s, round && s != ValencinaStrike.Normal)),
                (1.687f, (fx, s, round) => fx.PlayDisposal(3, s, round && s != ValencinaStrike.Normal)),
                (2.470f, (fx, s, round) => fx.PlayDisposal(4, s, round && s != ValencinaStrike.Normal)),
                (3.403f, (fx, s, round) => fx.PlayDisposalShot(s, !round ? 0f : s == ValencinaStrike.Normal ? 1f : 0.7f)),
            },
        };

        static Skill SkillAt(int index) => index == Skills.Length + 7 ? Marked() : index == Skills.Length + 6 ? Aura() : index < Skills.Length ? Skills[index] : index == Skills.Length ? WithMomentum() : index == Skills.Length + 1 ? Disposal() : index >= Skills.Length + 4 ? AfterRead(index == Skills.Length + 4 ? 6f : 2f) : Basic(index - Skills.Length - 2);

        /// <summary>Momentum 0, 4 and 8: no fire, the medium one, the strong one.</summary>
        static Skill Aura() => new Skill
        {
            Clip = "stand", MetersAt = t => 0f, To = 5f, Rate = 1f, Target = 4.5f, Focus = 0f, Hits = new float[0], Play = (fx, s) => { }, MoodAt = t => t < 0.6f ? Mood(30, 0) : t < 2.6f ? Mood(30, 4) : Mood(30, 8),
        };

        /// <summary>The Incision: opened at 0.2 s, torn by the last blow of D at 2.4 s; then one stroke, two strokes, and a mark that closes by itself.</summary>
        static Skill Marked() => new Skill
        {
            Clip = "stand", MetersAt = t => 0f, To = 11f, Rate = 1f, Target = 3.2f, Focus = 1.6f, Hits = new[] { 2.4f }, Play = (fx, s) => { }, MoodAt = t => Mood(30, 4),
            IncisionAt = t => t < 0.2f ? 0f : t < 2.4f ? 6.2f - t : t < 4.8f ? 0f : Mathf.Max(0f, 10.8f - t),
            Steps = new (float, Action<ValencinaFx, ValencinaStrike, bool>)[] { (2.4f, (fx, s, round) => fx.TearIncision(fx.HeroPosition + fx.HeroForward * 3.2f + Vector3.up * 1.15f, null)) },
        };

        /// <summary>The basic attack after a read: at 2000 u/s through a target, 100 u past it, on the pass of Q2.</summary>
        static Skill AfterRead(float away)
        {
            float run = away + 1f, seconds = run / 20f, start = ValencinaFx.ReadSlashStart(seconds);
            return new Skill
            {
                Clip = "skill_1_q2", To = 1.3f, Rate = 1f, Back = away - 1f, Focus = -0.8f, ClipAt = t => start + t,
                MetersAt = t => run * Mathf.Clamp01(t / seconds), TargetAt = t => away, Hits = new[] { seconds - 0.105f },
                Play = (fx, s) => fx.PlayReadSlash(s == ValencinaStrike.Overheat, start), HitBy = (fx, at, along, n) => fx.HitReadSlash(at, along, false),
            };
        }

        /// <summary>The basic attack, two clips in turn: cuts at 0.28 and 0.48 s.</summary>
        static Skill Basic(int variant) => new Skill
        {
            Clip = variant == 0 ? "attack_1" : "attack_2", To = 1.4f, Rate = 1f, MetersAt = t => 0f, Target = 1.7f, Focus = 0.8f, Hits = new[] { 0.28f, 0.48f },
            Play = (fx, s) => fx.PlayBasic(variant, s == ValencinaStrike.Overheat), HitBy = (fx, at, along, n) => fx.HitBasic(at, along, n == 1, false),
        };

        static float Out(float from, float to, float t) { t = 1f - Mathf.Clamp01(t / 0.22f); return Mathf.Lerp(from, to, 1f - t * t); }

        Rig rig;
        ValencinaStrike strike = ValencinaStrike.Golden;
        float yaw = 90f, speed = 1f;
        int skill;
        double last;
        RenderTexture view;

        [MenuItem("Fbt/Valencina/FX Preview")]
        static void Open() => GetWindow<ValencinaFxPreview>("Valencina FX");

        void OnEnable() => EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            StopPreview();
        }

        void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredPlayMode)
                StopPreview();
        }

        void StopPreview()
        {
            EditorApplication.update -= Tick;
            rig?.Dispose();
            rig = null;
            if (view != null)
            {
                view.Release();
                DestroyImmediate(view);
                view = null;
            }
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                strike = (ValencinaStrike)EditorGUILayout.Popup((int)strike, new[] { "Обычный", "Золотой", "Перегрев" }, GUILayout.Width(110));
                GUILayout.Label("Поворот", GUILayout.Width(55));
                yaw = GUILayout.HorizontalSlider(yaw, 0f, 360f, GUILayout.Width(160));
                GUILayout.Label("Скорость", GUILayout.Width(60));
                speed = GUILayout.HorizontalSlider(speed, 0.05f, 1f, GUILayout.Width(120));
                if (GUILayout.Button("Q1", GUILayout.Width(60))) Play(0);
                if (GUILayout.Button("Q2", GUILayout.Width(60))) Play(1);
                if (GUILayout.Button("W", GUILayout.Width(60))) Play(2);
                if (GUILayout.Button("D", GUILayout.Width(60))) Play(3);
                if (GUILayout.Button("F", GUILayout.Width(60))) Play(4);
                if (GUILayout.Button("R", GUILayout.Width(60))) Play(6);
                if (GUILayout.Button("G", GUILayout.Width(60))) Play(14);
                if (GUILayout.Button("Блик", GUILayout.Width(60))) Play(5);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Состояния", GUILayout.Width(80));
                if (GUILayout.Button("Встречный: победа")) Play(7);
                if (GUILayout.Button("ничья")) Play(8);
                if (GUILayout.Button("поражение")) Play(9);
                if (GUILayout.Button("победа с перегрузом")) Play(10);
                if (GUILayout.Button("Разгон, глаз, перегрев")) Play(11);
                if (GUILayout.Button("Метка T")) Play(12);
                if (GUILayout.Button("Вскрытие")) Play(20);
                if (GUILayout.Button("D на разгоне")) Play(13);
            }
            var area = GUILayoutUtility.GetRect(10, 4000, 10, 4000);
            if (view != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(area, view, ScaleMode.ScaleToFit, false);
        }

        void Play(int index)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (view == null) view = new RenderTexture(1280, 720, 24, RenderTextureFormat.DefaultHDR) { hideFlags = HideFlags.HideAndDontSave };
            rig ??= new Rig(FindSpot());
            rig.Start(SkillAt(skill = index), strike, yaw);
            last = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || rig == null || view == null)
            {
                StopPreview();
                return;
            }
            float dt = Mathf.Min(0.05f, (float)(EditorApplication.timeSinceStartup - last)) * speed;
            last = EditorApplication.timeSinceStartup;
            rig.Step(dt * SkillAt(skill).Rate);
            rig.Draw(view, false);
            Repaint();
            if (rig.Time > SkillAt(skill).To + 0.6f) rig.Start(SkillAt(skill), strike, yaw);
        }

        // ------------------------------------------------------------------ baking

        [MenuItem("Fbt/Valencina/Bake Blade Paths")]
        public static void Bake()
        {
            const int samples = 72;
            var main = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (main == null)
            {
                Debug.LogError("Missing Valencina model at " + ModelPath);
                return;
            }
            var go = Instantiate(main);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            var made = new List<BladePathSet.Sweep>();
            try
            {
                foreach (var s in Sweeps)
                {
                    var clip = Clip(s.clip);
                    var bone = FindDeep(go.transform, s.bone);
                    int n = Mathf.CeilToInt((s.end - s.start) * 960f) + 1;
                    var tips = new Vector3[n]; var roots = new Vector3[n];
                    for (int i = 0; i < n; i++)
                    {
                        clip.SampleAnimation(go, Mathf.Lerp(s.start, s.end, i / (n - 1f)));
                        tips[i] = go.transform.InverseTransformPoint(bone.TransformPoint(0f, 0f, TipZ));
                        roots[i] = go.transform.InverseTransformPoint(bone.TransformPoint(0f, 0f, RootZ));
                    }
                    for (int i = 0; i < n; i++) { tips[i].y = Mathf.Max(tips[i].y, s.floor); roots[i].y = Mathf.Max(roots[i].y, s.floor); }
                    for (int i = 0; i < s.rounding; i++) { Smooth(tips); Smooth(roots); }
                    made.Add(Resample(s.id, s.start, s.end, tips, roots, samples));
                }
            }
            finally { DestroyImmediate(go); }

            var set = AssetDatabase.LoadAssetAtPath<BladePathSet>(PathsAsset);
            if (set == null) { set = CreateInstance<BladePathSet>(); AssetDatabase.CreateAsset(set, PathsAsset); }
            set.sweeps = made.ToArray();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
            ValencinaFx.DisposeSharedAssets();
            foreach (var s in made) Debug.Log($"Blade path {s.id}: {s.length:0.00} m, centre {s.centre}");
        }

        /// <summary>Rounds the corners that 60 fps keys leave on a blade turning 50 degrees a frame.</summary>
        static void Smooth(Vector3[] p)
        {
            var src = (Vector3[])p.Clone();
            const int r = 9;
            for (int i = 0; i < p.Length; i++)
            {
                int w = Mathf.Min(r, Mathf.Min(i, p.Length - 1 - i));
                var sum = Vector3.zero;
                for (int k = -w; k <= w; k++) sum += src[i + k];
                p[i] = sum / (2 * w + 1);
            }
        }

        static BladePathSet.Sweep Resample(string id, float start, float end, Vector3[] tips, Vector3[] roots, int count)
        {
            int n = tips.Length;
            var along = new float[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector3.Distance(tips[i - 1], tips[i]);
            var s = new BladePathSet.Sweep
            {
                id = id, start = start, end = end, length = along[n - 1], tips = new Vector3[count], roots = new Vector3[count], times = new float[count],
            };
            int j = 0;
            for (int i = 0; i < count; i++)
            {
                float want = s.length * i / (count - 1f);
                while (j < n - 2 && along[j + 1] < want) j++;
                float f = Mathf.Clamp01((want - along[j]) / Mathf.Max(1e-6f, along[j + 1] - along[j]));
                s.tips[i] = Vector3.Lerp(tips[j], tips[j + 1], f);
                s.roots[i] = Vector3.Lerp(roots[j], roots[j + 1], f);
                s.times[i] = Mathf.Lerp(start, end, (j + f) / (n - 1f));
            }
            s.centre = CircleCentre(s.tips);
            return s;
        }

        /// <summary>Least-squares circle through the tip path in its own plane.</summary>
        static Vector3 CircleCentre(Vector3[] p)
        {
            var mean = Vector3.zero;
            foreach (var q in p) mean += q / p.Length;
            var normal = Vector3.zero;
            for (int i = 1; i < p.Length; i++) normal += Vector3.Cross(p[i - 1] - mean, p[i] - mean);
            normal.Normalize();
            var ax = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var ay = Vector3.Cross(normal, ax);
            double suu = 0, svv = 0, suv = 0, suuu = 0, svvv = 0, suvv = 0, svuu = 0;
            foreach (var q in p)
            {
                double u = Vector3.Dot(q - mean, ax), v = Vector3.Dot(q - mean, ay);
                suu += u * u; svv += v * v; suv += u * v; suuu += u * u * u; svvv += v * v * v; suvv += u * v * v; svuu += v * u * u;
            }
            double det = suu * svv - suv * suv;
            if (Math.Abs(det) < 1e-9) return mean;
            double a = 0.5 * (suuu + suvv), b = 0.5 * (svvv + svuu);
            return mean + ax * (float)((a * svv - b * suv) / det) + ay * (float)((b * suu - a * suv) / det);
        }

        static AnimationClip Clip(string name)
        {
            foreach (var path in new[] { SkillsPath, ModelPath })
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is AnimationClip c && c.name == name) return c;
            throw new InvalidOperationException("No clip " + name);
        }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            throw new InvalidOperationException("No bone " + name);
        }

        // ------------------------------------------------------------------ frames for comparison with the storyboard

        /// <summary>Renders frames of a skill to PNG files named by clip milliseconds. <paramref name="look"/> 3 is gold from the first blow, as in the storyboard; 4 is an empty drum. From <paramref name="walkFrom"/> she walks off to her right; <paramref name="dragged"/> leaves every trail on her, as it was before. <paramref name="side"/> looks from the side, as the storyboard does.</summary>
        public static string Render(int skill, string folder, int look, float yaw, float from, float to, float fps, bool side, int width, int height, float walkFrom = 1e9f, bool dragged = false)
        {
            Directory.CreateDirectory(folder);
            UnityEngine.Random.InitState(7);
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1, hideFlags = HideFlags.HideAndDontSave };
            var read = new Texture2D(width, height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var rig = new Rig(FindSpot()) { WalkFrom = walkFrom, Dragged = dragged };
            int count = 0;
            try
            {
                rig.Start(SkillAt(skill), look == 3 ? ValencinaStrike.Golden : look == 4 ? ValencinaStrike.Normal : (ValencinaStrike)look, yaw, look == 3, look == 4);
                float start = SkillAt(skill).From, t = start, dt = 1f / fps;
                for (int i = 0; t <= to + 1e-4f; i++, t = start + i * dt)
                {
                    rig.Step(i == 0 ? 0f : dt);
                    if (t < from - 1e-4f) continue;
                    rig.Draw(rt, side);
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    read.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, Mathf.RoundToInt(t * 1000f).ToString("0000") + ".png"), read.EncodeToPNG());
                    count++;
                }
            }
            finally
            {
                rig.Dispose();
                rt.Release();
                DestroyImmediate(rt);
                DestroyImmediate(read);
            }
            return $"{count} frames at {rig.Spot}";
        }

        /// <summary>The flat open place closest to the first spawn point of the map.</summary>
        static Vector3 FindSpot()
        {
            var map = FindFirstObjectByType<MapWorld>();
            if (map == null) return Vector3.zero;
            var so = new SerializedObject(map);
            var nav = new MapNavGrid();
            var asset = so.FindProperty("navAsset").objectReferenceValue as TextAsset;
            if (asset == null || !nav.TryLoadBytes(asset.bytes, out _)) return Vector3.zero;
            var spawns = so.FindProperty("spawnsRoot").objectReferenceValue as Transform;
            var from = spawns != null && spawns.childCount > 0 ? spawns.GetChild(0).position : Vector3.zero;

            for (float r = 0f; r < 90f; r += 1.5f)
                for (int a = 0; a < 360; a += 20)
                {
                    var p = from + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                    if (Flat(p)) return At(p);
                }
            return At(from);

            Vector3 At(Vector3 p) { var s = WorldScale.ToSim(p); p.y = nav.GroundHeight(s.X, s.Y) * WorldScale.MetersPerUnit; return p; }

            bool Flat(Vector3 p)
            {
                float y = At(p).y;
                if (y < 0.5f) return false; // the river bed is walkable too
                for (int x = -3; x <= 3; x++)
                    for (int z = -3; z <= 3; z++)
                    {
                        var q = p + new Vector3(x * 1.4f, 0f, z * 1.4f);
                        var s = WorldScale.ToSim(q);
                        if (!nav.IsTraversable(s.X, s.Y) || Mathf.Abs(At(q).y - y) > 0.06f) return false;
                    }
                return true;
            }
        }

        /// <summary>Hero, target and effects in the open scene.</summary>
        sealed class Rig : IDisposable
        {
            public readonly Vector3 Spot;
            readonly List<Object> made = new List<Object>();
            readonly Puppet hero, dummy;
            readonly Camera camera;
            readonly Vector3 cameraOffset;
            readonly ValencinaFx fx;
            readonly ValencinaBones bones;
            AnimationClip clip;
            Skill skill;
            ValencinaStrike strike;
            Quaternion rotation;
            float time;
            int hits, presses, steps;
            bool returned, allGold, dry;

            /// <summary>In a match gold comes with the rhythm, never on the first of two passes.</summary>
            ValencinaStrike FirstStrike => (skill.PlayReturn != null || skill.Presses != null || skill.Steps != null) && strike == ValencinaStrike.Golden && !allGold ? ValencinaStrike.Normal : strike;

            public float Time => time;
            public float WalkFrom = 1e9f;
            public bool Dragged;
            AnimationClip walk;
            bool Walking => time >= WalkFrom;

            public Rig(Vector3 spot)
            {
                Spot = spot;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                hero = new Puppet(model, made);
                bones = ValencinaBones.Find(hero.Root);
                var dummyModel = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
                if (dummyModel != null) dummy = new Puppet(dummyModel, made);

                var source = Camera.main;
                var go = source != null ? Instantiate(source.gameObject) : new GameObject("cam", typeof(Camera));
                foreach (var listener in go.GetComponentsInChildren<AudioListener>(true))
                    DestroyImmediate(listener);
                foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (b != null && (b.gameObject != go || b.GetType().Name != "UniversalAdditionalCameraData"))
                        DestroyImmediate(b);
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                go.tag = "Untagged";
                made.Add(go);
                camera = go.GetComponent<Camera>();
                camera.enabled = false;
                cameraOffset = source != null ? source.transform.position : new Vector3(0f, 14f, -9f);
                fx = new ValencinaFx(null);
            }

            public void Start(in Skill played, ValencinaStrike look, float yaw, bool goldFromStart = false, bool emptyDrum = false)
            {
                skill = played;
                clip = Clip(skill.Clip);
                strike = look;
                rotation = Quaternion.Euler(0f, yaw, 0f);
                time = skill.From;
                hits = presses = steps = 0;
                returned = false;
                allGold = goldFromStart;
                dry = emptyDrum;
                fx.Clear();
                fx.Streak = Streak;
                skill.Play(fx, FirstStrike);
                Step(0f);
            }

            Vector3 HeroAt(float t) => t < WalkFrom ? PathAt(t) : PathAt(WalkFrom) + rotation * Vector3.right * (4f * (t - WalkFrom));

            Vector3 PathAt(float t)
            {
                if (skill.MetersAt != null) return Spot + rotation * Vector3.forward * (skill.MetersAt(t) - skill.Back);
                float p = Mathf.Clamp01((t - skill.MoveFrom) / (skill.MoveTo - skill.MoveFrom));
                if (skill.PlayReturn != null) p -= Mathf.Clamp01((t - skill.ReturnFrom) / (skill.ReturnTo - skill.ReturnFrom));
                return Spot + rotation * Vector3.forward * (skill.MoveMeters * (skill.Dash ? p : Mathf.SmoothStep(0f, 1f, p)));
            }

            public void Step(float dt)
            {
                time += dt;
                var target = Spot + rotation * Vector3.forward * (skill.TargetAt != null ? skill.TargetAt(time) - skill.Back : skill.Target);
                var at = HeroAt(time);
                if (skill.PlayReturn != null && !returned && time >= skill.ReturnAt) { returned = true; skill.PlayReturn(fx, strike); }
                if (skill.Presses != null && presses < skill.Presses.Length && time >= skill.Presses[presses]) { presses++; fx.Settle(strike, strike != ValencinaStrike.Normal); }
                while (skill.Steps != null && steps < skill.Steps.Length && time >= skill.Steps[steps].at) skill.Steps[steps++].run(fx, hits == 0 ? FirstStrike : strike, !dry);
                var facing = Facing;
                float clipTime = skill.ClipAt != null ? skill.ClipAt(time) : time;
                if (skill.Presses != null) fx.PoseCervo(clipTime);
                if (Walking) hero.Pose(walk ??= Clip("run"), Mathf.Repeat(time, 0.6f), at, facing);
                else hero.Pose(clip, Mathf.Min(clipTime, clip.length), at, facing);
                dummy?.Pose(null, time, target, rotation * Quaternion.Euler(0f, 180f, 0f));
                PlaceCamera(false);
                Glint();
                States(dt, target);
                // Only a dash is this fast; a step inside a blow is not one.
                if (!Dragged) fx.Moving(!Walking && dt > 0f && Vector3.Distance(at, PathAt(time - dt)) / dt > 13f, Walking);
                fx.Step(skill.RateAt != null ? dt * skill.RateAt(time) : dt, at, facing, camera, true);
                if (skill.Counter is ClashOutcome outcome && hits == 0 && time >= skill.Hits[0])
                {
                    hits++;
                    if (outcome != ClashOutcome.Won) fx.Cancel();
                    fx.Counter((at + target) * 0.5f + Vector3.up * 1.2f, target - at, outcome, skill.Overload);
                }
                else if (skill.HitBy != null && hits < skill.Hits.Length && time >= skill.Hits[hits])
                    skill.HitBy(fx, target + Vector3.up * 1.15f - facing * Vector3.forward * 0.35f, facing * Vector3.forward, hits++);
                else if (hits < skill.Hits.Length && time >= skill.Hits[hits])
                    fx.Hit(target + Vector3.up * 1.15f - facing * Vector3.forward * 0.35f, Spot.y, facing * Vector3.forward, hits == 0 ? FirstStrike : strike, skill.Power != null ? skill.Power[hits++] : hits++ == 0 ? 1f : 1.15f);
            }

            void States(float dt, Vector3 target)
            {
                if (skill.MoodAt != null) fx.States(bones, skill.MoodAt(time), dt);
                float cut = skill.IncisionAt != null ? skill.IncisionAt(time) : 0f;
                if (skill.IncisionAt != null && cut <= 0f && time > 3f && time < 3f + 1.8f) fx.IncisionStrokes(target + Vector3.up * 1.15f, 1 + (int)((time - 3f) / 0.9f), Mathf.Repeat(time - 3f, 0.9f), 5f, camera);
                if (cut > 0f) fx.Incision(target + Vector3.up * 1.15f, 6f - cut, cut, dt, camera);
                fx.StepIncisions(dt, camera);
                fx.Hunt(target + Vector3.up * 1.15f, skill.HuntAt != null ? skill.HuntAt(time) : 0f, dt, camera, true);
            }

            void Glint()
            {
                if (skill.Rhythm == null || strike == ValencinaStrike.Overheat) return;
                foreach (var (start, zone, press) in skill.Rhythm)
                {
                    float at = time - start;
                    if (at < 0f || at > 0.8f || time >= press) continue;
                    fx.Glint(hero.Hand.position, new RhythmScaleState(at, zone, zone + 0.15f, 0.8f, at >= zone - 1e-4f && at <= zone + 0.15f + 1e-4f, !dry));
                }
            }

            /// <summary>The turn for the pass back takes 0.05 s.</summary>
            Quaternion Facing => Walking ? rotation * Quaternion.Euler(0f, 90f, 0f) : skill.TurnAt != null ? rotation * Quaternion.Euler(0f, skill.TurnAt(time), 0f) : returned ? rotation * Quaternion.Euler(0f, 180f * Mathf.Clamp01((time - skill.ReturnAt) / 0.05f), 0f) : rotation;

            void PlaceCamera(bool side)
            {
                var focus = Spot + rotation * Vector3.forward * skill.Focus;
                if (side)
                {
                    if (skill.SideFollows) focus = HeroAt(time) + rotation * Vector3.forward * 1.2f;
                    camera.transform.position = focus + Vector3.up * 1.4f + rotation * Vector3.right * 8f;
                    camera.transform.rotation = Quaternion.LookRotation(-(rotation * Vector3.right));
                    camera.fieldOfView = 34f;
                    return;
                }
                camera.transform.position = focus + cameraOffset;
                camera.transform.rotation = Quaternion.LookRotation(-cameraOffset);
            }

            public void Draw(RenderTexture target, bool side)
            {
                if (side) { PlaceCamera(true); Glint(); States(0f, Spot + rotation * Vector3.forward * (skill.TargetAt != null ? skill.TargetAt(time) - skill.Back : skill.Target)); fx.Step(0f, HeroAt(time), Facing, camera, true); }
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;
            }

            public void Dispose()
            {
                fx.Dispose();
                foreach (var o in made) if (o != null) DestroyImmediate(o);
                made.Clear();
            }
        }

        /// <summary>A model posed by hand: skinned meshes are baked, since the editor skins them once per repaint.</summary>
        sealed class Puppet
        {
            readonly GameObject root;
            readonly AnimationClip idle;
            public readonly Transform Hand;
            public Transform Root => root.transform;
            readonly List<(SkinnedMeshRenderer source, Mesh mesh, Transform proxy)> parts = new List<(SkinnedMeshRenderer, Mesh, Transform)>();

            public Puppet(GameObject model, List<Object> made)
            {
                root = Instantiate(model);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "Hand.R") { Hand = t; break; }
                SetFlags(root);
                made.Add(root);
                foreach (var c in AnimationUtility.GetAnimationClips(model)) if (c != null && (c.name == "stand" || idle == null)) idle = c;
                foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (!s.enabled) continue;
                    s.enabled = false;
                    var go = new GameObject(s.name + " baked") { hideFlags = HideFlags.HideAndDontSave };
                    var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                    made.Add(go); made.Add(mesh);
                    parts.Add((s, mesh, go.transform));
                }
            }

            static void SetFlags(GameObject go)
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            public void Pose(AnimationClip clip, float t, Vector3 position, Quaternion rotation)
            {
                root.transform.SetPositionAndRotation(position, rotation);
                if (clip == null) { clip = idle; if (clip != null) t = Mathf.Repeat(t, clip.length); }
                if (clip != null) clip.SampleAnimation(root, t);
                foreach (var (source, mesh, proxy) in parts)
                {
                    source.BakeMesh(mesh, false);
                    proxy.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                }
            }
        }
    }
}
