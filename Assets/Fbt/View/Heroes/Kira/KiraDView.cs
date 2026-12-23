using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira D (<see cref="KiraD"/> — First Bomb: Vector Switch &amp; Pinball Detonator):
    /// iconic bone-anchored thumb-click flash &amp; sonic click ring, authentic ASBR hand-drawn bomb flipbooks
    /// (<c>exp01.png</c> ground fire + <c>exp02.png</c> rising blast cloud), cooling ground scorch craters,
    /// directional shockwave rings &amp; molten spark fans along the knockback vector, curved blast-jump ribbon,
    /// and high-contrast armed prop skull seals.
    /// </summary>
    internal sealed class KiraDView : IKiraAbilityView
    {
        const int MaxActiveBursts = 16;
        const int MaxScorchCraters = 10;
        const int BlastJumpRibbonTag = 400;
        const float EnemyPropGlintSimRange = 250f;
        const float EnemyPropGlintSimRangeSq = EnemyPropGlintSimRange * EnemyPropGlintSimRange;

        enum BurstKind : byte
        {
            Vector = 0,
            PinballChain = 1,
            ContactCascade = 2,
            PropDetonated = 3,
            BlastJumpTakeoff = 4,
            MineFizzle = 5,
        }

        struct ActiveBurst
        {
            public BurstKind Kind;
            public Vector3 GroundPos;
            public Vector3 Dir;
            public float RadiusMeters;
            public float Elapsed;
            public float Duration;
            public float RollSeedDeg;
            public byte ChainStep;
        }

        struct ScorchCrater
        {
            public Vector3 GroundPos;
            public float Radius;
            public float Elapsed;
            public float Duration;
            public float Seed;
            public float EmberHeat;
        }

        readonly KiraExplosionVfx explosions;
        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly List<ActiveBurst> bursts = new List<ActiveBurst>(MaxActiveBursts);
        readonly List<ScorchCrater> craters = new List<ScorchCrater>(MaxScorchCraters);

        float animClock;
        float thumbPoseRemaining;
        float thumbFlashRemaining;
        float thumbFlashDuration;
        float voiceCooldownRemaining;
        float pinballComboResetRemaining;
        float jumpTrailEmitRemaining;
        int pinballStep;
        int lastVoiceIdx = -1;
        uint localRng = 0x4B495241u;

        public KiraDView(KiraExplosionVfx explosions, BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.explosions = explosions;
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            bursts.Clear();
            craters.Clear();
            thumbPoseRemaining = 0f;
            thumbFlashRemaining = 0f;
            voiceCooldownRemaining = 0f;
            pinballComboResetRemaining = 0f;
            jumpTrailEmitRemaining = 0f;
            pinballStep = 0;
            ribbons?.Detach(BlastJumpRibbonTag);
        }

        public void Dispose() => Clear();

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden) { }

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            if (dt > 0f)
            {
                animClock += dt;
                if (thumbPoseRemaining > 0f)
                    thumbPoseRemaining = Mathf.Max(0f, thumbPoseRemaining - dt);
                if (thumbFlashRemaining > 0f)
                    thumbFlashRemaining = Mathf.Max(0f, thumbFlashRemaining - dt);
                if (voiceCooldownRemaining > 0f)
                    voiceCooldownRemaining = Mathf.Max(0f, voiceCooldownRemaining - dt);
                if (pinballComboResetRemaining > 0f)
                {
                    pinballComboResetRemaining -= dt;
                    if (pinballComboResetRemaining <= 0f)
                    {
                        pinballComboResetRemaining = 0f;
                        pinballStep = 0;
                    }
                }
                StepBlastJumpRibbon(e, kira, hidden, dt);
            }

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                if (dt > 0f) b.Elapsed += dt;
                if (b.Elapsed >= b.Duration || b.Duration <= 1e-4f)
                {
                    bursts.RemoveAt(i);
                    continue;
                }
                bursts[i] = b;
            }

            for (int i = craters.Count - 1; i >= 0; i--)
            {
                var c = craters[i];
                if (dt > 0f) c.Elapsed += dt;
                if (c.Elapsed >= c.Duration)
                {
                    craters.RemoveAt(i);
                    continue;
                }
                craters[i] = c;
            }

            if (hidden || kira == null || !kira.IsAlive)
            {
                thumbPoseRemaining = 0f;
                return false;
            }

            if (thumbPoseRemaining > 0f)
            {
                if (Simulation.IsEffectivelyStunned(kira)
                    || kira.Casting != null
                    || kira.Dash != null
                    || KiraR.Of(kira)?.IsBarraging == true
                    || KiraT.Of(kira)?.IsJuggling == true)
                {
                    thumbPoseRemaining = 0f;
                    return false;
                }
                return true;
            }

            return false;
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
            int cue = KiraD.UnpackCue(ev.SecondaryId);
            switch (cue)
            {
                case KiraCue.ThumbClick:
                    HandleThumbClick(owner, e, kira, hidden, cuePosVisible, worldPos);
                    return true;

                case KiraCue.VectorExplosion:
                case KiraCue.PinballChainExplosion:
                case KiraCue.ContactCascadeExplosion:
                case KiraCue.PropDetonated:
                case KiraCue.AllyBombDetonate:
                case KiraCue.WallBlast:
                    if (cuePosVisible)
                    {
                        var blastDir = ResolveBlastDirection(kira, ev.SecondaryId, casterFwd);
                        HandleDirectionalExplosion(owner, kira, cue, own, worldPos, blastDir);
                    }
                    return true;

                case KiraCue.VaporizeExecute:
                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 1.0f, pitchScale: 0.84f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, worldPos, kira, 0.92f, pitchScale: 0.88f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.95f, Vector3.up, 26, 3.8f, 10.2f, 1.3f,
                            0.11f, 0.44f, 0.24f, 0.48f, KiraWorldVfx.HdrMagenta, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum, gravity: 3.5f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 1.1f, new Color(1.0f, 0.26f, 0.78f), 14.0f, 7.5f, 0.28f);
                        TriggerNearbyCameraShake(owner, worldPos, own, ownMag: 3.2f, nearMag: 1.8f, duration: 0.14f);
                    }
                    return true;

                case KiraCue.BlastJump:
                    if (cuePosVisible)
                    {
                        var jumpDir = ResolveBlastDirection(kira, ev.SecondaryId, casterFwd);
                        HandleBlastJump(owner, e, kira, worldPos, jumpDir);
                    }
                    return true;

                case KiraCue.MineShotDown:
                    if (cuePosVisible)
                        HandleMineShotDown(owner, kira, worldPos);
                    return true;

                default:
                    return false;
            }
        }

        void HandleThumbClick(
            UnitViews owner,
            UnitViews.Entry e,
            Unit kira,
            bool hidden,
            bool cuePosVisible,
            Vector3 worldPos)
        {
            if (kira == null) return;

            bool moving = kira.MoveTarget.HasValue || kira.Dash != null || kira.Knockback != null;
            float holdDur = moving ? 0.16f : 0.28f;

            if (!hidden && e != null)
            {
                KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxDetonatorClick, 1.0f);

                if (voiceCooldownRemaining <= 0f && NextRand01() < 0.65f)
                {
                    voiceCooldownRemaining = 1.15f;
                    string voice = UnitViews.PickRandomNoRepeat(KiraAudioBank.VoiceDDetonate, ref lastVoiceIdx);
                    KiraAudioBank.PlayVoice(e, voice, KiraAudioBank.DefaultVoiceVolume * 0.96f);
                }

                if (e.Animation != null
                    && !Simulation.IsEffectivelyStunned(kira)
                    && kira.Casting == null
                    && kira.Dash == null
                    && KiraR.Of(kira)?.IsBarraging != true
                    && KiraT.Of(kira)?.IsJuggling != true)
                {
                    string clip = KiraLoadoutView.ResolveExactClip(e.Animation, "thumb_click", "coin_toss", "attack_1");
                    if (clip != null)
                    {
                        const float baseRate = 1.55f;
                        e.ActionBaseRate = baseRate;
                        e.ActionRemaining = holdDur;
                        e.PlayOutRate = -1f;
                        UnitViews.PlayFromStart(e, clip, baseRate * kira.TimeScale, kira.TimeScale);
                        thumbPoseRemaining = holdDur;
                    }
                }

                thumbFlashDuration = 0.22f;
                thumbFlashRemaining = 0.22f;
                Vector3 thumbPos = KiraWorldVfx.ResolveRightHandPos(e, kira, KiraLoadoutView.ResolveFlatForward(kira, e.Transform));
                ribbons?.EmitBurstSparks(
                    thumbPos, Vector3.up, count: 6, speedMin: 1.8f, speedMax: 4.0f, spread: 0.9f,
                    width: 0.07f, length: 0.20f, lifeMin: 0.12f, lifeMax: 0.22f,
                    primary: KiraWorldVfx.HdrBrightGold, secondary: KiraWorldVfx.HdrMagenta, contrast: KiraWorldVfx.InkPlum, gravity: 2.0f);
                KiraWorldVfx.FlashLight(thumbPos, new Color(1.0f, 0.72f, 0.90f), 4.8f, 3.5f, 0.10f);
            }
            else if (cuePosVisible && owner != null)
            {
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDetonatorClick, worldPos, kira, 1.0f);
            }
        }

        void HandleDirectionalExplosion(
            UnitViews owner,
            Unit kira,
            int cue,
            bool own,
            Vector3 worldPos,
            Vector3 blastDir)
        {
            var kd = KiraD.Of(kira);
            bool isPinball = cue == KiraCue.PinballChainExplosion;
            bool isProp = cue == KiraCue.PropDetonated;
            bool isCascade = cue == KiraCue.ContactCascadeExplosion;
            bool isAllyBomb = cue == KiraCue.AllyBombDetonate;
            bool isWallBlast = cue == KiraCue.WallBlast;

            float simRadius = isProp
                ? (kd != null ? kd.EffectivePropBlastRadius(kira) : 325f)
                : isAllyBomb
                    ? KiraTalents.AlreadyTouchedAllyBombRadius
                    : isWallBlast
                        ? KiraTalents.DetonatorShowRWallRadius
                        : (kd != null ? kd.BlastRadius : 270f);
            if (isCascade) simRadius *= 0.86f;

            float radiusMeters = Mathf.Max(0.85f, simRadius * WorldScale.MetersPerUnit);

            byte chainIdx = 0;
            if (isPinball)
            {
                chainIdx = (byte)Mathf.Clamp(pinballStep, 0, 6);
                float pitch = 1.00f + chainIdx * 0.055f;
                pinballStep = Mathf.Min(pinballStep + 1, 6);
                pinballComboResetRemaining = 1.05f;

                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire4, worldPos, kira, 0.90f, pitchScale: pitch);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 0.62f, pitchScale: 1.04f + chainIdx * 0.04f);
                if (chainIdx == 0)
                {
                    KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveM, worldPos, kira, 0.72f);
                    SpawnPinballKatakanaBurst(worldPos, blastDir, chainIdx);
                    TriggerNearbyCameraShake(owner, worldPos, own, ownMag: 2.0f, nearMag: 1.10f, duration: 0.09f);
                }
            }
            else if (isProp)
            {
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 1.00f, pitchScale: 0.92f);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire3, worldPos, kira, 0.94f, pitchScale: 0.94f);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, worldPos, kira, 0.84f, pitchScale: 0.92f);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxGroundHit, worldPos, kira, 0.78f, pitchScale: 0.94f);
                TriggerNearbyCameraShake(owner, worldPos, own, ownMag: 3.1f, nearMag: 2.0f, duration: 0.14f);
            }
            else if (isCascade)
            {
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire1, worldPos, kira, 0.88f, pitchScale: 1.06f);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 0.58f, pitchScale: 1.10f);
                TriggerNearbyCameraShake(owner, worldPos, own, ownMag: 1.55f, nearMag: 0.80f, duration: 0.08f);
            }
            else
            {
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire2, worldPos, kira, 0.94f, pitchScale: 1.00f);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 0.70f, pitchScale: 1.04f);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveM, worldPos, kira, 0.62f, pitchScale: 1.02f);
                TriggerNearbyCameraShake(owner, worldPos, own, ownMag: 2.2f, nearMag: 1.25f, duration: 0.10f);
            }

            float groundY = WorldScale.GroundY(worldPos.x, worldPos.z);
            Vector3 groundPos = new Vector3(worldPos.x, groundY, worldPos.z);

            // Real 3D volumetric ASBR explosion cluster + 3D plasma core + bouncing molten shrapnel + ground scorch!
            var tier = isProp ? KiraBlastTier.Heavy
                : (isPinball || isCascade) ? KiraBlastTier.Small
                : KiraBlastTier.Medium;
            float blastScale = isProp ? radiusMeters * 1.16f : isCascade ? radiusMeters * 0.92f : radiusMeters * 1.04f;
            explosions?.SpawnExplosion(
                groundPos + Vector3.up * 0.72f,
                blastScale,
                tier,
                directionalDir: blastDir,
                grounded: true,
                durationScale: isProp ? 1.08f : 0.94f);

            if (isPinball)
            {
                AddBurst(new ActiveBurst
                {
                    Kind = BurstKind.PinballChain,
                    GroundPos = groundPos,
                    Dir = blastDir,
                    RadiusMeters = radiusMeters,
                    Elapsed = 0f,
                    Duration = 0.42f,
                    RollSeedDeg = (NextRand01() - 0.5f) * 50f,
                    ChainStep = chainIdx,
                });
            }

            // Directional molten ember spark fan flying along blastDir!
            ribbons?.EmitBurstSparks(
                groundPos + Vector3.up * 0.65f,
                blastDir * 0.85f + Vector3.up * 0.52f,
                count: isProp ? 22 : isPinball ? 16 : 14,
                speedMin: 4.5f,
                speedMax: isProp ? 12.5f : 10.2f,
                spread: 0.62f,
                width: 0.11f,
                length: isProp ? 0.52f : 0.42f,
                lifeMin: 0.20f,
                lifeMax: 0.44f,
                primary: KiraWorldVfx.HdrBrightGold,
                secondary: KiraWorldVfx.HdrCrimson,
                contrast: KiraWorldVfx.InkPlum,
                gravity: 8.5f);
        }

        void HandleBlastJump(UnitViews owner, UnitViews.Entry e, Unit kira, Vector3 worldPos, Vector3 jumpDir)
        {
            KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire4, worldPos, kira, 0.74f, pitchScale: 1.16f);
            KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxWind, worldPos, kira, 0.62f, pitchScale: 1.22f);
            float groundY = WorldScale.GroundY(worldPos.x, worldPos.z);
            Vector3 groundPos = new Vector3(worldPos.x, groundY, worldPos.z);

            explosions?.SpawnExplosion(
                groundPos + Vector3.up * 0.42f,
                1.95f,
                KiraBlastTier.Small,
                directionalDir: -jumpDir,
                grounded: true,
                durationScale: 0.78f);

            ribbons?.EmitBurstSparks(
                groundPos + Vector3.up * 0.35f,
                -jumpDir * 0.75f + Vector3.up * 0.65f,
                count: 10,
                speedMin: 3.2f,
                speedMax: 7.5f,
                spread: 0.72f,
                width: 0.095f,
                length: 0.34f,
                lifeMin: 0.18f,
                lifeMax: 0.32f,
                primary: KiraWorldVfx.HdrBrightGold,
                secondary: KiraWorldVfx.HdrMagenta,
                contrast: KiraWorldVfx.InkPlum,
                gravity: 6.5f);

            jumpTrailEmitRemaining = 0.38f;
            var startAnchor = e?.Transform != null && !e.HiddenByFog
                ? e.Transform.position + Vector3.up * 0.82f
                : groundPos + Vector3.up * 0.82f;
            ribbons?.Detach(BlastJumpRibbonTag);
            ribbons?.PushPoint(BlastJumpRibbonTag, startAnchor, KiraRibbonStyle.StandMagenta, halfWidth: 0.36f, nodeLife: 0.30f, tint: Color.white, cover: 0.84f, boost: 1.35f, minStep: 0.06f);
        }

        void HandleMineShotDown(UnitViews owner, Unit kira, Vector3 worldPos)
        {
            KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark2, worldPos, kira, 0.92f, pitchScale: 1.12f);
            AddBurst(new ActiveBurst
            {
                Kind = BurstKind.MineFizzle,
                GroundPos = worldPos,
                Dir = Vector3.forward,
                RadiusMeters = 0.90f,
                Elapsed = 0f,
                Duration = 0.24f,
                RollSeedDeg = (NextRand01() - 0.5f) * 50f,
                ChainStep = 0,
            });
            ribbons?.EmitBurstSparks(
                worldPos + Vector3.up * 0.30f, Vector3.up, 8, 2.0f, 4.6f, 0.95f,
                0.08f, 0.24f, 0.14f, 0.24f, KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkIndigo, gravity: 5.5f);
        }

        void SpawnPinballKatakanaBurst(Vector3 worldPos, Vector3 blastDir, byte chainIdx)
        {
            if (katakana == null) return;
            var right = Vector3.Cross(Vector3.up, blastDir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();

            var mainGlyph = (chainIdx & 1) == 0 ? BrunoKatakanaVfx.Glyph.Do : BrunoKatakanaVfx.Glyph.Ba;
            var accentGlyph = (chainIdx & 1) == 0 ? BrunoKatakanaVfx.Glyph.Ba : BrunoKatakanaVfx.Glyph.Tsu;
            const float scale = 1.30f;

            katakana.SpawnGlyph(
                mainGlyph,
                worldPos + Vector3.up * 1.18f - right * 0.22f,
                blastDir * 0.95f - right * 0.45f + Vector3.up * 1.45f,
                BrunoKatakanaVfx.Palette.ZipperGold,
                size: 0.74f * scale,
                duration: 0.78f,
                tiltDeg: -11f,
                tremorAmp: 0.030f * scale,
                outerRimAlpha: 0.98f,
                gravity: 0.40f,
                drag: 2.3f);

            katakana.SpawnGlyph(
                accentGlyph,
                worldPos + Vector3.up * 0.96f + right * 0.34f,
                blastDir * 1.15f + right * 0.65f + Vector3.up * 1.25f,
                BrunoKatakanaVfx.Palette.MenacingPurple,
                size: 0.54f * scale,
                duration: 0.68f,
                tiltDeg: 13f,
                tremorAmp: 0.026f * scale,
                outerRimAlpha: 0.95f,
                gravity: 0.45f,
                drag: 2.5f);
        }

        static void TriggerNearbyCameraShake(UnitViews owner, Vector3 worldPos, bool own, float ownMag, float nearMag, float duration)
        {
            if (own)
            {
                FollowCamera.Shake(ownMag, duration);
                return;
            }
            var world = owner?.boundClient?.World;
            var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
            if (ownUnit == null || !ownUnit.IsAlive) return;
            var ownPos = WorldScale.ToWorld(ownUnit.Position);
            float distSq = (ownPos - worldPos).sqrMagnitude;
            if (distSq <= 10.5f * 10.5f)
            {
                float falloff = 1f - Mathf.Clamp01(Mathf.Sqrt(distSq) / 10.5f);
                FollowCamera.Shake(nearMag * Mathf.Lerp(0.45f, 1f, falloff), duration);
            }
        }

        public void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused)
        {
            if (kira == null) return;

            if (thumbFlashRemaining > 0f && e?.Transform != null && !e.HiddenByFog)
                DrawThumbDetonatorFlash(e, kira);

            for (int i = 0; i < craters.Count; i++)
            {
                var c = craters[i];
                float age = Mathf.Clamp01(c.Elapsed / Mathf.Max(0.1f, c.Duration));
                KiraWorldVfx.DrawScorchCrater(c.GroundPos, c.Radius, age, c.Seed, c.EmberHeat, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta);
            }

            for (int i = 0; i < bursts.Count; i++)
                DrawBurstMeshes(bursts[i], animClock);

            if (kira.IsAlive)
                DrawArmedMapProps(owner, world, kira, ownUnit);
        }

        void DrawThumbDetonatorFlash(UnitViews.Entry e, Unit kira)
        {
            float t = 1f - Mathf.Clamp01(thumbFlashRemaining / Mathf.Max(0.01f, thumbFlashDuration));
            float life = 1f - t;
            float ease = 1f - life * life;
            Vector3 fwd = KiraLoadoutView.ResolveFlatForward(kira, e.Transform);
            Vector3 pos = KiraWorldVfx.ResolveRightHandPos(e, kira, fwd);

            Color gold = KiraWorldVfx.HdrBrightGold;
            gold.a = life;
            KiraWorldVfx.DrawGlint(pos, Mathf.Lerp(1.25f, 0.32f, t), gold, roll: 32f - t * 48f, cover: 0.56f, contrast: KiraWorldVfx.InkPlum);
        }

        static void DrawBurstMeshes(in ActiveBurst b, float phase)
        {
            float t = Mathf.Clamp01(b.Elapsed / b.Duration);
            float life = 1f - t;
            float ease = 1f - life * life * life;

            if (b.Kind == BurstKind.MineFizzle)
            {
                Color spark = KiraWorldVfx.HdrBubbleCyan;
                spark.a = life;
                Vector3 origin = b.GroundPos + Vector3.up * 0.32f;
                KiraWorldVfx.DrawGlint(origin, b.RadiusMeters * 1.15f * life, spark, roll: b.RollSeedDeg, cover: 0.45f, contrast: KiraWorldVfx.InkIndigo);
                return;
            }

            // Pinball chain directional flame lance highlighting the chain-launch trajectory!
            if (b.Kind == BurstKind.PinballChain && t < 0.60f)
            {
                float ct = t / 0.60f;
                float cEase = 1f - (1f - ct) * (1f - ct);
                Vector3 cStart = b.GroundPos + Vector3.up * 0.88f;
                Vector3 cTip = cStart + b.Dir * (b.RadiusMeters * 1.45f * cEase);
                Color hot = KiraWorldVfx.HdrBrightGold;
                hot.a = (1f - ct) * 0.92f;
                KiraWorldVfx.DrawStreak(cTip, cStart, 0.42f * (1f - ct), hot, KiraWorldVfx.InkPlum, cover: 0.66f);
                KiraWorldVfx.DrawGlint(cTip, 1.15f * (1f - ct), hot, roll: b.RollSeedDeg, cover: 0.50f, contrast: KiraWorldVfx.InkPlum);
            }
        }

        void StepBlastJumpRibbon(UnitViews.Entry e, Unit kira, bool hidden, float dt)
        {
            if (jumpTrailEmitRemaining <= 0f) return;
            jumpTrailEmitRemaining = Mathf.Max(0f, jumpTrailEmitRemaining - dt);
            if (hidden || e?.Transform == null || kira == null || !kira.IsAlive || jumpTrailEmitRemaining <= 0f)
            {
                ribbons?.Detach(BlastJumpRibbonTag);
                return;
            }
            ribbons?.PushPoint(
                BlastJumpRibbonTag,
                e.Transform.position + Vector3.up * 0.82f,
                KiraRibbonStyle.StandMagenta,
                halfWidth: 0.34f,
                nodeLife: 0.30f,
                tint: Color.white,
                cover: 0.82f,
                boost: 1.30f,
                minStep: 0.08f);
        }

        void DrawArmedMapProps(UnitViews owner, Simulation world, Unit kira, Unit ownUnit)
        {
            var kd = KiraD.Of(kira);
            bool showFullMark = (ownUnit != null && ownUnit.Team == kira.Team) || ownUnit == null;
            var camRot = KiraWorldVfx.CameraRotation;

            // Draw glowing Killer Queen bomb mark above allies carrying a live bomb (Red 13: AlreadyTouched, ally team only).
            if (showFullMark && world != null && kira.HasTalent(KiraTalents.AlreadyTouched))
            {
                for (int uIdx = 0; uIdx < world.Units.Count; uIdx++)
                {
                    var u = world.Units[uIdx];
                    if (u == null || !u.IsAlive || u.Team != kira.Team) continue;
                    if (KiraAllyBombModifier.Of(u, kira) == null) continue;
                    var uPos = WorldScale.ToWorld(u.Position) + Vector3.up * 2.15f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(animClock * 4.2f + u.Id);
                    KiraWorldVfx.DrawGlowingBombMark(
                        uPos, camRot, Mathf.Lerp(0.68f, 0.76f, pulse),
                        new Color(1.12f, 0.96f, 1.08f, 0.94f), KiraWorldVfx.HdrMagenta, KiraWorldVfx.HdrBrightGold,
                        pulse, animClock + u.Id, urgency: 0.25f, auraScale: 1.45f, rimGlowStrength: 0.80f);
                }
            }

            if (kd == null || kd.Mines.Count == 0) return;

            for (int i = 0; i < kd.Mines.Count; i++)
            {
                var m = kd.Mines[i];
                if (m.Kind == KiraMineKind.SeveredHand)
                {
                    if (FogOfWarView.IsActive && !showFullMark && FogOfWarView.SampleSmoothVisibility(m.Position) <= 0.05f)
                        continue;
                    var handGround = WorldScale.ToWorld(m.Position);
                    float handPhase = animClock * 7.2f + m.Id;
                    float handPulse = 0.5f + 0.5f * Mathf.Sin(handPhase);
                    float handFade = Mathf.Clamp01(m.Remaining / 0.35f);
                    float velSq = m.Velocity.LengthSquared();
                    bool isCrawling = velSq > 25f;
                    Vector3 handFwd = velSq > 1e-4f
                        ? new Vector3(m.Velocity.X, 0f, m.Velocity.Y).normalized
                        : Vector3.forward;
                    KiraSeveredHandMesh.DrawCrawlingHand(
                        handGround,
                        handFwd,
                        isCrawling,
                        animClock + m.Id * 0.7f,
                        handPulse,
                        handFade,
                        KiraTalents.SeveredHandMineTriggerRadius * WorldScale.MetersPerUnit);
                    continue;
                }
                if (m.Kind != KiraMineKind.Prop) continue;

                if (showFullMark)
                {
                    if (ownUnit == null && FogOfWarView.IsActive && FogOfWarView.SampleSmoothVisibility(m.Position) <= 0.05f)
                        continue;

                    float propRadMeters = 0.74f;
                    if (world != null && world.TryGetMapPropInfo(m.PropId, out _, out _, out float simPropRad, out _))
                        propRadMeters = Mathf.Clamp(simPropRad * WorldScale.MetersPerUnit * 1.24f, 0.58f, 1.85f);

                    var groundPos = WorldScale.ToWorld(m.Position);
                    float phase = animClock * 3.6f + m.Id * 1.17f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
                    float endFade = Mathf.Clamp01(m.Remaining / 0.35f);

                    // Anchor clearly above low/medium/flying props (cars, vending machines, benches, carried or launched objects)
                    // or cleanly in front of tall standing street lamps/trees so the prop mesh never hides Killer Queen's bomb mark!
                    Vector3 anchorBase;
                    float camPull;
                    if (owner != null && owner.TryGetMapPropVisual(m.PropId, out var propBounds, out _))
                    {
                        float meshHeight = Mathf.Max(0.4f, propBounds.size.y);
                        float propSpan = Mathf.Max(propBounds.extents.x, propBounds.extents.z);
                        if (meshHeight <= 2.45f)
                        {
                            float topY = Mathf.Max(propBounds.min.y + 1.24f, propBounds.max.y + 0.48f);
                            anchorBase = new Vector3(propBounds.center.x, topY, propBounds.center.z);
                            camPull = Mathf.Clamp(propSpan * 0.35f + 0.32f, 0.42f, 1.05f);
                        }
                        else
                        {
                            anchorBase = new Vector3(propBounds.center.x, propBounds.min.y + 2.05f, propBounds.center.z);
                            camPull = Mathf.Clamp(propSpan + 0.65f, 0.95f, 1.85f);
                        }
                    }
                    else
                    {
                        anchorBase = groundPos + Vector3.up * 1.55f;
                        camPull = Mathf.Clamp(propRadMeters * 0.55f + 0.35f, 0.48f, 1.15f);
                    }

                    anchorBase.y += 0.08f * Mathf.Sin(phase * 0.9f);
                    Vector3 toCam = KiraWorldVfx.ResolveCameraPullDir(anchorBase);
                    Vector3 markPos = anchorBase + toCam * camPull;

                    float sigilSize = Mathf.Lerp(0.82f, 0.90f, pulse);
                    var sigilCol = Color.Lerp(new Color(1.08f, 1.04f, 0.96f, 1f), new Color(1.24f, 1.16f, 1.00f, 1f), pulse);
                    sigilCol.a = Mathf.Lerp(0.94f, 1.0f, pulse) * endFade;
                    Color glowInner = Color.Lerp(KiraWorldVfx.HdrGold, KiraWorldVfx.HdrBrightGold, pulse);

                    KiraWorldVfx.DrawGlowingBombMark(
                        markPos,
                        camRot,
                        sigilSize,
                        sigilCol,
                        glowInner,
                        KiraWorldVfx.HdrMagenta,
                        pulse,
                        animClock + m.Id * 1.17f,
                        urgency: 0.20f,
                        auraScale: 1.62f,
                        rimGlowStrength: 0.84f);
                }
                else
                {
                    if (ownUnit == null || !ownUnit.IsAlive) continue;
                    if (kira.HasTalent(KiraTalents.AlreadyTouched)
                        && (world == null || !world.HasTrueSightAtPoint(m.Position, ownUnit.Team)))
                        continue;
                    if (System.Numerics.Vector2.DistanceSquared(ownUnit.Position, m.Position) > EnemyPropGlintSimRangeSq)
                        continue;
                    if (FogOfWarView.IsActive && FogOfWarView.SampleSmoothVisibility(m.Position) <= 0.05f)
                        continue;

                    var groundPos = WorldScale.ToWorld(m.Position);
                    float phase = animClock * 4.4f + m.Id * 1.9f;
                    float glintPulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 2.2f);
                    float glintScale = Mathf.Lerp(0.18f, 0.34f, glintPulse);
                    var glintCol = KiraWorldVfx.HdrViolet;
                    glintCol.a = Mathf.Lerp(0.24f, 0.62f, glintPulse);

                    var glintPos = owner != null && owner.TryGetMapPropVisual(m.PropId, out var enemyPropBounds, out _)
                        ? enemyPropBounds.center + Vector3.up * 0.25f
                        : groundPos + Vector3.up * 0.78f;

                    KiraWorldVfx.DrawGlint(glintPos, glintScale, glintCol, roll: 20f, cover: 0.45f, contrast: KiraWorldVfx.InkPlum);
                }
            }
        }

        void AddBurst(in ActiveBurst burst)
        {
            if (bursts.Count >= MaxActiveBursts)
                bursts.RemoveAt(0);
            bursts.Add(burst);
        }

        static Vector3 ResolveBlastDirection(Unit kira, int secondaryId, Vector3 fallbackFwd)
        {
            if (KiraD.TryUnpackCueDirection(secondaryId, out var packed))
            {
                var d = new Vector3(packed.X, 0f, packed.Y);
                if (d.sqrMagnitude > 1e-4f) return d.normalized;
            }
            if (KiraD.Of(kira) is KiraD kd)
            {
                var last = new Vector3(kd.LastBlastDirection.X, 0f, kd.LastBlastDirection.Y);
                if (last.sqrMagnitude > 1e-4f) return last.normalized;
            }
            if (fallbackFwd.sqrMagnitude > 1e-4f)
            {
                fallbackFwd.y = 0f;
                if (fallbackFwd.sqrMagnitude > 1e-4f) return fallbackFwd.normalized;
            }
            return Vector3.forward;
        }

        float NextRand01()
        {
            localRng ^= localRng << 13;
            localRng ^= localRng >> 17;
            localRng ^= localRng << 5;
            return (localRng & 0x00FFFFFFu) / 16777216f;
        }
    }
}
