using System;
using System.Collections.Generic;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>How a strike looks: the same Limbus trail, entered at a different moment of its life.</summary>
    enum ValencinaStrike : byte { Normal, Golden, Overheat }

    /// <summary>
    /// Valencina's effects: powder flash, two blade trails, impact cross, floor scratch.
    /// One instance per drawn hero; times are seconds of her clips.
    /// </summary>
    sealed partial class ValencinaFx : IDisposable
    {
        readonly struct Cue
        {
            public readonly float Time;
            public readonly Action<ValencinaFx> Run;
            public Cue(float time, Action<ValencinaFx> run) { Time = time; Run = run; }
        }

        /// <summary>A sweep with its meshes and the curves of its three looks.</summary>
        sealed class Trail
        {
            public BladePathSet.Sweep Sweep;
            public Mesh Band, Crescents;
            public Vector3 Normal;
            public bool Rapier;
            public readonly AnimationCurve[] Age = new AnimationCurve[3];
            public AnimationCurve Erode, CrescentAge, CrescentErode;
        }

        const string Folder = "Valencina/";
        const float ShotSeconds = 0.12f, SaberWidth = 1.10f, RapierWidth = 0.60f, Lean = 40f;

        // Colours measured on the frames of Skill 7 L18-30 and Skill 1 L28-50.
        static readonly Color Gold = Hdr(0xFFA822, 2.5f), Amber = Hdr(0xF97C2C, 2.3f), Coral = Hdr(0xF8443E, 2.0f),
            Scarlet = Hdr(0xE01E1E, 1.55f), Wine = Hdr(0x6E1A17, 0.75f), Cream = Hdr(0xFFDA78, 3.4f), Brown = Hdr(0x3A2418, 1f);
        static readonly SkillFxLayer.Ramp SaberRamp = new SkillFxLayer.Ramp(Gold, Amber, Coral, Scarlet, Wine);
        static readonly SkillFxLayer.Ramp RapierRamp = new SkillFxLayer.Ramp(Hdr(0xFFC850, 2.4f), Hdr(0xFDBE5E, 2.1f), Hdr(0xF78A78, 1.5f), Scarlet, Wine);
        static readonly SkillFxLayer.Ramp CrescentRamp = new SkillFxLayer.Ramp(Hdr(0xF7B266, 2f), Hdr(0xE07A3C, 1.5f), Hdr(0xC8482E, 1.2f), Hdr(0x9C2A24, 0.9f), Wine);
        static readonly SkillFxLayer.Ramp FireRamp = new SkillFxLayer.Ramp(Hdr(0xFFF3C4, 3.2f), Hdr(0xFBC661, 2.5f), Hdr(0xEE8A3C, 1.8f), Hdr(0xC8372A, 1.1f), Hdr(0x5A1512, 0.6f));
        static readonly SkillFxLayer.Ramp WindRamp = new SkillFxLayer.Ramp(Hdr(0xE9D3D6, 0.9f), Hdr(0xE6C2C6, 0.85f), Hdr(0xE2A5AB, 0.8f), Hdr(0xC87880, 0.7f), Hdr(0x8C4048, 0.5f));
        static readonly Color Halo = Hdr(0xFFA53A, 0.50f), HaloEnd = Hdr(0xE8602C, 0.20f), RedHalo = Hdr(0xF23A30, 0.42f), RedHaloEnd = Hdr(0xB01C18, 0.12f);
        static readonly Color[] FlakeColors = { Hdr(0xFFD9B8, 1.6f), Coral, Scarlet };

        static readonly Dictionary<(string id, int sizeKey), Trail> trails = new Dictionary<(string, int), Trail>();
        static BladePathSet bladePaths;
        static bool bladePathsLoaded;
        static Mesh windMesh, scratchMesh;

        static readonly AnimationCurve PuffAge = Line(0f, 0f, 0.05f, 0.05f, 0.16f, 0.65f), PuffErode = Line(0f, 0f, 0.06f, 0.05f, 0.16f, 0.95f),
            StreakAge = Line(0f, 0.15f, 0.10f, 0.50f, 0.28f, 0.95f), StreakErode = Line(0f, 0f, 0.10f, 0.10f, 0.28f, 1f),
            WindAlpha = Line(0f, 0f, 0.04f, 1f, 0.18f, 0.80f, 0.32f, 0f), WindAge = Line(0f, 0f, 0.32f, 1f),
            ScratchAge = Line(0f, 0.45f, 0.10f, 0.65f, 0.40f, 0.85f, 0.65f, 1f), ScratchErode = Line(0f, 0f, 0.35f, 0.10f, 0.65f, 0.95f);

        static readonly Cue[] Q1 =
        {
            new Cue(0.150f, fx => fx.Powder(new Vector3(-0.05f, 1.15f, -0.30f), 1f)),
            // Trails start with the baked sweeps of the blades.
            new Cue(0.195f, fx => fx.Swing("q1_saber_1", 1f)),
            new Cue(0.213f, fx => fx.Swing("q1_rapier_1", 0.8f)),
            new Cue(0.415f, fx => fx.Powder(new Vector3(-0.10f, 1.00f, -0.35f), 0.9f)),
            new Cue(0.432f, fx => fx.Swing("q1_saber_2", 1.15f)),
            new Cue(0.437f, fx => fx.Swing("q1_rapier_2", 0.9f)),
        };

        readonly SkillFxLayer layer;
        Cue[] cast;
        int nextCue;
        float castTime, stepTime, poseTime = -1f;
        ValencinaStrike castStrike;
        bool castSpendsRound, hitScratch = true, castIsShot, poseIsTail;
        Vector3 heroPosition;
        Quaternion heroRotation = Quaternion.identity;
        Camera camera;

        public ValencinaFx(Transform parent) => layer = new SkillFxLayer("Valencina FX", parent, Folder + "valencina_sprites");

        public bool IsIdle => cast == null && eyeFlash <= 0f && layer.IsIdle
            && (aura == null || aura.IsIdle)
            && (hunt == null || hunt.IsIdle)
            && (incision == null || incision.IsIdle);
        internal Vector3 HeroPosition => heroPosition;
        internal Vector3 HeroForward => heroRotation * Vector3.forward;

        internal static void DisposeSharedAssets()
        {
            foreach (var t in trails.Values)
            {
                if (t == null) continue;
                ViewRuntimeUtils.DestroySafe(ref t.Band);
                ViewRuntimeUtils.DestroySafe(ref t.Crescents);
            }
            trails.Clear();
            foreach (var m in edges.Values)
                ViewRuntimeUtils.DestroySafe(m);
            edges.Clear();
            bladePaths = null;
            bladePathsLoaded = false;

            ViewRuntimeUtils.DestroySafe(ref windMesh);
            ViewRuntimeUtils.DestroySafe(ref scratchMesh);
            ViewRuntimeUtils.DestroySafe(ref auraArc);
            ViewRuntimeUtils.DestroySafe(ref shakeRing);
            ViewRuntimeUtils.DestroySafe(ref shotMesh);
            ViewRuntimeUtils.DestroySafe(ref dryMesh);
            ViewRuntimeUtils.DestroySafe(ref shotThreads);
            ViewRuntimeUtils.DestroySafe(ref flatRingMesh);
            ViewRuntimeUtils.DestroySafe(ref spindleMesh);
            ViewRuntimeUtils.DestroySafe(ref tallRibMesh);
            ViewRuntimeUtils.DestroySafe(ref sliverMesh);
            ViewRuntimeUtils.DestroySafe(ref lineMesh);
            ViewRuntimeUtils.DestroySafe(ref threadMesh);
            ViewRuntimeUtils.DestroySafe(ref ribMesh);
            ViewRuntimeUtils.DestroySafe(ref needleMesh);
            ViewRuntimeUtils.DestroySafe(ref passMesh);
            ViewRuntimeUtils.DestroySafe(ref furrowMesh);
            ViewRuntimeUtils.DestroySafe(ref chalkMesh);
            ViewRuntimeUtils.DestroySafe(ref whirlMesh);
            ViewRuntimeUtils.DestroySafe(ref splitMesh);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif

        /// <summary>Q1, two cuts. The powder flash shows only when the drum really spends a round.</summary>
        public void PlayQ1(ValencinaStrike strike, bool spendsRound) => Begin(Q1, strike, spendsRound);

        void Begin(Cue[] cues, ValencinaStrike strike, bool spendsRound, float clipTime = 0f)
        {
            cast = cues;
            nextCue = 0;
            while (nextCue < cues.Length && cues[nextCue].Time < clipTime) nextCue++; // entered in the middle of the clip
            castTime = clipTime;
            poseTime = -1f;
            hitScratch = true;
            castStrike = strike;
            castSpendsRound = spendsRound;
            castIsShot = poseIsTail = false;
        }

        /// <summary>
        /// The end of a strike runs at the speed of her pose, which waits for the next press: cues and blades follow this clip time,
        /// colours live in real seconds. Call every frame before <see cref="Step"/>.
        /// </summary>
        public void PoseTail(float clipTime)
        {
            if (cast == null && poseTime < 0f) return; // nothing of this strike is drawn any more
            poseTime = clipTime;
            poseIsTail = true;
        }

        /// <summary>The server settled the blow after the cast began: later cues use the new look.</summary>
        public void Settle(ValencinaStrike strike, bool spendsRound)
        {
            castStrike = strike;
            castSpendsRound = spendsRound;
        }

        /// <summary>The cast was interrupted: no new cues, everything alive goes out quickly.</summary>
        public void Cancel()
        {
            cast = null;
            poseTime = -1f;
            layer.FadeOut(0.08f);
        }

        public void Clear()
        {
            cast = null;
            poseTime = -1f;
            layer.Clear();
            hunt?.Clear();
            incision?.Clear();
            aura?.Clear();
            eyeFlash = huntAge = auraDue = auraSparkDue = smokeDue = 0f;
            auraFed = statesFed = false;
        }

        public void Dispose()
        {
            layer.Dispose();
            hunt?.Dispose();
            incision?.Dispose();
            aura?.Dispose();
        }

        /// <summary>
        /// Every frame before <see cref="Step"/>: what is cut stays in the air unless a dash carries her, and a strike she walked out of draws nothing more. A shot already fired is drawn whole.
        /// </summary>
        public void Moving(bool dashing, bool walking)
        {
            layer.Riding = dashing;
            if (!walking) return;
            // Still the place and the turn of the last frame: the shot goes along the thrust, not where she walks.
            if (cast != null && (poseTime < 0f || poseIsTail)) // the posed series of D goes on with the next press
            {
                while (castIsShot && nextCue < cast.Length && cast[nextCue].Time <= castTime + ShotSeconds) cast[nextCue++].Run(this);
                cast = null;
            }
            layer.Detach(heroPosition, heroRotation);
        }

        /// <param name="dt">Seconds of her clock times the rate of the cast clip, so effects shrink with a faster cast.</param>
        public void Step(float dt, Vector3 position, Quaternion rotation, Camera view, bool visible)
        {
            // Between the blows of a series she snaps round to the target: what is already cut must not swing with her.
            if (poseTime >= 0f && Quaternion.Angle(heroRotation, rotation) > 10f) layer.Detach(heroPosition, heroRotation);
            heroPosition = position;
            heroRotation = rotation;
            camera = view;
            if (poseTime >= 0f) layer.PoseClock = Mathf.Max(castTime, poseTime); // outlives the last cue: its trails are still being drawn
            if (cast != null)
            {
                castTime = poseTime >= 0f ? Mathf.Max(castTime, poseTime) : castTime + dt;
                stepTime = dt;
                while (nextCue < cast.Length && cast[nextCue].Time <= castTime) cast[nextCue++].Run(this);
                if (nextCue >= cast.Length) cast = null;
            }
            if (!statesFed && eyeFlash > 0f) eyeFlash = Mathf.Max(0f, eyeFlash - dt);
            statesFed = false;
            layer.Step(dt, position, rotation, view, visible);
            StepAura(dt, visible);
        }

        /// <summary>A confirmed hit: the cross stays where the blow landed. <paramref name="direction"/> runs from her to the target.</summary>
        public void Hit(Vector3 point, float groundY, Vector3 direction, ValencinaStrike strike, float power = 1f)
        {
            bool golden = strike == ValencinaStrike.Golden, over = strike == ValencinaStrike.Overheat;
            float size = (golden ? 1.9f : 1.45f) * power;
            // The first frames: a flare and a gold cross, then the thin red one that stretches and goes out.
            Spark(point, Vector3.zero, size * 1.5f, golden ? Cream : over ? Scarlet : Hdr(0xFFC090, 2.6f), golden ? Gold : Scarlet);
            if (!over) Glow(point, size * 2.4f, 0.15f, 0f, golden ? Halo : RedHalo, golden ? HaloEnd : RedHaloEnd);
            if (golden) Cross(point, size * 0.85f, size * 1.05f, 0.34f, 0.10f, Gold, Amber, 0f);
            Cross(point, size * 1.2f, size * 1.9f, 0.24f, 0.38f, over ? Scarlet : Hdr(0xF8241F, 2.1f), over ? Wine : Scarlet, golden ? 0.03f : 0f);

            direction.y = 0f;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
            int stars = golden ? 14 : over ? 0 : 6, shards = golden ? 24 : over ? 8 : 15, flakes = golden ? 14 : 11;
            for (int i = 0; i < stars; i++)
                Spark(point + UnityEngine.Random.insideUnitSphere * (0.85f * size), direction * UnityEngine.Random.Range(0.4f, 2.4f), UnityEngine.Random.Range(0.30f, 0.80f), Cream, Amber);
            for (int i = 0; i < shards; i++)
            {
                var dir = (direction * 0.8f + UnityEngine.Random.insideUnitSphere).normalized;
                Shard(point + dir * 0.15f, dir * UnityEngine.Random.Range(5f, 13f), golden ? Cream : Hdr(0xFFC9A8, 2.4f), over ? Wine : Coral);
            }
            for (int i = 0; i < flakes; i++)
                Flake(point + UnityEngine.Random.insideUnitSphere * 0.4f, (direction * 1.4f + UnityEngine.Random.insideUnitSphere) * 3f, over);

            var ground = new Vector3(point.x, groundY, point.z);
            for (int i = 0; i < 4; i++)
                Smoke(ground + Vector3.up * (0.25f + i * 0.28f), Vector3.up * (0.9f + i * 0.25f), 0.40f, 1.0f, 0.5f);

            layer.Flash(point + Vector3.up * 0.3f, golden ? new Color(1f, 0.74f, 0.36f) : new Color(1f, 0.36f, 0.28f), (golden ? 11f : over ? 3f : 6f) * power, 7f, 0.24f);
            if (golden) StreakHit(point, ground, direction);
            if (!hitScratch) return;
            var scratch = layer.Ribbon(scratchMesh != null ? scratchMesh : scratchMesh = BuildScratch(), SkillFxLayer.Anchor.World, 0.65f);
            scratch.Position = ground + Vector3.up * 0.04f;
            scratch.Rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, UnityEngine.Random.Range(-9f, 9f), 0f);
            scratch.PathLength = ScratchLength;
            scratch.TrailLength = ScratchLength;
            scratch.Colors = SaberRamp;
            scratch.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
            scratch.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
            scratch.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            scratch.NoiseScale = new Vector4(0.45f, 1.1f, 0f, 0f);
            scratch.AgeCurve = ScratchAge;
            scratch.ErodeCurve = ScratchErode;
            scratch.Cover = 0.9f;
        }

        // ------------------------------------------------------------------ the shared language

        /// <summary>A spent round: a ball of fire at the scabbards, its streak behind her and arcs of wind.</summary>
        void Powder(Vector3 local, float power, bool fires = true)
        {
            bool spends = castSpendsRound && fires;
            if (windMesh == null) windMesh = BuildWind();
            var wind = layer.Ribbon(windMesh, SkillFxLayer.Anchor.Hero, 0.32f);
            wind.PathLength = WindLength;
            wind.TrailLength = WindLength * 0.95f;
            wind.HeadSpeed = WindLength / 0.14f;
            wind.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            wind.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            wind.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            wind.NoiseScale = new Vector4(0.3f, 0.6f, 0f, 0f);
            wind.Colors = WindRamp;
            wind.AgeCurve = WindAge;
            wind.AlphaCurve = WindAlpha;
            wind.Intensity = spends ? 1f : 0.7f;
            wind.Cover = 0.45f;
            if (!spends) return;

            var world = heroPosition + heroRotation * local;
            var ball = layer.Fire(SkillFxLayer.Anchor.Hero, 0.16f);
            ball.Position = local;
            ball.Rotation = Quaternion.Euler(0f, 0f, 90f);
            ball.SizeFrom = new Vector2(1.15f, 1.25f) * power;
            ball.SizeTo = new Vector2(2.0f, 2.1f) * power;
            Flames(ball, "LeiHeng/Fx_T_Shape_LineFlash_01", new Vector4(0.9f, 0.45f, 0.6f, 0f), new Vector4(0.35f, 0.5f, 0.35f, 0.06f));
            ball.AgeCurve = PuffAge;
            ball.ErodeCurve = PuffErode;

            var streak = layer.Fire(SkillFxLayer.Anchor.Hero, 0.28f);
            streak.Position = local + new Vector3(0f, -0.05f, -1.0f);
            streak.Axis = Vector3.back;
            streak.SizeFrom = new Vector2(1.5f, 1.0f) * power;
            streak.SizeTo = new Vector2(3.8f, 1.25f) * power;
            Flames(streak, "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.55f, 0.8f, -1.6f, 0f), new Vector4(0.8f, 0.45f, 0.5f, 0.10f));
            streak.AgeCurve = StreakAge;
            streak.ErodeCurve = StreakErode;
            streak.FadeIn = 0.04f;

            Glow(world, 3.6f * power, 0.12f, 0f, Halo, HaloEnd);
            for (int i = 0; i < 16; i++)
                Shard(world, heroRotation * new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.3f, 1f), -1.6f).normalized * UnityEngine.Random.Range(4f, 11f), Cream, Amber);
            for (int i = 0; i < 3; i++) Smoke(world - heroRotation * Vector3.forward * (0.6f + i * 0.6f), Vector3.up * 0.7f, 0.4f, 1.0f, 0.35f, 0.08f + i * 0.04f);
            layer.Flash(world, new Color(1f, 0.66f, 0.30f), 8f * power, 6f, 0.18f);
        }

        static void Flames(SkillFxLayer.Elem e, string shape, Vector4 noise, Vector4 chev)
        {
            e.Shape = SkillFxLayer.Texture(shape);
            e.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_21_hw");
            e.ChevTex = SkillFxLayer.Texture(Folder + "FX_T_Noise_Sheephorn_Pattern1");
            e.NoiseScale = noise;
            e.Chev = chev;
            e.Colors = FireRamp;
            e.Cover = 0.85f;
        }

        /// <param name="size">Width of the trail and of its glow; the path itself is the blade's and never grows past the hit zone. One value per sweep.</param>
        void Swing(string id, float power, AnimationCurve alpha = null, float lean = Lean, float longest = 8.4f, float hold = 0f, float size = 1f)
        {
            var t = GetTrail(id, size);
            if (t == null) return;
            var sweep = t.Sweep;
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat;
            float tilt = TiltFor(t.Normal, lean);

            float life = t.Erode.keys[t.Erode.length - 1].time;
            var band = layer.Ribbon(t.Band, SkillFxLayer.Anchor.Hero, life);
            Follow(band, sweep, tilt);
            band.TrailLength = Mathf.Min(sweep.length * 1.12f, longest);
            band.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            band.ShapeRect = new Vector4(0.10f, 0.93f, 0.10f, 0.885f);
            band.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            band.NoiseScale = new Vector4(0.30f, 0.9f, 0f, 0f);
            band.ChevTex = SkillFxLayer.Texture(Folder + "FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            band.Chev = t.Rapier ? new Vector4(2.1f, 0.25f, 0.8f, 0.45f) : new Vector4(1.45f, 0.5f, 1f, 0.50f);
            band.Colors = t.Rapier ? RapierRamp : SaberRamp;
            band.AgeCurve = t.Age[(int)castStrike];
            band.ErodeCurve = t.Erode;
            band.Intensity = golden ? 1.1f : over ? 0.8f : 0.95f;
            band.AlphaCurve = alpha;
            band.Cover = 0.92f;
            band.Hold = hold;

            var arcs = layer.Ribbon(t.Crescents, SkillFxLayer.Anchor.Hero, life + 0.12f);
            Follow(arcs, sweep, tilt);
            arcs.TrailLength = band.TrailLength * 0.85f;
            arcs.GrowTo = 0.24f;
            arcs.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            arcs.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            arcs.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            arcs.NoiseScale = new Vector4(0.25f, 0.5f, 0f, 0f);
            arcs.Colors = CrescentRamp;
            arcs.AgeCurve = t.CrescentAge;
            arcs.ErodeCurve = t.CrescentErode;
            arcs.Intensity = golden ? 1.1f : over ? 0.6f : 0.85f;
            arcs.Cover = 0.8f;
            arcs.Hold = hold;
            if (alpha == null) StreakSwing(t, tilt, longest, hold);

            // Shards and flakes leave the outer edge of the trail along the blade's motion.
            float span = sweep.end - sweep.start;
            int shards = Mathf.RoundToInt((golden ? 20 : over ? 5 : 11) * power), flakes = Mathf.RoundToInt((golden ? 14 : 12) * power), stars = over ? 0 : Mathf.RoundToInt((golden ? 9 : 4) * power);
            for (int i = 0; i < shards + flakes + stars; i++)
            {
                float f = UnityEngine.Random.Range(0.25f, 1f), at = f * sweep.length;
                var tip = sweep.TipAt(at);
                var along = heroRotation * (sweep.TipAt(at + 0.15f) - sweep.TipAt(at - 0.15f)).normalized;
                var outward = heroRotation * (tip - sweep.centre).normalized;
                var pos = heroPosition + heroRotation * tip - outward * UnityEngine.Random.Range(0f, t.Rapier ? 0.15f : 0.4f);
                if (i >= shards + flakes) Spark(pos + UnityEngine.Random.insideUnitSphere * 0.3f, along * 1.2f + outward * 1.2f, UnityEngine.Random.Range(0.25f, 0.55f), golden ? Cream : Hdr(0xFFD0A0, 2.4f), golden ? Amber : Coral, f * span);
                else if (i < shards) Shard(pos, along * UnityEngine.Random.Range(1.5f, 4f) + outward * UnityEngine.Random.Range(1.5f, 4f), golden ? Cream : Hdr(0xFFC9A8, 1.8f), over ? Wine : Coral, f * span);
                else Flake(pos, along * 1.6f + outward * 0.8f, over, f * span + 0.03f);
            }
            // A dimmed sweep (alpha) is no blow: no glow either.
            if (!over && !t.Rapier && alpha == null)
            {
                var middle = heroPosition + heroRotation * sweep.centre;
                Glow(middle, 6.4f * size, (golden ? 0.20f : 0.16f) + hold, span * 0.35f, golden ? Halo : RedHalo, golden ? HaloEnd : RedHaloEnd, true);
                layer.Flash(middle, golden ? new Color(1f, 0.74f, 0.36f) : new Color(1f, 0.32f, 0.26f), golden ? 8f * size : 4f, 6.5f, 0.20f + hold);
            }
            if (over && !t.Rapier)
                for (int i = 0; i < 3; i++)
                    Smoke(heroPosition + heroRotation * sweep.TipAt(sweep.length * (0.4f + i * 0.25f)), Vector3.up * 0.6f, 0.35f, 0.85f, 0.45f, span * (0.4f + i * 0.25f));
        }

        void Glow(Vector3 at, float size, float life, float delay, Color from, Color to, bool carried = false) => layer.Emit(new SkillFxLayer.Sprite
        {
            Tile = Tile.Dot, Position = at, SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 1.2f), Delay = delay, Life = life, From = from, To = to, Carried = carried,
        });

        /// <summary>A four-pointed star that flares and shrinks.</summary>
        void Spark(Vector3 at, Vector3 velocity, float size, Color from, Color to, float delay = 0f) => layer.Emit(new SkillFxLayer.Sprite
        {
            Tile = Tile.Star, Position = at, Velocity = velocity, Drag = 4f, Delay = delay, SizeFrom = Vector2.one * size, SizeTo = Vector2.one * (size * 0.25f),
            Life = UnityEngine.Random.Range(0.20f, 0.42f), Roll = UnityEngine.Random.Range(-12f, 12f), From = from, To = to, Cover = 0.2f,
        });

        void Follow(SkillFxLayer.Elem e, BladePathSet.Sweep sweep, float tilt)
        {
            e.Sweep = sweep;
            e.PathLength = sweep.length;
            e.Pivot = sweep.centre;
            e.Tilt = tilt;
            e.Posed = poseTime >= 0f;
            e.Age = e.Posed ? 0f : castTime - stepTime - sweep.start; // the layer adds this frame itself: the head stays on the blade at any frame rate
        }

        /// <summary>
        /// A vertical wheel turns into a line when she strikes straight up or down the screen: lean it just enough to
        /// read as a ring. From the side it keeps the exact plane of the blade.
        /// </summary>
        float TiltFor(Vector3 normal, float lean)
        {
            if (camera == null || Mathf.Abs(normal.x) < 0.6f) return 0f;
            // Her right side turned towards the camera: the wheel leans away from it, its far edge up the screen.
            float side = Vector3.Dot(heroRotation * Vector3.right, -camera.transform.forward);
            return (side >= -0.05f ? -1f : 1f) * lean * Mathf.Deg2Rad;
        }

        void Cross(Vector3 at, float from, float to, float thick, float life, Color a, Color b, float delay)
        {
            float lean = UnityEngine.Random.Range(-5f, 5f);
            for (int i = 0; i < 2; i++)
            {
                float arm = i == 0 ? 1.25f : 0.95f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Cross, Position = at, Roll = (i == 0 ? 96f : 10f) + lean, Delay = delay, Life = life,
                    SizeFrom = new Vector2(from * arm, thick * 1.5f), SizeTo = new Vector2(to * arm, thick * 0.6f), From = a, To = b, Cover = 1f,
                });
            }
        }

        void Shard(Vector3 at, Vector3 velocity, Color from, Color to, float delay = 0f)
        {
            float len = UnityEngine.Random.Range(0.20f, 0.50f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot, Stretch = true, Position = at, Velocity = velocity, Drag = 5f, Gravity = 2f, Delay = delay,
                SizeFrom = new Vector2(0.075f, len), SizeTo = new Vector2(0.05f, len * 0.5f), Life = UnityEngine.Random.Range(0.18f, 0.38f),
                From = from, To = to, Cover = 0.3f,
            });
        }

        void Flake(Vector3 at, Vector3 velocity, bool over, float delay = 0f)
        {
            float s = UnityEngine.Random.Range(0.13f, 0.32f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = (Tile)((int)Tile.Flake0 + UnityEngine.Random.Range(0, 4)), Position = at, Velocity = velocity, Drag = 3f, Gravity = 1.2f, Delay = delay,
                SizeFrom = Vector2.one * s, SizeTo = Vector2.one * (s * 0.45f), Life = UnityEngine.Random.Range(0.28f, 0.55f),
                Roll = UnityEngine.Random.Range(0f, 360f), Spin = UnityEngine.Random.Range(-240f, 240f),
                From = over ? Scarlet : FlakeColors[UnityEngine.Random.Range(0, 3)], To = Wine, Cover = 0.95f,
            });
        }

        void Smoke(Vector3 at, Vector3 velocity, float from, float to, float alpha, float delay = 0f)
        {
            var c = Brown; c.a = alpha;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Smoke, Position = at, Velocity = velocity, Drag = 2.5f, Delay = delay, SizeFrom = Vector2.one * from, SizeTo = Vector2.one * to,
                Life = UnityEngine.Random.Range(0.35f, 0.50f), Roll = UnityEngine.Random.Range(0f, 360f), Spin = 40f, From = c, To = c, Cover = 1f,
            });
        }

        // ------------------------------------------------------------------ meshes

        static BladePathSet LoadBladePaths()
        {
            if (!bladePathsLoaded)
            {
                bladePathsLoaded = true;
                bladePaths = Resources.Load<BladePathSet>("Vfx/" + Folder + "blade_paths");
            }
            return bladePaths;
        }

        static Trail GetTrail(string id, float size)
        {
            var key = (id, Mathf.RoundToInt(size * 1000f));
            if (trails.TryGetValue(key, out var t) && t.Band != null && t.Crescents != null) return t;
            var set = LoadBladePaths();
            var sweep = set != null ? set.Find(id) : null;
            if (sweep == null) { Debug.LogWarning("Missing blade path: " + id); return null; }

            t = new Trail { Sweep = sweep, Rapier = id.Contains("rapier") };
            int n = sweep.tips.Length;
            for (int i = 1; i < n; i++) t.Normal += Vector3.Cross(sweep.tips[i - 1] - sweep.centre, sweep.tips[i] - sweep.centre);
            t.Normal = t.Normal.normalized;

            float width = (t.Rapier ? RapierWidth : SaberWidth) * size;
            var inner = new Vector3[n]; var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var back = (sweep.roots[i] - sweep.tips[i]).normalized;
                inner[i] = sweep.tips[i] + back * width;
                outer[i] = sweep.tips[i] - back * 0.05f;
            }
            Begin(out var v, out var uv, out var uv1, out var tris);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, sweep.length);
            t.Band = SkillFxLayer.BuildMesh(id, v, uv, uv1, tris);

            Begin(out v, out uv, out uv1, out tris);
            int arcs = t.Rapier ? 2 : 3;
            for (int a = 0; a < arcs; a++)
            {
                var turn = Quaternion.AngleAxis((a - 1) * 9f, Vector3.Cross(t.Normal, Vector3.up).normalized);
                float scale = 1.06f + a * 0.08f, half = (0.075f - a * 0.012f) * 0.5f;
                inner = new Vector3[n]; outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var rel = turn * (sweep.tips[i] - sweep.centre) * scale;
                    var dir = rel.normalized * half;
                    inner[i] = sweep.centre + rel - dir;
                    outer[i] = sweep.centre + rel + dir;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, sweep.length, a * 0.55f, 1f - a * 0.15f);
            }
            t.Crescents = SkillFxLayer.BuildMesh(id + " arcs", v, uv, uv1, tris);

            // Seconds from the start of the sweep. d keeps the hot phase alive until the blade lands.
            float d = Mathf.Max(0f, sweep.end - sweep.start - 0.09f) * 0.8f;
            t.Age[(int)ValencinaStrike.Golden] = t.Rapier
                ? Line(0f, 0f, 0.13f + d, 0.06f, 0.21f + d, 0.36f, 0.30f + d, 0.70f, 0.39f + d, 1f)
                : Line(0f, 0f, 0.065f + d, 0.02f, 0.095f + d, 0.25f, 0.13f + d, 0.48f, 0.23f + d, 0.64f, 0.29f + d, 0.82f, 0.38f + d, 1f);
            t.Age[(int)ValencinaStrike.Normal] = t.Rapier
                ? Line(0f, 0.30f, 0.12f + d, 0.40f, 0.21f + d, 0.62f, 0.31f + d, 0.92f)
                : Line(0f, 0.40f, 0.12f + d, 0.50f, 0.19f + d, 0.68f, 0.26f + d, 0.86f, 0.33f + d, 1f);
            t.Age[(int)ValencinaStrike.Overheat] = Line(0f, 0.72f, 0.12f + d, 0.82f, 0.24f + d, 1f);
            t.Erode = Line(0f, 0f, 0.14f + d, 0f, 0.25f + d, 0.36f, 0.40f + d, 1f);
            t.CrescentAge = Line(0f, 0f, 0.10f + d, 0.25f, 0.26f + d, 0.75f, 0.44f + d, 1f);
            t.CrescentErode = Line(0f, 0f, 0.20f + d, 0.10f, 0.50f + d, 1f);
            return trails[key] = t;
        }

        const float WindLength = 4f, ScratchLength = 1.9f;

        /// <summary>Two pairs of crossing wind lines from behind her to the front (Skill 1 L29-39).</summary>
        static Mesh BuildWind()
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            Arc(new Vector3(0.35f, 1.35f, -2.3f), new Vector3(0.5f, 1.9f, -0.8f), new Vector3(0.1f, 1.1f, 0.4f), new Vector3(-0.2f, 0.45f, 1.3f), 0.09f, 0f);
            Arc(new Vector3(-0.35f, 0.55f, -2.2f), new Vector3(-0.6f, 0.15f, -0.9f), new Vector3(-0.2f, 0.9f, 0.4f), new Vector3(0.25f, 1.5f, 1.2f), 0.08f, 0.35f);
            Arc(new Vector3(-0.6f, 1.2f, -1.9f), new Vector3(-0.9f, 1.5f, -0.6f), new Vector3(-0.5f, 1.2f, 0.5f), new Vector3(0.1f, 0.6f, 1.25f), 0.06f, 0.6f);
            return SkillFxLayer.BuildMesh("Valencina wind", v, uv, uv1, tris);

            void Arc(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float lag) => AddCurve(v, uv, uv1, tris, a, b, c, d, width, WindLength, lag);
        }

        static void AddCurve(List<Vector3> v, List<Vector2> uv, List<Vector2> uv1, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float length, float lag)
        {
            const int n = 28;
            var inner = new Vector3[n]; var outer = new Vector3[n];
            // Faces the top camera and the side at once, so the line never vanishes edge-on.
            var across = new Vector3(0.65f, 0.75f, 0f).normalized * (width * 0.5f);
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f), g = 1f - f;
                var p = a * (g * g * g) + b * (3f * g * g * f) + c * (3f * g * f * f) + d * (f * f * f);
                inner[i] = p - across; outer[i] = p + across;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag);
        }

        static Mesh BuildScratch()
        {
            const int n = 8;
            var inner = new Vector3[n]; var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float z = (i / (n - 1f) - 0.5f) * ScratchLength;
                inner[i] = new Vector3(-0.15f, 0f, z); outer[i] = new Vector3(0.15f, 0f, z);
            }
            Begin(out var v, out var uv, out var uv1, out var tris);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, ScratchLength);
            return SkillFxLayer.BuildMesh("Valencina scratch", v, uv, uv1, tris);
        }

        static void Begin(out List<Vector3> v, out List<Vector2> uv, out List<Vector2> uv1, out List<int> tris)
        {
            v = new List<Vector3>(); uv = new List<Vector2>(); uv1 = new List<Vector2>(); tris = new List<int>();
        }

        static Color Hdr(int rgb, float brightness) => SkillFxLayer.Ramp.Hdr(rgb, brightness);

        /// <summary>Straight segments through time/value pairs.</summary>
        static AnimationCurve Line(params float[] tv)
        {
            var keys = new Keyframe[tv.Length / 2];
            for (int i = 0; i < keys.Length; i++)
            {
                float t = tv[i * 2], v = tv[i * 2 + 1];
                float slopeIn = i > 0 ? (v - tv[i * 2 - 1]) / (t - tv[i * 2 - 2]) : 0f;
                float slopeOut = i < keys.Length - 1 ? (tv[i * 2 + 3] - v) / (tv[i * 2 + 2] - t) : 0f;
                keys[i] = new Keyframe(t, v, slopeIn, slopeOut);
            }
            return new AnimationCurve(keys);
        }
    }
}
