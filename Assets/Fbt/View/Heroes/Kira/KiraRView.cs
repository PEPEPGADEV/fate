using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira R (<see cref="KiraR"/> — Killer Queen Stand Rush &amp; Explosive Palm Finisher):
    /// continuous curved rose-magenta Stand rush ribbon, high-velocity 10-hit alternating-hand punch streaks with 3D
    /// impact shock rings, camera-facing hit starbursts, ASBR Stand slashes, per-hit camera shake, victim slide momentum
    /// wake, 0.22 s explosive palm windup glint, and a grounded Heavy 3D volumetric explosion with twin directional shockwaves.
    /// </summary>
    internal sealed class KiraRView : IKiraAbilityView
    {
        const int RushRibbonTag = 600;
        const int VictimWakeRibbonTag = 601;

        struct FistPunchFx
        {
            public Vector3 Origin;
            public Vector3 Target;
            public Vector3 Direction;
            public Color PrimaryColor;
            public Color AccentColor;
            public float Delay;
            public float Elapsed;
            public float Duration;
            public float Width;
            public float ImpactSize;
            public float Roll;
            public bool SpawnRing;
        }

        struct ChestBrandFlash
        {
            public Vector3 Position;
            public Vector3 Direction;
            public float Elapsed;
            public float Duration;
            public bool ClashOnly;
        }

        readonly KiraExplosionVfx explosions;
        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly List<FistPunchFx> fistPunches = new List<FistPunchFx>(48);
        readonly List<ChestBrandFlash> chestBrands = new List<ChestBrandFlash>(6);

        KiraRPhase lastPhase;
        float finisherPoseRemaining;
        float victimFlinchRemaining;
        float victimFlinchSign = 1f;
        float rushPhase;
        int tickSoundSeq;
        bool rushVoicePlaying;
        bool wasRushDash;
        bool wasVictimSliding;

        public KiraRView(KiraExplosionVfx explosions, BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.explosions = explosions;
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            fistPunches.Clear();
            chestBrands.Clear();
            lastPhase = KiraRPhase.None;
            finisherPoseRemaining = 0f;
            victimFlinchRemaining = 0f;
            rushPhase = 0f;
            tickSoundSeq = 0;
            rushVoicePlaying = false;
            wasRushDash = false;
            wasVictimSliding = false;
            ribbons?.Detach(RushRibbonTag);
            ribbons?.Detach(VictimWakeRibbonTag);
        }

        public void Dispose() => Clear();

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden)
        {
            if (hidden || !(ability is KiraR) || e?.Animation == null || kira == null)
                return;
            string clip = KiraLoadoutView.ResolveExactClip(e.Animation, "barrage_start", "attack_alternate_1");
            if (clip != null)
            {
                e.ActionBaseRate = 1.65f;
                e.ActionRemaining = Mathf.Max(0.20f, ability.CastTimeFor(kira) + 0.12f);
                e.PlayOutRate = -1f;
                UnitViews.PlayFromStart(e, clip, 1.65f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.06f);
            }
        }

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            if (finisherPoseRemaining > 0f)
                finisherPoseRemaining = Mathf.Max(0f, finisherPoseRemaining - dt);
            if (victimFlinchRemaining > 0f)
                victimFlinchRemaining = Mathf.Max(0f, victimFlinchRemaining - dt);

            if (kira == null || !kira.IsAlive)
            {
                CutRushVoiceIfInterrupted(e);
                lastPhase = KiraRPhase.None;
                finisherPoseRemaining = 0f;
                return false;
            }

            var kiraR = KiraR.Of(kira);
            if (kiraR != null && kiraR.IsBarraging)
            {
                if (!hidden && e?.Animation != null)
                {
                    if (kiraR.Phase == KiraRPhase.RushDash)
                    {
                        string clip = KiraLoadoutView.ResolveExactClip(e.Animation, "barrage_start", "attack_alternate_1");
                        if (clip != null)
                        {
                            if (lastPhase != KiraRPhase.RushDash || string.IsNullOrEmpty(e.Clip))
                            {
                                e.ActionBaseRate = 1.75f;
                                e.ActionRemaining = 0.30f;
                                e.PlayOutRate = -1f;
                                UnitViews.PlayFromStart(e, clip, 1.75f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.06f);
                            }
                            else
                            {
                                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                            }
                        }
                    }
                    else if (kiraR.Phase == KiraRPhase.Finisher)
                    {
                        string endClip = KiraLoadoutView.ResolveExactClip(e.Animation, "barrage_end", "attack_3");
                        if (endClip != null)
                        {
                            if (lastPhase != KiraRPhase.Finisher || e.Clip != endClip)
                            {
                                e.ActionBaseRate = 1.95f;
                                e.ActionRemaining = kiraR.FinisherWindupDuration + 0.34f;
                                e.PlayOutRate = 1.25f;
                                UnitViews.PlayFromStart(e, endClip, 1.95f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.05f);
                            }
                            else
                            {
                                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.18f);
                            }
                        }
                    }
                    else
                    {
                        string loopClip = KiraLoadoutView.ResolveExactClip(e.Animation, "barrage_loop", "stand_alternate");
                        if (loopClip != null)
                        {
                            if (e.Animation[loopClip] is AnimationState st)
                                st.wrapMode = WrapMode.Loop;
                            bool enteringFlurry = lastPhase != KiraRPhase.Barrage;
                            if (enteringFlurry || e.Clip != loopClip || !e.Animation.IsPlaying(loopClip))
                            {
                                e.ActionBaseRate = 1.55f;
                                e.ActionRemaining = Mathf.Max(0.24f, kiraR.BarrageRemaining + 0.12f);
                                e.PlayOutRate = -1f;
                                UnitViews.PlayFromStart(e, loopClip, 1.55f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.07f);
                            }
                            else
                            {
                                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                            }
                        }
                    }
                }

                lastPhase = kiraR.Phase;
                return true;
            }

            if (lastPhase == KiraRPhase.Barrage && finisherPoseRemaining <= 0f)
                CutRushVoiceIfInterrupted(e);

            lastPhase = KiraRPhase.None;

            if (finisherPoseRemaining > 0f && !hidden && e?.Animation != null
                && !kira.MoveTarget.HasValue && kira.Dash == null && kira.Casting == null)
            {
                e.ActionRemaining = Mathf.Max(e.ActionRemaining, finisherPoseRemaining);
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
            var kiraR = KiraR.Of(kira);
            int cueId = KiraR.UnpackCueId(ev.SecondaryId);
            Vector3 barrageDir = ResolveCueForward(ev.SecondaryId, kiraR, casterFwd);

            switch (cueId)
            {
                case KiraCue.BarrageDashStart:
                {
                    if (!hidden && e?.Animation != null)
                    {
                        string startClip = KiraLoadoutView.ResolveExactClip(e.Animation, "barrage_start", "attack_alternate_1");
                        if (startClip != null)
                        {
                            e.ActionBaseRate = 1.75f;
                            e.ActionRemaining = 0.30f;
                            e.PlayOutRate = -1f;
                            UnitViews.PlayFromStart(e, startClip, 1.75f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.05f);
                        }
                    }
                    if (!hidden)
                    {
                        rushVoicePlaying = true;
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceRStandRush, KiraAudioBank.DefaultVoiceVolume * 0.96f);
                    }
                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandRush, worldPos + Vector3.up * 0.90f, kira, 0.98f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 1.0f, barrageDir, 12, 3.4f, 8.0f, 0.52f,
                            0.095f, 0.44f, 0.14f, 0.26f, KiraWorldVfx.HdrMagenta, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum, gravity: 1.5f);
                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Zu,
                            worldPos + Vector3.up * 1.15f - barrageDir * 0.25f,
                            Vector3.up * 0.95f - barrageDir * 0.45f,
                            BrunoKatakanaVfx.Palette.MenacingPurple,
                            size: 0.68f,
                            duration: 0.46f,
                            tiltDeg: -14f,
                            tremorAmp: 0.024f,
                            gravity: 0.2f,
                            drag: 2.6f);
                        TriggerRushShake(owner, kiraR, ev.Position, own, 1.35f, 0.075f);
                    }
                    return true;
                }

                case KiraCue.BarrageGrabHit:
                {
                    tickSoundSeq = 0;
                    victimFlinchRemaining = 0.11f;
                    victimFlinchSign = -victimFlinchSign;
                    if (cuePosVisible)
                    {
                        Vector3 hitPos = worldPos + Vector3.up * 1.04f;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandHitL, hitPos, kira, 0.98f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDoubleHit, hitPos, kira, 0.78f, pitchScale: 1.04f);
                        explosions?.SpawnStandSlash(hitPos, barrageDir, scale: 2.10f, duration: 0.22f, rollDeg: -26f, goldTint: true);
                        SpawnPunchCluster(hitPos - barrageDir * 0.85f, hitPos, barrageDir, count: 4, baseSeq: 0, accentBeat: true);
                        ribbons?.EmitBurstSparks(
                            hitPos, barrageDir, 14, 4.0f, 9.2f, 0.82f,
                            0.10f, 0.38f, 0.14f, 0.28f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 4.5f);
                        KiraWorldVfx.FlashLight(hitPos, new Color(1.0f, 0.44f, 0.86f), 8.0f, 5.2f, 0.14f);

                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Do,
                            hitPos + Vector3.up * 0.38f,
                            barrageDir * 0.75f + Vector3.up * 1.35f,
                            BrunoKatakanaVfx.Palette.ZipperGold,
                            size: 0.86f,
                            duration: 0.56f,
                            tiltDeg: -10f,
                            tremorAmp: 0.030f,
                            gravity: 0.4f,
                            drag: 2.8f);
                        TriggerRushShake(owner, kiraR, ev.Position, own, 2.1f, 0.095f);
                    }
                    return true;
                }

                case KiraCue.BarrageStart:
                {
                    if (cuePosVisible)
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, barrageDir).normalized;
                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Ba,
                            worldPos + Vector3.up * 1.25f - right * 0.48f,
                            -right * 1.10f + Vector3.up * 1.05f,
                            BrunoKatakanaVfx.Palette.MenacingPurple,
                            size: 0.78f,
                            duration: 0.56f,
                            tiltDeg: 11f,
                            tremorAmp: 0.028f,
                            gravity: 0.35f,
                            drag: 2.6f);
                    }
                    return true;
                }

                case KiraCue.BarrageTick:
                {
                    victimFlinchRemaining = 0.095f;
                    victimFlinchSign = -victimFlinchSign;
                    int seq = tickSoundSeq++;
                    int totalTicks = Mathf.Max(2, kiraR != null ? kiraR.BarrageTicks : 10);
                    float ramp = Mathf.Clamp01(seq / (float)(totalTicks - 1));
                    bool accent = seq >= totalTicks - 2 || (seq % 3 == 2);

                    if (cuePosVisible)
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, barrageDir).normalized;
                        float yJitter = ((seq % 3) - 1) * 0.19f;
                        float xJitter = ((seq & 1) == 0 ? -1f : 1f) * 0.18f;
                        Vector3 hitPos = worldPos + Vector3.up * (1.04f + yJitter) + right * xJitter;

                        string hitClip = accent ? KiraAudioBank.SfxStandHitL
                            : (seq & 1) == 0 ? KiraAudioBank.SfxStandHitS : KiraAudioBank.SfxStandHitM;
                        float pitch = 0.96f + ramp * 0.16f + ((seq & 1) == 0 ? -0.02f : 0.03f);
                        KiraAudioBank.PlayPositional(owner, hitClip, hitPos, kira, accent ? 0.88f : 0.72f, pitchScale: pitch);
                        if (seq % 3 == 0)
                        {
                            string swing = (seq % 6 == 0) ? KiraAudioBank.SfxStandSwing1 : KiraAudioBank.SfxStandSwing3;
                            KiraAudioBank.PlayPositional(owner, swing, hitPos, kira, 0.54f, pitchScale: 1.08f + ramp * 0.12f);
                        }

                        if (seq % 2 == 1)
                        {
                            katakana?.SpawnGlyph(
                                (seq % 4 == 1) ? BrunoKatakanaVfx.Glyph.Do : BrunoKatakanaVfx.Glyph.Ba,
                                hitPos + right * ((seq & 2) == 0 ? 0.56f : -0.56f) + Vector3.up * 0.18f,
                                right * ((seq & 2) == 0 ? 1.25f : -1.25f) + Vector3.up * 1.1f + barrageDir * 0.6f,
                                accent ? BrunoKatakanaVfx.Palette.ZipperGold : BrunoKatakanaVfx.Palette.MenacingPurple,
                                size: accent ? 0.72f : 0.58f,
                                duration: 0.28f,
                                tiltDeg: (seq & 1) == 0 ? -13f : 14f,
                                tremorAmp: 0.028f);
                        }

                        bool useLeftHand = (seq & 1) == 0;
                        Vector3 fistOrigin = ResolveStandFistOrigin(owner, owner?.boundClient?.World, kira, e, useLeftHand, barrageDir, hitPos - barrageDir * 0.82f);
                        explosions?.SpawnStandSlash(
                            hitPos,
                            barrageDir,
                            scale: accent ? 2.05f : 1.56f,
                            duration: 0.16f,
                            rollDeg: useLeftHand ? -34f : 36f,
                            goldTint: accent);
                        SpawnPunchCluster(fistOrigin, hitPos, barrageDir, count: accent ? 5 : 4, baseSeq: seq, accentBeat: accent);

                        // Punch-impact sparks bursting forward along the rush + ground-level momentum scuffs!
                        ribbons?.EmitBurstSparks(
                            hitPos, barrageDir * 1.15f + right * (xJitter * 1.3f) + Vector3.up * 0.22f,
                            accent ? 10 : 6, 4.0f, 9.6f, 0.72f,
                            0.09f, 0.36f, 0.12f, 0.24f,
                            KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 5.0f);
                        if (seq % 2 == 0)
                        {
                            ribbons?.EmitBurstSparks(
                                worldPos + Vector3.up * 0.12f, -barrageDir * 0.65f + Vector3.up * 0.55f,
                                4, 2.4f, 5.2f, 0.65f,
                                0.075f, 0.24f, 0.12f, 0.22f,
                                KiraWorldVfx.HdrMagenta, KiraWorldVfx.HdrGold, KiraWorldVfx.InkPlum, gravity: 7.5f);
                        }
                        if (accent)
                            KiraWorldVfx.FlashLight(hitPos, new Color(1.0f, 0.52f, 0.84f), 6.2f, 4.5f, 0.10f);

                        TriggerRushShake(owner, kiraR, ev.Position, own, 0.78f + ramp * 0.42f, accent ? 0.055f : 0.045f);
                    }
                    return true;
                }

                case KiraCue.BarrageFinisherWindup:
                {
                    rushVoicePlaying = false;
                    if (!hidden)
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceRFinisher, KiraAudioBank.DefaultVoiceVolume * 1.02f);

                    if (cuePosVisible)
                    {
                        Vector3 palmPos = ResolveStandFistOrigin(owner, owner?.boundClient?.World, kira, e, useLeftHand: false, barrageDir, worldPos + Vector3.up * 1.05f - barrageDir * 0.45f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDetonatorClick, palmPos, kira, 0.96f, pitchScale: 1.06f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark1, palmPos, kira, 0.76f, pitchScale: 1.12f);
                        ribbons?.EmitBurstSparks(
                            palmPos, barrageDir * 0.6f + Vector3.up * 0.4f, 12, 2.8f, 6.8f, 0.95f,
                            0.09f, 0.32f, 0.14f, 0.24f,
                            KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, gravity: 2.5f);
                        KiraWorldVfx.FlashLight(palmPos, new Color(1.0f, 0.68f, 0.26f), 9.0f, 5.8f, 0.20f);
                        TriggerRushShake(owner, kiraR, ev.Position, own, 1.35f, 0.08f);
                    }
                    return true;
                }

                case KiraCue.BarrageFinisher:
                {
                    rushVoicePlaying = false;
                    finisherPoseRemaining = 0.30f;
                    if (!hidden && e?.Animation != null)
                    {
                        string endClip = KiraLoadoutView.ResolveExactClip(e.Animation, "barrage_end", "attack_3");
                        if (endClip != null && e.Clip != endClip)
                        {
                            e.ActionBaseRate = 1.95f;
                            e.ActionRemaining = 0.30f;
                            e.PlayOutRate = 1.25f;
                            UnitViews.PlayFromStart(e, endClip, 1.95f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.05f);
                        }
                    }

                    if (cuePosVisible)
                    {
                        Vector3 chestPos = worldPos + Vector3.up * 1.06f;
                        // Heavy grounded 3D volumetric ASBR explosion shifted slightly forward along barrageDir
                        // so Killer Queen's palm follow-through stays crisp while the fireball erupts right through the victim!
                        Vector3 blastCenter = chestPos + barrageDir * 0.48f;

                        // Roaring layered ASBR explosive palm impact SFX!
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, blastCenter, kira, 1.00f, pitchScale: 0.88f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire3, blastCenter, kira, 0.96f, pitchScale: 0.92f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, blastCenter, kira, 0.92f, pitchScale: 0.90f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxGroundHit, worldPos, kira, 0.84f, pitchScale: 0.90f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDoubleHit, blastCenter, kira, 0.82f, pitchScale: 0.94f);

                        explosions?.SpawnExplosion(
                            blastCenter,
                            radiusMeters: 3.35f,
                            KiraBlastTier.Heavy,
                            directionalDir: barrageDir,
                            grounded: true,
                            durationScale: 0.96f);
                        explosions?.SpawnStandSlash(blastCenter, barrageDir, scale: 2.65f, duration: 0.24f, rollDeg: -18f, goldTint: true);
                        SpawnPunchCluster(chestPos - barrageDir * 0.85f, blastCenter + barrageDir * 0.45f, barrageDir, count: 5, baseSeq: tickSoundSeq + 2, accentBeat: true);

                        if (chestBrands.Count >= 6) chestBrands.RemoveAt(0);
                        chestBrands.Add(new ChestBrandFlash
                        {
                            Position = blastCenter,
                            Direction = barrageDir,
                            Elapsed = 0f,
                            Duration = 0.62f,
                            ClashOnly = false,
                        });

                        ribbons?.EmitBurstSparks(
                            blastCenter, barrageDir * 1.05f + Vector3.up * 0.35f, 24, 5.2f, 13.8f, 0.64f,
                            0.12f, 0.56f, 0.20f, 0.46f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, gravity: 7.5f);
                        KiraWorldVfx.FlashLight(blastCenter, new Color(1.0f, 0.56f, 0.28f), 15.5f, 8.5f, 0.24f);

                        Vector3 right = Vector3.Cross(Vector3.up, barrageDir).normalized;
                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Do,
                            blastCenter + Vector3.up * 0.48f + right * 0.22f,
                            barrageDir * 1.55f + Vector3.up * 1.75f + right * 0.55f,
                            BrunoKatakanaVfx.Palette.ZipperGold,
                            size: 1.24f,
                            duration: 0.88f,
                            tiltDeg: -11f,
                            tremorAmp: 0.040f,
                            gravity: 0.40f,
                            drag: 2.4f);
                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Ba,
                            blastCenter + Vector3.up * 0.28f - right * 0.42f,
                            barrageDir * 0.95f + Vector3.up * 1.35f - right * 1.15f,
                            BrunoKatakanaVfx.Palette.MenacingPurple,
                            size: 0.96f,
                            duration: 0.74f,
                            tiltDeg: 13f,
                            tremorAmp: 0.032f,
                            gravity: 0.45f,
                            drag: 2.6f);

                        TriggerRushShake(owner, kiraR, ev.Position, own, 3.95f, 0.18f);
                    }
                    return true;
                }

                case KiraCue.BarrageClash:
                {
                    CutRushVoiceIfInterrupted(e);
                    if (cuePosVisible)
                    {
                        Vector3 clashPos = worldPos + Vector3.up * 0.98f;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandGuard, clashPos, kira, 1.0f);

                        if (chestBrands.Count >= 6) chestBrands.RemoveAt(0);
                        chestBrands.Add(new ChestBrandFlash
                        {
                            Position = clashPos,
                            Direction = barrageDir,
                            Elapsed = 0f,
                            Duration = 0.30f,
                            ClashOnly = true,
                        });
                        ribbons?.EmitBurstSparks(
                            clashPos, Vector3.up, 14, 3.5f, 8.8f, 0.95f,
                            0.10f, 0.38f, 0.16f, 0.30f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 5.5f);

                        Vector3 right = Vector3.Cross(Vector3.up, barrageDir).normalized;
                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Ba,
                            clashPos + Vector3.up * 0.34f + right * 0.25f,
                            right * 1.15f + Vector3.up * 1.35f,
                            BrunoKatakanaVfx.Palette.ZipperGold,
                            size: 0.94f,
                            duration: 0.66f,
                            tiltDeg: -12f,
                            tremorAmp: 0.032f,
                            gravity: 0.40f,
                            drag: 2.6f);
                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Tsu,
                            clashPos + Vector3.up * 0.22f - right * 0.30f,
                            -right * 1.05f + Vector3.up * 1.05f,
                            BrunoKatakanaVfx.Palette.MenacingPurple,
                            size: 0.64f,
                            duration: 0.54f,
                            tiltDeg: 14f,
                            tremorAmp: 0.026f,
                            gravity: 0.40f,
                            drag: 2.6f);

                        TriggerRushShake(owner, kiraR, ev.Position, own, 2.25f, 0.10f);
                    }
                    return true;
                }

                default:
                    return false;
            }
        }

        public void DrawHeroLate(
            UnitViews owner,
            UnitViews.Entry e,
            Simulation world,
            Unit kira,
            Unit ownUnit,
            float dt,
            bool paused)
        {
            float stepDt = paused ? 0f : dt;
            rushPhase += stepDt;
            var kiraR = KiraR.Of(kira);

            bool rushingNow = false;
            bool slidingNow = false;
            if (kira != null && kira.IsAlive && kiraR != null)
            {
                Vector3 barrageDir = ResolveBarrageForward(kiraR, KiraLoadoutView.ResolveFlatForward(kira, e?.Transform));

                // 1. Live curved rose-magenta & gold Stand Rush ribbon behind Killer Queen during Phase 1!
                if (kiraR.Phase == KiraRPhase.RushDash && TryGetVisibleStandPos(owner, world, kira, out var standPos))
                {
                    rushingNow = true;
                    Vector3 torso = standPos + Vector3.up * 1.05f;
                    ribbons?.PushPoint(RushRibbonTag, torso, KiraRibbonStyle.StandMagenta, halfWidth: 0.48f, nodeLife: 0.24f, tint: Color.white, cover: 0.88f, boost: 1.46f, minStep: 0.08f);
                    Color knuckleCol = KiraWorldVfx.HdrBrightGold;
                    knuckleCol.a = 0.92f;
                    KiraWorldVfx.DrawGlint(torso + barrageDir * 0.44f, 0.66f, knuckleCol, roll: rushPhase * 280f, cover: 0.55f, contrast: KiraWorldVfx.InkPlum);
                }

                // 2. Finisher palm-charge buildup directly on Killer Queen's right palm during the 0.22 s windup!
                if (kiraR.Phase == KiraRPhase.Finisher)
                {
                    float windT = Mathf.Clamp01(kiraR.PhaseElapsed / Mathf.Max(0.06f, kiraR.FinisherWindupDuration));
                    Vector3 palmPos = ResolveStandFistOrigin(owner, world, kira, e, useLeftHand: false, barrageDir, WorldScale.ToWorld(kiraR.VictimPos) + Vector3.up * 1.05f - barrageDir * 0.45f);
                    Color chargeCol = Color.Lerp(KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, windT);
                    chargeCol.a = 0.96f;
                    KiraWorldVfx.DrawGlint(palmPos, Mathf.Lerp(0.65f, 1.55f, windT), chargeCol, roll: rushPhase * 340f, cover: 0.60f, contrast: KiraWorldVfx.InkCrimson);
                    Quaternion ringRot = Quaternion.LookRotation(barrageDir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                    Color ringCol = chargeCol;
                    ringCol.a = 0.88f * (0.35f + 0.65f * windT);
                    KiraWorldVfx.DrawShockRing3D(palmPos, ringRot, Mathf.Lerp(0.95f, 0.24f, windT), 0.72f, rushPhase * 4f, ringCol, KiraWorldVfx.InkPlum);
                }

                // 3. Held victim hit-flinch + live forward motion wake + directional chevron launch guide!
                if ((kiraR.Phase == KiraRPhase.Barrage || kiraR.Phase == KiraRPhase.Finisher)
                    && owner != null
                    && kiraR.VictimId >= 0
                    && (uint)kiraR.VictimId < (uint)owner.entries.Count)
                {
                    var ve = owner.entries[kiraR.VictimId];
                    if (ve?.Transform != null && ve.CurrentUnit != null && ve.CurrentUnit.IsAlive && !ve.HiddenByFog)
                    {
                        var origin = kiraR.VictimPos;
                        var end = origin + kiraR.BarrageDirection * kiraR.FinisherKnockbackDistance;
                        if (world.Nav != null && world.Nav.IsLoaded && !world.Nav.TraceDashSegment(origin, end, out var safe))
                            end = safe;
                        Vector3 start = WorldScale.ToWorld(origin) + Vector3.up * 0.065f;
                        Vector3 targetPos = WorldScale.ToWorld(end) + Vector3.up * 0.065f;
                        if ((targetPos - start).sqrMagnitude > 0.04f)
                        {
                            bool fin = kiraR.Phase == KiraRPhase.Finisher;
                            Color railGold = fin ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold;
                            railGold.a = fin ? 0.82f : 0.48f;
                            KiraWorldVfx.DrawVectorRail(start, targetPos, width: fin ? 0.56f : 0.42f, phase: rushPhase * 1.4f, urgency: fin ? 1.0f : 0.42f, primary: railGold, secondary: KiraWorldVfx.HdrMagenta);
                        }

                        if (kiraR.Phase == KiraRPhase.Barrage)
                        {
                            slidingNow = true;
                            ribbons?.PushPoint(
                                VictimWakeRibbonTag,
                                ve.Transform.position + Vector3.up * 0.20f,
                                KiraRibbonStyle.StandMagenta,
                                halfWidth: 0.28f,
                                nodeLife: 0.22f,
                                tint: new Color(1f, 0.86f, 0.96f, 0.72f),
                                cover: 0.76f,
                                boost: 1.22f,
                                minStep: 0.07f);
                        }

                        Vector3 right = Vector3.Cross(Vector3.up, barrageDir).normalized;
                        float flinchU = Mathf.Clamp01(victimFlinchRemaining / 0.095f);
                        float pitch = -8f - flinchU * 13f;
                        float roll = victimFlinchSign * flinchU * 11.5f;
                        ve.Transform.position += barrageDir * (flinchU * 0.11f) + right * (victimFlinchSign * flinchU * 0.055f);
                        ve.Transform.rotation = Quaternion.LookRotation(-barrageDir, Vector3.up) * Quaternion.Euler(pitch, 0f, roll);

                        string hurtClip = KiraLoadoutView.ResolveExactClip(ve.Animation, "hurt", "knockback", "flail", "stun");
                        if (hurtClip != null && ve.Animation[hurtClip] is AnimationState hurtSt)
                            UnitViews.SampleClipAt(ve, hurtClip, hurtSt.length * (0.14f + flinchU * 0.28f));
                    }
                }
            }

            if (!rushingNow && wasRushDash)
                ribbons?.Detach(RushRibbonTag);
            wasRushDash = rushingNow;

            if (!slidingNow && wasVictimSliding)
                ribbons?.Detach(VictimWakeRibbonTag);
            wasVictimSliding = slidingNow;

            StepAndDrawFistPunches(stepDt);
            StepAndDrawChestBrands(stepDt);
        }

        void SpawnPunchCluster(Vector3 standOrigin, Vector3 victimHitPos, Vector3 barrageDir, int count, int baseSeq, bool accentBeat)
        {
            Vector3 right = Vector3.Cross(Vector3.up, barrageDir).normalized;
            for (int k = 0; k < count; k++)
            {
                if (fistPunches.Count >= 48) fistPunches.RemoveAt(0);

                int idx = baseSeq * 5 + k;
                float angle = idx * 2.39996f;
                float radRight = Mathf.Cos(angle) * (0.24f + (k & 1) * 0.16f);
                float radUp = Mathf.Sin(angle) * (0.20f + ((k >> 1) & 1) * 0.15f);

                Vector3 start = standOrigin + right * radRight + Vector3.up * radUp - barrageDir * 0.10f;
                Vector3 end = victimHitPos + right * (radRight * 0.34f) + Vector3.up * (radUp * 0.34f) + barrageDir * 0.42f;
                Vector3 punchVec = end - start;
                float dist = punchVec.magnitude;
                Vector3 punchDir = dist > 1e-3f ? punchVec / dist : barrageDir;

                bool goldLead = ((baseSeq + k) & 1) == 1;
                fistPunches.Add(new FistPunchFx
                {
                    Origin = start,
                    Target = end,
                    Direction = punchDir,
                    PrimaryColor = goldLead ? KiraWorldVfx.HdrBrightGold : KiraWorldVfx.HdrMagenta,
                    AccentColor = goldLead ? KiraWorldVfx.HdrMagenta : KiraWorldVfx.HdrBrightGold,
                    Delay = k * 0.013f,
                    Elapsed = 0f,
                    Duration = 0.125f + (k & 1) * 0.022f,
                    Width = k == 0 ? 0.26f : 0.16f,
                    ImpactSize = k == 0 ? (accentBeat ? 1.18f : 0.90f) : 0f,
                    Roll = idx * 47f,
                    SpawnRing = k == 0,
                });
            }
        }

        void StepAndDrawFistPunches(float dt)
        {
            if (fistPunches.Count == 0) return;
            Quaternion camRot = KiraWorldVfx.CameraRotation;
            Vector3 camBack = camRot * Vector3.back;

            for (int i = fistPunches.Count - 1; i >= 0; i--)
            {
                var s = fistPunches[i];
                if (s.Delay > 0f)
                {
                    s.Delay -= dt;
                    if (s.Delay > 0f) { fistPunches[i] = s; continue; }
                    s.Elapsed = -s.Delay;
                    s.Delay = 0f;
                }
                else
                {
                    s.Elapsed += dt;
                }

                if (s.Elapsed >= s.Duration)
                {
                    fistPunches.RemoveAt(i);
                    continue;
                }
                fistPunches[i] = s;

                float u = s.Elapsed / s.Duration;
                float inv = 1f - u;
                float drive = Mathf.Clamp01(0.50f + 2.6f * u);
                Vector3 head = Vector3.Lerp(s.Origin, s.Target, drive);
                Vector3 tail = Vector3.Lerp(s.Origin, s.Target, u * u);

                Color ink = s.PrimaryColor;
                ink.a = inv * 0.96f;
                KiraWorldVfx.DrawStreak(head, tail, s.Width * (1.15f - u * 0.65f), ink, KiraWorldVfx.InkPlum, cover: 0.72f);

                // Tight 3D punch shockwave ring snapping off each landing fist at the chest impact plane
                if (s.SpawnRing && u < 0.68f)
                {
                    float pu = u / 0.68f;
                    Quaternion coneRot = Quaternion.LookRotation(s.Direction, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                    Color coneCol = s.AccentColor;
                    coneCol.a = (1f - pu) * 0.76f;
                    KiraWorldVfx.DrawShockRing3D(s.Target - s.Direction * 0.12f, coneRot, Mathf.Lerp(0.12f, 0.44f, pu), 0.78f, rushPhase * 3.5f, coneCol, KiraWorldVfx.InkPlum);
                }

                // Crisp starburst hit-flash on the victim's chest (never covers Killer Queen's silhouette!)
                if (s.ImpactSize > 0f && u >= 0.10f)
                {
                    float age = (u - 0.10f) / 0.90f;
                    Vector3 visHit = s.Target + camBack * 0.20f;
                    Color flash = s.AccentColor;
                    flash.a = (1f - age) * 0.92f;
                    KiraWorldVfx.DrawImpact(visHit, s.ImpactSize, age, flash, roll: s.Roll, contrast: KiraWorldVfx.InkPlum, cover: 0.70f);
                    Color plumeCol = new Color(1.0f, 0.76f, 1.0f, (1f - age) * 0.68f);
                    KiraWorldVfx.DrawSwipePlume(visHit, camRot * Quaternion.Euler(0f, 0f, s.Roll), Vector3.one * (s.ImpactSize * 0.80f), plumeCol);
                }
            }
        }

        void StepAndDrawChestBrands(float dt)
        {
            if (chestBrands.Count == 0) return;
            Quaternion camRot = KiraWorldVfx.CameraRotation;
            Vector3 camBack = camRot * Vector3.back;

            for (int i = chestBrands.Count - 1; i >= 0; i--)
            {
                var b = chestBrands[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    chestBrands.RemoveAt(i);
                    continue;
                }
                chestBrands[i] = b;

                float u = Mathf.Clamp01(b.Elapsed / b.Duration);
                float inv = 1f - u;
                float easeOut = 1f - inv * inv;
                Color gold = KiraWorldVfx.HdrBrightGold;
                gold.a = inv * 0.96f;

                if (b.ClashOnly)
                {
                    KiraWorldVfx.DrawGlint(b.Position + camBack * 0.24f, 2.2f * inv, gold, roll: 18f, cover: 0.62f, contrast: KiraWorldVfx.InkPlum);
                    continue;
                }

                // Twin directional 3D shockwave rings ripping forward along the aimed blast vector!
                Quaternion dirRot = Quaternion.LookRotation(b.Direction, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                for (int r = 0; r < 2; r++)
                {
                    float ru = Mathf.Clamp01(u * 1.45f - r * 0.16f);
                    if (ru <= 0f || ru >= 1f) continue;
                    float rEase = 1f - (1f - ru) * (1f - ru);
                    Color rc = Color.Lerp(KiraWorldVfx.HdrBrightGold, r == 0 ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrMagenta, ru);
                    rc.a = (1f - ru) * 0.94f;
                    KiraWorldVfx.DrawShockRing3D(
                        b.Position + b.Direction * ((0.85f + r * 1.35f) * rEase),
                        dirRot,
                        Mathf.Lerp(0.42f, 2.35f - r * 0.35f, rEase),
                        0.74f,
                        rushPhase * 2.5f,
                        rc,
                        KiraWorldVfx.InkPlum);
                }

                if (u < 0.36f)
                {
                    float st = u / 0.36f;
                    Color impCol = KiraWorldVfx.HdrBrightGold;
                    impCol.a = (1f - st) * 0.96f;
                    KiraWorldVfx.DrawImpact(b.Position + camBack * 0.34f, 3.1f, st, impCol, roll: -18f, contrast: KiraWorldVfx.InkCrimson, cover: 0.72f);
                }

                // Crisp Killer Queen skull brand flash over the Heavy 3D volumetric explosion!
                if (u < 0.62f)
                {
                    float skullAlpha = Mathf.Sin(Mathf.Clamp01(u / 0.62f) * Mathf.PI);
                    KiraWorldVfx.DrawSkullSigil(b.Position + camBack * 0.42f, camRot, Mathf.Lerp(0.72f, 1.24f, easeOut), new Color(1.0f, 0.88f, 0.50f, skullAlpha * 0.92f));
                }
            }
        }

        void CutRushVoiceIfInterrupted(UnitViews.Entry e)
        {
            if (!rushVoicePlaying) return;
            rushVoicePlaying = false;
            if (e?.LoadoutView is KiraLoadoutView view)
                view.Voice.Cancel(e.VoiceAudio, UnitViews.LoadClip(KiraAudioBank.VoiceRStandRush));
        }

        static void TriggerRushShake(UnitViews owner, KiraR kiraR, System.Numerics.Vector2 simPos, bool own, float mag, float dur)
        {
            var world = owner?.boundClient?.World;
            var local = world?.GetUnit(owner.boundClient.OwnUnitId);
            if (own || (local != null && ((kiraR != null && local.Id == kiraR.VictimId) ||
                System.Numerics.Vector2.DistanceSquared(local.Position, simPos) < 460f * 460f)))
            {
                FollowCamera.Shake(mag, dur);
            }
        }

        static Vector3 ResolveCueForward(int secondaryId, KiraR kiraR, Vector3 fallbackFwd)
        {
            if (KiraR.TryUnpackCueDirection(secondaryId, out var packed))
            {
                var d = new Vector3(packed.X, 0f, packed.Y);
                if (d.sqrMagnitude > 1e-4f) return d.normalized;
            }
            return ResolveBarrageForward(kiraR, fallbackFwd);
        }

        static Vector3 ResolveBarrageForward(KiraR kiraR, Vector3 fallbackFwd)
        {
            if (kiraR != null)
            {
                var d = new Vector3(kiraR.BarrageDirection.X, 0f, kiraR.BarrageDirection.Y);
                if (d.sqrMagnitude > 1e-4f) return d.normalized;
            }
            if (fallbackFwd.sqrMagnitude > 1e-4f) return fallbackFwd.normalized;
            return Vector3.forward;
        }

        static bool TryGetVisibleStandPos(UnitViews owner, Simulation world, Unit kira, out Vector3 standWorldPos)
        {
            standWorldPos = default;
            if (owner == null || world == null || kira == null) return false;
            var ctrl = KiraStandController.Of(kira);
            var stand = ctrl?.GetActiveStand(world);
            if (stand == null || !stand.IsAlive || (uint)stand.Id >= (uint)owner.entries.Count) return false;
            var se = owner.entries[stand.Id];
            if (se == null || se.Transform == null || se.HiddenByFog) return false;
            standWorldPos = se.Transform.position;
            return true;
        }

        static Vector3 ResolveStandFistOrigin(
            UnitViews owner,
            Simulation world,
            Unit kira,
            UnitViews.Entry heroEntry,
            bool useLeftHand,
            Vector3 fwd,
            Vector3 fallback)
        {
            if (owner != null && world != null && kira != null && KiraStandController.Of(kira) is KiraStandController ctrl)
            {
                var stand = ctrl.GetActiveStand(world);
                if (stand != null && stand.IsAlive && (uint)stand.Id < (uint)owner.entries.Count)
                {
                    var se = owner.entries[stand.Id];
                    if (se?.Transform != null && !se.HiddenByFog)
                    {
                        return useLeftHand
                            ? KiraWorldVfx.ResolveLeftHandPos(se, stand, fwd)
                            : KiraWorldVfx.ResolveRightHandPos(se, stand, fwd);
                    }
                }
            }
            if (heroEntry?.Transform != null && !heroEntry.HiddenByFog)
                return heroEntry.Transform.position + Vector3.up * 1.02f;
            return fallback;
        }
    }
}
