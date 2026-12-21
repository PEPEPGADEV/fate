using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira G Combo (<see cref="KiraCombo"/> — Third Bomb: Bites the Dust):
    /// expressive non-T-pose JoJo animations, full 5-act 3D Cosmic Universe cinematic (<see cref="KiraBtdCinematicView"/>),
    /// post-rewind hero temporal trails, ornate antique-gold &amp; royal-violet 12-hour fate clocks,
    /// doomed eye/skull crown, echo explosions, and a massive multi-layered ASBR Final Cataclysm.
    /// Zero Kosaku Kawajiri cut-ins or Hayato voice tracks are ever loaded or played here.
    /// </summary>
    internal sealed class KiraComboView : IKiraAbilityView
    {
        const float RewindRimFlashDuration = 0.72f;
        const float MusicGain = 0.56f;
        const float MusicFadeOutDuration = 0.50f;
        const int MaxActiveBursts = 16;
        const int MaxRewindTrails = 12;

        enum BurstKind : byte
        {
            ImplantPulse = 0,
            RewindVortex = 1,
            EchoShatter = 2,
            FinalCataclysm = 3,
        }

        struct ClockBurst
        {
            public BurstKind Kind;
            public Vector3 GroundPos;
            public float Elapsed;
            public float Duration;
            public float SeedAngle;
        }

        struct CataclysmCrater
        {
            public Vector3 GroundPos;
            public float Elapsed;
            public float Duration;
            public float Seed;
        }

        struct RewindHeroTrail
        {
            public Vector3 OldPos;
            public Vector3 NewPos;
            public float Elapsed;
            public float Duration;
        }

        readonly KiraExplosionVfx explosions;
        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly KiraBtdCinematicView cinematic;
        readonly List<ClockBurst> activeBursts = new List<ClockBurst>(MaxActiveBursts);
        readonly List<CataclysmCrater> craters = new List<CataclysmCrater>(4);
        readonly List<RewindHeroTrail> rewindTrails = new List<RewindHeroTrail>(MaxRewindTrails);

        bool comboMusicPlaying;
        float musicFadeOutRemaining = -1f;
        float rewindFlashRemaining;
        float poseHoldRemaining;
        float animClock;
        long lastCinematicTick = -1;
        long lastRewindTick = -1;
        long lastFinalTick = -1;
        int localClockBeat = -1;

        public bool IsComboMusicActive => comboMusicPlaying || musicFadeOutRemaining > 0f;

        public KiraComboView(KiraExplosionVfx explosions, BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons = null)
        {
            this.explosions = explosions;
            this.katakana = katakana;
            this.ribbons = ribbons;
            cinematic = new KiraBtdCinematicView(katakana);
        }

        public void OnMarkSeen(Unit unit, UnitViews.Entry e, bool resetActive)
        {
            if (!resetActive) return;
            activeBursts.Clear();
            craters.Clear();
            rewindTrails.Clear();
            rewindFlashRemaining = 0f;
            poseHoldRemaining = 0f;
            lastCinematicTick = lastRewindTick = lastFinalTick = -1;
            localClockBeat = -1;

            var g = KiraCombo.Of(unit);
            bool inActiveCombo = unit != null && unit.IsAlive && g != null
                && (g.Stage == KiraBtdStage.Cinematic || g.Stage == KiraBtdStage.FateLoop);
            if (!inActiveCombo)
            {
                cinematic.Clear();
                StopComboMusicImmediate(e);
            }
        }

        public void OnCleanup(UnitViews.Entry e, int entryIndex)
        {
            StopComboMusicImmediate(e);
            cinematic.Dispose();
            Clear();
        }

        public void OnPauseChanged(UnitViews.Entry e, bool paused)
        {
            if (e?.ComboMusic == null) return;
            if (paused)
            {
                if (e.ComboMusic.isPlaying) e.ComboMusic.Pause();
            }
            else if (comboMusicPlaying || musicFadeOutRemaining > 0f)
            {
                e.ComboMusic.UnPause();
            }
        }

        public bool TryGetRewindStatusStyle(out Color fill, out Color rim, out float rimPower)
        {
            if (rewindFlashRemaining > 1e-3f)
            {
                float k = Mathf.Clamp01(rewindFlashRemaining / RewindRimFlashDuration);
                float pulse = 0.84f + 0.16f * Mathf.Sin(animClock * 24f);
                fill = new Color(1.00f, 0.54f, 0.92f, 0.22f * k * pulse);
                rim = Color.Lerp(
                    new Color(1.00f, 0.44f, 0.92f, 0.92f * k),
                    new Color(1.00f, 0.90f, 0.36f, 0.98f),
                    0.55f + 0.35f * Mathf.Sin(animClock * 18f));
                rimPower = Mathf.Lerp(2.3f, 1.55f, k);
                return true;
            }
            fill = rim = default;
            rimPower = 0f;
            return false;
        }

        public void Clear()
        {
            activeBursts.Clear();
            craters.Clear();
            rewindTrails.Clear();
            rewindFlashRemaining = 0f;
            poseHoldRemaining = 0f;
            animClock = 0f;
            lastCinematicTick = lastRewindTick = lastFinalTick = -1;
            localClockBeat = -1;
            cinematic.Clear();
        }

        public void Dispose()
        {
            cinematic.Dispose();
            Clear();
        }

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            bool paused = world != null && world.Paused;
            float realDt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);

            if (rewindFlashRemaining > 0f)
                rewindFlashRemaining = Mathf.Max(0f, rewindFlashRemaining - realDt);

            StepComboMusic(owner, e, kira, hidden, paused, realDt);

            if (kira == null || !kira.IsAlive || e == null)
            {
                poseHoldRemaining = 0f;
                return false;
            }

            var activeG = KiraCombo.Of(kira);
            if (activeG != null && activeG.Stage == KiraBtdStage.Cinematic)
            {
                if (!hidden && e.Animation != null)
                {
                    string poseClip = KiraLoadoutView.ResolveExactClip(e.Animation, "hha_start", "thumb_click", "jojo_pose_2");
                    if (poseClip != null && e.Clip != poseClip)
                    {
                        e.ActionBaseRate = 1.0f;
                        e.ActionRemaining = Mathf.Max(0.40f, activeG.StageRemaining);
                        e.PlayOutRate = -1f;
                        UnitViews.PlayFromStart(e, poseClip, 1.0f, 1.0f, fadeOverride: 0.06f);
                    }
                }
                return true;
            }

            // Use Kira's real animated clips (jojo_pose_2 / thumb_click / hha_start) — NEVER 1-frame btd_* T-pose stubs!
            if (!hidden && kira.Casting is KiraCombo castingG && castingG.Stage == KiraBtdStage.None)
            {
                if (e.Animation != null)
                {
                    string castClip = KiraLoadoutView.ResolveExactClip(e.Animation, "jojo_pose_2", "thumb_click", "hha_start");
                    if (castClip != null && e.Clip != castClip)
                    {
                        float rate = 1.45f;
                        e.ActionBaseRate = rate;
                        e.ActionRemaining = Mathf.Max(0.24f, kira.CastRemaining + 0.08f);
                        e.PlayOutRate = -1f;
                        UnitViews.PlayFromStart(e, castClip, rate * kira.TimeScale, kira.TimeScale, fadeOverride: 0.06f);
                    }
                }
                return true;
            }

            if (poseHoldRemaining > 0f)
            {
                poseHoldRemaining = Mathf.Max(0f, poseHoldRemaining - dt);
                if (kira.Casting != null || kira.Dash != null || kira.IsStunned || kira.MoveTarget.HasValue)
                {
                    poseHoldRemaining = 0f;
                    return false;
                }
                return !hidden && poseHoldRemaining > 0f && e.ActionRemaining > 0f;
            }

            return false;
        }

        public void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused)
        {
            if (owner == null || world == null || kira == null) return;
            float realDt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            float stepDt = paused ? 0f : dt;
            animClock += stepDt;

            var combo = KiraCombo.Of(kira);

            // Step & render the full 5-act 3D Cosmic Universe cinematic whenever Stage == Cinematic (and fade post-rewind veil).
            cinematic.StepAndRender(owner, e, world, kira, combo, e != null && e.HiddenByFog, realDt, paused);
            if (cinematic.IsTheaterActive)
                return;

            for (int i = craters.Count - 1; i >= 0; i--)
            {
                var c = craters[i];
                c.Elapsed += stepDt;
                if (c.Elapsed >= c.Duration) { craters.RemoveAt(i); continue; }
                craters[i] = c;
                KiraWorldVfx.DrawScorchCrater(c.GroundPos, 2.85f, c.Elapsed / c.Duration, c.Seed, 1.65f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrViolet);
            }

            StepAndDrawRewindTrails(stepDt);
            StepAndDrawTransientBursts(stepDt);

            // Beat 1 — Secret Implanted Host Ward (strictly visible ONLY to Kira's team!).
            bool isAllyViewer = ownUnit == null || ownUnit.Team == kira.Team;
            if (isAllyViewer && kira.IsAlive && combo != null && combo.Stage == KiraBtdStage.Implanted)
                DrawAllyImplantWard(owner, e, world, kira, combo);

            // Beat 3 — Ornate 4.0s Golden 12-Hour Fate Clock under every doomed victim!
            if (kira.IsAlive)
                DrawFateLoopClocks(owner, world, kira, ownUnit);
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden)
        {
            if (hidden || e?.Animation == null || !(ability is KiraCombo g) || g.Stage != KiraBtdStage.None)
                return;

            PlayHeroPose(e, kira, rate: 1.45f, duration: Mathf.Max(0.28f, g.CastTimeFor(kira) + 0.08f),
                "jojo_pose_2", "thumb_click", "hha_start");
        }

        public bool OnCue(
            UnitViews owner,
            UnitViews.Entry e,
            Unit kira,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool cuePosVisible,
            Vector3 worldPos,
            Vector3 casterFwd)
        {
            if (KiraCue.TryUnpackRewindTrail(ev.SecondaryId, out int rewoundUnitId))
            {
                SpawnRewindTrail(owner, kira, rewoundUnitId, ev.Position);
                return true;
            }

            switch (ev.SecondaryId)
            {
                case KiraCue.BtdImplant:
                {
                    var world = owner?.boundClient?.World;
                    var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
                    bool allyViewer = ownUnit == null || ownUnit.Team == kira.Team;

                    if (allyViewer)
                    {
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceGBtdImplant);
                        KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxStandAppear, 0.44f);
                    }
                    if (!hidden && e != null)
                        PlayHeroPose(e, kira, rate: 1.35f, duration: 0.42f, "thumb_click", "jojo_pose_2", "hha_start");

                    if (allyViewer)
                    {
                        SpawnBurst(BurstKind.ImplantPulse, worldPos, duration: 0.54f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.95f, Vector3.up, 10, 1.8f, 4.2f, 0.9f,
                            0.085f, 0.28f, 0.22f, 0.38f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrViolet, KiraWorldVfx.InkPlum, gravity: 1.5f);
                    }
                    return true;
                }

                case KiraCue.BtdCinematicStart:
                {
                    if (ev.Tick == lastCinematicTick) return true;
                    lastCinematicTick = ev.Tick;
                    localClockBeat = -1;

                    bool suppressGlobal = owner != null && owner.ShouldSuppressGlobalComboCue(kira, hidden);
                    var world = owner?.boundClient?.World;
                    bool paused = world != null && world.Paused;
                    if (!suppressGlobal)
                        StartComboMusic(e, paused);
                    return true;
                }

                case KiraCue.BtdTriggerEye:
                case KiraCue.BtdWorldRewound:
                {
                    if (ev.Tick == lastRewindTick) return true;
                    lastRewindTick = ev.Tick;
                    localClockBeat = -1;

                    TriggerWorldRewindPresentation(owner, e, kira, hidden, cuePosVisible, worldPos);
                    return true;
                }

                case KiraCue.BtdEchoBlast:
                {
                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire4, worldPos, kira, 0.86f, pitchScale: 1.12f);
                        explosions?.SpawnExplosion(worldPos + Vector3.up * 0.90f, radiusMeters: 2.25f, tier: KiraBlastTier.Small, grounded: false, durationScale: 0.86f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.95f, Vector3.up, 12, 3.2f, 8.0f, 1.15f,
                            0.095f, 0.34f, 0.16f, 0.32f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrViolet, KiraWorldVfx.InkPlum, gravity: 6.5f);
                    }
                    return true;
                }

                case KiraCue.BtdFinalExplosion:
                {
                    BeginComboMusicFadeOut();

                    bool firstFinal = lastFinalTick != ev.Tick && (!hidden || cuePosVisible);
                    if (firstFinal) lastFinalTick = ev.Tick;
                    if (firstFinal && !hidden && e != null)
                    {
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceGBtdName, KiraAudioBank.DefaultVoiceVolume * 1.10f);
                        PlayHeroPose(e, kira, rate: 1.25f, duration: 0.50f, "thumb_click", "jojo_pose_2", "hha_start");
                    }
                    else if (firstFinal && cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.VoiceGBtdName, worldPos, kira, KiraAudioBank.DefaultVoiceVolume, spatial: false);
                    }

                    if (cuePosVisible)
                    {
                        if (firstFinal)
                            KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxBtdCataclysm, worldPos, kira, 0.88f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 0.96f, pitchScale: 0.86f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, worldPos, kira, 0.78f);

                        explosions?.SpawnExplosion(worldPos + Vector3.up * 1.05f, radiusMeters: 4.90f, tier: KiraBlastTier.Massive, grounded: true, durationScale: 1.25f);
                        SpawnBurst(BurstKind.FinalCataclysm, worldPos, duration: 0.76f);
                        if (craters.Count >= 4) craters.RemoveAt(0);
                        craters.Add(new CataclysmCrater
                        {
                            GroundPos = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z),
                            Elapsed = 0f,
                            Duration = 1.90f,
                            Seed = (Time.frameCount * 0.41f) % 10f,
                        });
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 1.0f, Vector3.up, 28, 5.0f, 14.5f, 1.2f,
                            0.125f, 0.58f, 0.24f, 0.52f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 8.5f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 1.5f, new Color(1.0f, 0.62f, 0.92f), 14.0f, 10.5f, 0.30f);

                        if (firstFinal) FollowCamera.Shake(3.8f, 0.16f);

                        if (firstFinal && katakana != null)
                        {
                            katakana.SpawnGlyph(
                                BrunoKatakanaVfx.Glyph.Do,
                                worldPos + new Vector3(-0.38f, 1.45f, 0.15f),
                                new Vector3(-1.15f, 1.95f, 0.25f),
                                BrunoKatakanaVfx.Palette.ZipperGold,
                                size: 1.55f * 0.86f,
                                duration: 0.96f,
                                tiltDeg: -13f,
                                tremorAmp: 0.044f);
                        }
                    }
                    return true;
                }

                case KiraCue.BtdLoopBroken:
                case KiraCue.BtdCancel:
                {
                    BeginComboMusicFadeOut();
                    cinematic.ResetPlaybackState();

                    if (!hidden || own)
                    {
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceRelease);
                        KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxStandDisappear, 0.92f);
                    }
                    return true;
                }

                default:
                    return false;
            }
        }

        void TriggerWorldRewindPresentation(
            UnitViews owner,
            UnitViews.Entry e,
            Unit kira,
            bool hidden,
            bool cuePosVisible,
            Vector3 worldPos)
        {
            bool suppressGlobal = owner != null && owner.ShouldSuppressGlobalComboCue(kira, hidden);
            var world = owner?.boundClient?.World;
            bool paused = world != null && world.Paused;

            rewindFlashRemaining = RewindRimFlashDuration;

            if (!hidden && e != null)
                PlayHeroPose(e, kira, rate: 1.20f, duration: 0.58f, "thumb_click", "victory", "hha_start");

            if (!suppressGlobal)
            {
                // Seamless white-gold temporal veil clearing back into the rewound Fuyuki arena (NO Kosaku 2D CutInOverlay!).
                cinematic.BeginPostRewindVeil();
                if (!comboMusicPlaying)
                    StartComboMusic(e, paused);
                FollowCamera.Shake(3.2f, 0.16f);
            }

            if (cuePosVisible || !hidden)
            {
                Vector3 center = !hidden && e?.Transform != null ? e.Transform.position : worldPos;
                SpawnBurst(BurstKind.RewindVortex, center, duration: 0.95f);
                ribbons?.EmitBurstSparks(
                    center + Vector3.up * 1.0f, Vector3.up, 24, 3.5f, 10.5f, 1.2f,
                    0.105f, 0.48f, 0.25f, 0.58f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrViolet, KiraWorldVfx.InkPlum, gravity: 2.0f);
                KiraWorldVfx.FlashLight(center + Vector3.up * 1.4f, new Color(0.95f, 0.68f, 1.0f), 12.5f, 9.5f, 0.30f);
            }
        }

        void SpawnRewindTrail(UnitViews owner, Unit kira, int rewoundUnitId, System.Numerics.Vector2 oldSimPos)
        {
            var world = owner?.boundClient?.World;
            if (world == null || rewoundUnitId < 0) return;
            var u = world.GetUnit(rewoundUnitId);
            if (u == null || !u.IsAlive) return;
            var ownUnit = owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
            if (!UnitViews.IsUnitVisibleInView(world, u, ownUnit)) return;

            Vector3 oldWorld = WorldScale.ToWorld(oldSimPos) + Vector3.up * 0.95f;
            Vector3 newWorld = ResolveSmoothUnitPos(owner, u) + Vector3.up * 0.95f;
            if ((oldWorld - newWorld).sqrMagnitude < 0.20f) return;

            if (rewindTrails.Count >= MaxRewindTrails) rewindTrails.RemoveAt(0);
            rewindTrails.Add(new RewindHeroTrail
            {
                OldPos = oldWorld,
                NewPos = newWorld,
                Elapsed = 0f,
                Duration = 0.92f,
            });
            SpawnBurst(BurstKind.RewindVortex, newWorld, duration: 0.68f);
        }

        void StepAndDrawRewindTrails(float dt)
        {
            for (int i = rewindTrails.Count - 1; i >= 0; i--)
            {
                var tr = rewindTrails[i];
                tr.Elapsed += dt;
                if (tr.Elapsed >= tr.Duration)
                {
                    rewindTrails.RemoveAt(i);
                    continue;
                }
                rewindTrails[i] = tr;

                float p = Mathf.Clamp01(tr.Elapsed / tr.Duration);
                float fade = 1f - p;
                float zip = 1f - Mathf.Pow(1f - Mathf.Clamp01(p * 1.45f), 3f);

                // Golden-violet cosmic time-ribbon pulling backward from erased future position -> rewound position!
                Vector3 head = Vector3.Lerp(tr.OldPos, tr.NewPos, zip);
                Vector3 tail = Vector3.Lerp(tr.OldPos, head, Mathf.Clamp01(p * 0.85f));
                KiraWorldVfx.DrawStreak(head, tail, Mathf.Lerp(0.32f, 0.08f, p), WithAlpha(KiraWorldVfx.HdrBrightGold, fade * 0.94f), KiraWorldVfx.InkPlum, cover: 0.58f);
                KiraWorldVfx.DrawStreak(tr.NewPos, tr.OldPos, 0.14f * fade, WithAlpha(KiraWorldVfx.HdrViolet, fade * 0.65f), KiraWorldVfx.InkPlum, cover: 0.42f);
                KiraWorldVfx.DrawGlint(head, 1.15f * fade, KiraWorldVfx.HdrBrightGold, roll: -p * 240f, cover: 0.55f, contrast: KiraWorldVfx.InkPlum);
                KiraWorldVfx.DrawGlint(tr.OldPos, 0.80f * fade * fade, KiraWorldVfx.HdrMagenta, roll: p * 120f, cover: 0.45f, contrast: KiraWorldVfx.InkPlum);
            }
        }

        void DrawAllyImplantWard(UnitViews owner, UnitViews.Entry kiraEntry, Simulation world, Unit kira, KiraCombo combo)
        {
            var host = combo.ImplantedHostId >= 0 ? world.GetUnit(combo.ImplantedHostId) : kira;
            if (host == null || !host.IsAlive) host = kira;

            Vector3 hostPos = ResolveSmoothUnitPos(owner, host);
            Vector3 wardCenter = new Vector3(hostPos.x, WorldScale.GroundY(hostPos.x, hostPos.z) + 0.048f, hostPos.z);

            float remFrac = Mathf.Clamp01(combo.StageRemaining / Mathf.Max(0.1f, combo.ImplantDuration));
            float pulse = 0.86f + 0.14f * Mathf.Sin(animClock * 7.5f);

            Color gold = Color.Lerp(KiraWorldVfx.HdrCrimson, KiraWorldVfx.HdrBrightGold, Mathf.Clamp01(remFrac * 3f));
            KiraWorldVfx.DrawFateClock(wardCenter, 1.12f, remFrac, animClock, WithAlpha(gold, 0.88f * pulse), WithAlpha(KiraWorldVfx.HdrViolet, 0.72f * pulse));
            if (host.Id == kira.Id) return;

            var source = kiraEntry?.Transform != null ? kiraEntry.Transform.position : ResolveSmoothUnitPos(owner, kira);
            var from = source + Vector3.up * 0.75f;
            var to = hostPos + Vector3.up * 0.85f;
            float u = Mathf.Repeat(animClock * 0.8f, 1f);
            var bead = Vector3.Lerp(from, to, u);
            KiraWorldVfx.DrawStreak(to, from, 0.08f, WithAlpha(gold, 0.42f), KiraWorldVfx.InkPlum, cover: 0.45f);
            KiraWorldVfx.DrawGlint(bead, 0.58f, WithAlpha(gold, Mathf.Sin(u * Mathf.PI)), roll: animClock * 120f, cover: 0.55f, contrast: KiraWorldVfx.InkPlum);
        }

        static Vector3 ClockDirection(float turn)
        {
            float angle = turn * 2f * Mathf.PI;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        void DrawFateLoopClocks(UnitViews owner, Simulation world, Unit kira, Unit ownUnit)
        {
            Quaternion camRot = KiraWorldVfx.CameraRotation;

            for (int i = 0; i < world.Units.Count; i++)
            {
                var victim = world.Units[i];
                if (victim == null || !victim.IsAlive) continue;

                var fated = KiraFatedExplosionModifier.Of(victim);
                if (fated == null || (fated.Caster != null && fated.Caster.Id != kira.Id))
                    continue;

                if (!UnitViews.IsUnitVisibleInView(world, victim, ownUnit))
                    continue;

                var victimTr = owner.Drawn(victim.Id, out bool victimHidden);
                if (victimHidden) continue;

                Vector3 victimPos = victimTr != null ? victimTr.position : WorldScale.ToWorld(victim.Position);
                float groundY = WorldScale.GroundY(victimPos.x, victimPos.z);
                Vector3 dialCenter = new Vector3(victimPos.x, groundY + 0.052f, victimPos.z);

                float loopTotal = Mathf.Max(0.1f, fated.TotalLoopDuration);
                float t = Mathf.Clamp01(fated.ElapsedInLoop / loopTotal);
                bool finalSecond = t >= 0.75f;
                float urgentFrac = finalSecond ? Mathf.Clamp01((t - 0.75f) / 0.25f) : 0f;
                float beat = fated.ElapsedInLoop * 2f + Mathf.Max(0f, fated.ElapsedInLoop - loopTotal * 0.75f) * 2f;
                int beatIndex = Mathf.FloorToInt(beat);
                float pulse = Mathf.Pow(1f - (beat - beatIndex), 3f);
                if (victim == ownUnit && !world.Paused && beatIndex != localClockBeat)
                {
                    if (localClockBeat >= 0 && beatIndex > localClockBeat)
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxChainImpact, victimPos, victim,
                            finalSecond ? 0.44f : 0.25f, pitchScale: finalSecond ? 1.65f : 1.35f, spatial: false);
                    localClockBeat = beatIndex;
                }

                Color dialGold = finalSecond
                    ? Color.Lerp(KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, 0.42f + 0.52f * pulse)
                    : KiraWorldVfx.HdrBrightGold;
                Color dialSweep = finalSecond
                    ? Color.Lerp(KiraWorldVfx.HdrMagenta, KiraWorldVfx.HdrCrimson, 0.55f + 0.40f * pulse)
                    : KiraWorldVfx.HdrViolet;

                // 1. Ornate antique-gold & royal-violet 12-hour fate clock directly beneath the doomed victim!
                KiraWorldVfx.DrawFateClock(dialCenter, 1.72f, t, animClock, WithAlpha(dialGold, 0.96f), WithAlpha(dialSweep, 0.90f));

                // 2. Echo Pip Gems around the clock rim at each echo timestamp angle.
                for (int eIdx = 0; eIdx < fated.EchoCount; eIdx++)
                {
                    float echoTime = fated.GetEchoAt(eIdx);
                    if (echoTime < 0f) continue;

                    float echoFrac = Mathf.Clamp01(echoTime / loopTotal);
                    Vector3 dir = ClockDirection(echoFrac);
                    Vector3 pipPos = dialCenter + dir * 1.48f + Vector3.up * 0.025f;
                    bool fired = (fated.FiredEchoMask & (1 << eIdx)) != 0;
                    if (fired)
                        KiraWorldVfx.DrawGroundRing(pipPos, 0.16f, 0.45f, 0f, animClock, WithAlpha(KiraWorldVfx.HdrCrimson, 0.88f), KiraWorldVfx.InkCrimson);
                    else
                        KiraWorldVfx.DrawGlint(pipPos, 0.68f + 0.22f * pulse, KiraWorldVfx.HdrBrightGold, roll: 45f, cover: 0.60f, contrast: KiraWorldVfx.InkPlum);
                }

                // 3. Doomed Killer Queen Skull Crown & pulsing Bites-the-Dust Eye halo floating above the victim!
                var crown = victimPos + Vector3.up * 2.52f;
                float crownScale = 0.64f + 0.18f * pulse + urgentFrac * 0.16f;
                KiraWorldVfx.DrawSkullSigil(crown, camRot, crownScale, WithAlpha(finalSecond ? new Color(1.0f, 0.45f, 0.45f) : new Color(1.0f, 0.90f, 0.48f), 0.95f));
                KiraWorldVfx.DrawGlint(crown + camRot * Vector3.back * 0.08f, 0.90f + 0.48f * pulse, dialGold, roll: animClock * 45f, cover: 0.48f, contrast: KiraWorldVfx.InkPlum);

                // 4. Project AoE splash warning decal in the final 1.2 s before detonation.
                if (fated.Remaining <= 1.20f && fated.FinalRadius > 1f)
                {
                    float warnProgress = 1f - Mathf.Clamp01(fated.Remaining / 1.20f);
                    var decalCenter = new Vector3(victimPos.x, groundY, victimPos.z);
                    Color baseCol = new Color(1.00f, Mathf.Lerp(0.68f, 0.22f, warnProgress), 0.18f, Mathf.Lerp(0.24f, 0.54f, warnProgress));
                    Color glowCol = new Color(1.00f, Mathf.Lerp(0.86f, 0.36f, warnProgress), 0.26f, Mathf.Lerp(0.58f, 0.96f, warnProgress));
                    owner.PushAoeZoneDecal(
                        decalCenter,
                        fated.FinalRadius,
                        baseCol,
                        glowCol,
                        yawDeg: animClock * 48f,
                        dashed: fated.Remaining > 0.35f);
                }
            }
        }

        void SpawnBurst(BurstKind kind, Vector3 worldPos, float duration)
        {
            if (activeBursts.Count >= MaxActiveBursts) activeBursts.RemoveAt(0);
            var ground = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z) + 0.055f, worldPos.z);
            activeBursts.Add(new ClockBurst
            {
                Kind = kind,
                GroundPos = ground,
                Elapsed = 0f,
                Duration = Mathf.Max(0.15f, duration),
                SeedAngle = (Time.frameCount * 37) % 360,
            });
        }

        void StepAndDrawTransientBursts(float dt)
        {
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                var b = activeBursts[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    activeBursts.RemoveAt(i);
                    continue;
                }
                activeBursts[i] = b;

                float p = Mathf.Clamp01(b.Elapsed / b.Duration);
                float fade = 1f - p;
                float ease = 1f - fade * fade;
                var center = b.GroundPos + Vector3.up * 0.95f;

                switch (b.Kind)
                {
                    case BurstKind.ImplantPulse:
                    {
                        KiraWorldVfx.DrawFateClock(b.GroundPos, Mathf.Lerp(1.65f, 0.42f, ease), 1f - p, animClock, WithAlpha(KiraWorldVfx.HdrBrightGold, fade * 0.92f), WithAlpha(KiraWorldVfx.HdrViolet, fade * 0.78f));
                        KiraWorldVfx.DrawGlint(center, 1.55f * fade, KiraWorldVfx.HdrBrightGold, roll: p * 90f, cover: 0.55f, contrast: KiraWorldVfx.InkPlum);
                        break;
                    }

                    case BurstKind.RewindVortex:
                    {
                        // Iconic Bites the Dust counter-clockwise swirling time-vortex collapse -> golden-violet shatter!
                        float collapse = Mathf.Clamp01(p / 0.56f);
                        float release = Mathf.Clamp01((p - 0.56f) / 0.44f);
                        if (collapse < 1f)
                        {
                            float dia = Mathf.Lerp(6.2f, 1.1f, collapse * collapse);
                            KiraWorldVfx.DrawTimeVortex(b.GroundPos + Vector3.up * 0.08f, Quaternion.identity, dia, spinTurn: -collapse * 2.2f, phase: animClock * 2f, goldCol: WithAlpha(KiraWorldVfx.HdrBrightGold, 0.96f), violetCol: WithAlpha(KiraWorldVfx.HdrViolet, 0.92f));
                            KiraWorldVfx.DrawFateClock(b.GroundPos + Vector3.up * 0.10f, dia * 0.46f, -collapse * 1.8f, animClock, WithAlpha(KiraWorldVfx.HdrBrightGold, 0.95f), WithAlpha(KiraWorldVfx.HdrMagenta, 0.82f));
                            KiraWorldVfx.DrawGlint(center, Mathf.Lerp(0.8f, 2.4f, collapse), KiraWorldVfx.HdrBrightGold, roll: -collapse * 220f, cover: 0.60f, contrast: KiraWorldVfx.InkPlum);
                        }
                        else
                        {
                            float rFade = 1f - release;
                            float rEase = 1f - rFade * rFade;
                            KiraWorldVfx.DrawTimeVortex(b.GroundPos + Vector3.up * 0.08f, Quaternion.identity, Mathf.Lerp(1.2f, 7.6f, rEase), spinTurn: release * 1.4f, phase: animClock * 3f, goldCol: WithAlpha(KiraWorldVfx.HdrBrightGold, rFade * 0.90f), violetCol: WithAlpha(KiraWorldVfx.HdrMagenta, rFade * 0.85f));
                            KiraWorldVfx.DrawImpact(center, Mathf.Lerp(1.8f, 5.4f, rEase), release, WithAlpha(KiraWorldVfx.HdrBrightGold, rFade), roll: 14f, contrast: KiraWorldVfx.InkPlum, cover: 0.72f);
                            KiraWorldVfx.DrawGroundRing(b.GroundPos + Vector3.up * 0.06f, Mathf.Lerp(0.45f, 4.4f, rEase), 0.76f, 12f, animClock * 2f, WithAlpha(KiraWorldVfx.HdrBrightGold, rFade * 0.94f), KiraWorldVfx.InkPlum);
                        }
                        break;
                    }

                    case BurstKind.EchoShatter:
                        break;

                    case BurstKind.FinalCataclysm:
                    {
                        // Swirling Bites the Dust temporal vortex beneath the 3D volumetric Massive explosion!
                        Vector3 groundBase = new Vector3(b.GroundPos.x, WorldScale.GroundY(b.GroundPos.x, b.GroundPos.z), b.GroundPos.z);
                        if (p < 0.78f)
                        {
                            float vt = p / 0.78f;
                            float vFade = 1f - vt;
                            float vEase = 1f - vFade * vFade;
                            KiraWorldVfx.DrawTimeVortex(groundBase + Vector3.up * 0.06f, Quaternion.identity, Mathf.Lerp(1.6f, 6.2f, vEase), spinTurn: vt * 1.5f, phase: animClock * 2.5f, goldCol: WithAlpha(KiraWorldVfx.HdrBrightGold, vFade * 0.82f), violetCol: WithAlpha(KiraWorldVfx.HdrViolet, vFade * 0.85f));
                        }
                        break;
                    }
                }
            }
        }

        void StepComboMusic(UnitViews owner, UnitViews.Entry e, Unit kira, bool hidden, bool paused, float realDt)
        {
            var g = KiraCombo.Of(kira);
            bool keepFateMusic = kira != null
                && kira.IsAlive
                && g != null
                && (g.Stage == KiraBtdStage.Cinematic || g.Stage == KiraBtdStage.FateLoop)
                && (owner == null || !owner.ShouldSuppressGlobalComboCue(kira, hidden));

            if (!keepFateMusic && comboMusicPlaying && musicFadeOutRemaining < 0f)
                BeginComboMusicFadeOut();

            if (e?.ComboMusic == null)
            {
                comboMusicPlaying = false;
                musicFadeOutRemaining = -1f;
                return;
            }

            if (musicFadeOutRemaining >= 0f)
            {
                if (!paused) musicFadeOutRemaining -= realDt;
                if (musicFadeOutRemaining <= 0f)
                {
                    StopComboMusicImmediate(e);
                }
                else
                {
                    float gain = Mathf.Clamp01(musicFadeOutRemaining / MusicFadeOutDuration);
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume * MusicGain * gain;
                }
                return;
            }

            if (comboMusicPlaying)
            {
                if (!paused && !e.ComboMusic.isPlaying)
                {
                    StopComboMusicImmediate(e);
                    return;
                }
                e.ComboMusic.volume = GameSettings.Current.MusicVolume * MusicGain;
            }
        }

        void StartComboMusic(UnitViews.Entry e, bool paused)
        {
            if (e?.Transform == null) return;
            var ostClip = UnitViews.LoadClip(KiraAudioBank.MusicKiraTheme);
            if (ostClip == null) return;

            if (e.ComboMusic == null)
                e.ComboMusic = UnitViews.AddAudioSource(e.Transform.gameObject, spatial: false, priority: 32);
            else
                UnitViews.ConfigureAudioSource(e.ComboMusic, spatial: false, priority: 32);

            e.ComboMusic.Stop();
            e.ComboMusic.clip = ostClip;
            e.ComboMusic.loop = true;
            e.ComboMusic.time = 0f;
            e.ComboMusic.volume = GameSettings.Current.MusicVolume * MusicGain;
            e.ComboMusic.Play();
            if (paused) e.ComboMusic.Pause();

            comboMusicPlaying = true;
            musicFadeOutRemaining = -1f;
        }

        void BeginComboMusicFadeOut()
        {
            if (!comboMusicPlaying && musicFadeOutRemaining < 0f) return;
            comboMusicPlaying = false;
            if (musicFadeOutRemaining < 0f)
                musicFadeOutRemaining = MusicFadeOutDuration;
        }

        void StopComboMusicImmediate(UnitViews.Entry e)
        {
            comboMusicPlaying = false;
            musicFadeOutRemaining = -1f;
            if (e?.ComboMusic != null)
            {
                e.ComboMusic.Stop();
                e.ComboMusic.loop = false;
            }
        }

        void PlayHeroPose(UnitViews.Entry e, Unit kira, float rate, float duration, params string[] candidates)
        {
            if (e?.Animation == null || kira == null) return;
            string clip = KiraLoadoutView.ResolveExactClip(e.Animation, candidates);
            if (clip == null) return;
            e.ActionBaseRate = rate;
            e.ActionRemaining = duration;
            e.PlayOutRate = -1f;
            poseHoldRemaining = duration;
            UnitViews.PlayFromStart(e, clip, rate * kira.TimeScale, kira.TimeScale, fadeOverride: 0.06f);
        }

        static Vector3 ResolveSmoothUnitPos(UnitViews owner, Unit u)
        {
            if (owner != null && u != null)
            {
                var tr = owner.Drawn(u.Id, out _);
                if (tr != null) return tr.position;
            }
            return u != null ? WorldScale.ToWorld(u.Position) : Vector3.zero;
        }

        static Color WithAlpha(Color c, float a)
        {
            c.a = Mathf.Clamp01(a);
            return c;
        }
    }
}
