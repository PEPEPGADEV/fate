using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira T (<see cref="KiraT"/> — First Bomb: Execution):
    /// 3 slow, heavy, 100% manually triggered directional 3D volumetric ASBR explosions (<see cref="KiraExplosionVfx"/>).
    /// Every blast physically launches the enemy along the cursor-aimed vector (280 / 350 / 460 u), with unmistakable
    /// 3→2→1 floating bomb pips over the victim, a live launch vector guide, upright Killer Queen thumb clicks,
    /// and Kira's signature <c>hha_tie_adjust</c> climax pose on the 3rd explosion.
    /// </summary>
    internal sealed class KiraTView : IKiraAbilityView
    {
        const float ClickPoseDuration = 0.34f;
        const float TieAdjustPoseDuration = 0.78f;
        const float Chest = 0.92f;

        readonly KiraExplosionVfx explosions;
        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;

        float aimPulsePhase;
        float poseRemaining;
        float poseDuration;
        string activePoseClip;
        float thumbClickFlash;
        int thumbClickStage;
        Vector3 faceVictimDir = Vector3.forward;

        public KiraTView(KiraExplosionVfx explosions, BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.explosions = explosions;
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            aimPulsePhase = poseRemaining = poseDuration = thumbClickFlash = 0f;
            activePoseClip = null;
            thumbClickStage = 0;
        }

        public void Dispose() => Clear();

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden)
        {
            if (hidden || !(ability is KiraT) || e?.Animation == null) return;
            poseRemaining = 0f;
            activePoseClip = null;
            string clip = KiraLoadoutView.ResolveExactClip(e.Animation, "hha_start", "dash");
            if (clip != null)
            {
                UnitViews.PlayFromStart(e, clip, 1.55f * kira.TimeScale, kira.TimeScale, fadeOverride: 0.055f);
                if (clip == "hha_start" && e.Animation[clip] is AnimationState st)
                    st.time = Mathf.Min(0.32f, st.length * 0.16f);
            }
        }

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            if (thumbClickFlash > 0f)
                thumbClickFlash = Mathf.Max(0f, thumbClickFlash - dt);

            if (hidden || e?.Transform == null || kira == null || !kira.IsAlive || poseRemaining <= 0f)
            {
                poseRemaining = 0f;
                return false;
            }

            // Never lock Kira's movement: walking, dashing, casting, or getting stunned immediately yields cleanly!
            if (kira.MoveTarget.HasValue || kira.Dash != null || kira.Casting != null || Simulation.IsEffectivelyStunned(kira))
            {
                poseRemaining = 0f;
                activePoseClip = null;
                return false;
            }

            poseRemaining = Mathf.Max(0f, poseRemaining - dt);
            if (poseRemaining <= 0f || e.Animation == null || string.IsNullOrEmpty(activePoseClip) || e.Animation[activePoseClip] == null)
            {
                poseRemaining = 0f;
                activePoseClip = null;
                return false;
            }

            if (faceVictimDir.sqrMagnitude > 1e-4f)
                e.Transform.rotation = Quaternion.RotateTowards(e.Transform.rotation, Quaternion.LookRotation(faceVictimDir, Vector3.up), dt * 620f);

            var st = e.Animation[activePoseClip];
            float u = 1f - Mathf.Clamp01(poseRemaining / Mathf.Max(0.05f, poseDuration));
            UnitViews.SampleClipAt(e, activePoseClip, st.length * u);
            return true;
        }

        public bool OnCue(UnitViews owner, UnitViews.Entry e, Unit kira, in SimEvent ev, bool own,
            bool hidden, bool cuePosVisible, Vector3 worldPos, Vector3 casterFwd)
        {
            if (kira == null || (uint)ev.AbilityIndex >= (uint)kira.Abilities.Count
                || !(kira.Abilities[ev.AbilityIndex] is KiraT t)) return false;

            switch (KiraT.UnpackCueId(ev.SecondaryId))
            {
                case KiraCue.SuperDashStart:
                    if (!hidden)
                        KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxStandRush, 0.90f);
                    return true;

                case KiraCue.SuperGrabHit:
                {
                    if (!hidden)
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceTSuperStart, KiraAudioBank.DefaultVoiceVolume * 1.04f);
                    if (cuePosVisible)
                    {
                        Vector3 hitPos = worldPos + Vector3.up * 1.10f;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandHitL, hitPos, kira, 0.96f);
                        explosions?.SpawnStandSlash(hitPos, casterFwd, scale: 2.15f, duration: 0.24f, rollDeg: -22f, goldTint: true);
                        ribbons?.EmitBurstSparks(
                            hitPos, Vector3.up, 12, 3.0f, 7.2f, 0.90f,
                            0.095f, 0.36f, 0.16f, 0.30f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 4.5f);
                        KiraWorldVfx.FlashLight(hitPos, new Color(1.0f, 0.62f, 0.34f), 9.0f, 6.0f, 0.14f);
                        TriggerSuperShake(owner, t, ev.Position, own, 1.6f, 0.08f);
                    }
                    return true;
                }

                case KiraCue.SuperThumbClick:
                {
                    int stage = Mathf.Clamp(KiraT.UnpackJuggleBlastIndex(ev.SecondaryId), 1, 3);
                    thumbClickStage = stage;
                    thumbClickFlash = 0.22f;

                    var world = owner?.boundClient?.World;
                    var victim = world != null && t.VictimUnitId >= 0 ? world.GetUnit(t.VictimUnitId) : null;
                    if (victim != null)
                    {
                        var d2 = victim.Position - kira.Position;
                        if (d2.LengthSquared() > 1f)
                            faceVictimDir = new Vector3(d2.X, 0f, d2.Y).normalized;
                    }
                    else if (casterFwd.sqrMagnitude > 1e-4f)
                    {
                        faceVictimDir = casterFwd.normalized;
                    }

                    // Standing Kira plays thumb_click on Blasts 1 & 2, and signature hha_tie_adjust on Blast 3!
                    if (!hidden && e?.Animation != null && !kira.MoveTarget.HasValue && kira.Dash == null && kira.Casting == null)
                    {
                        string want = stage >= 3
                            ? KiraLoadoutView.ResolveExactClip(e.Animation, "hha_tie_adjust", "thumb_click")
                            : KiraLoadoutView.ResolveExactClip(e.Animation, "thumb_click", "hha_hit");
                        if (want != null)
                        {
                            activePoseClip = want;
                            poseDuration = stage >= 3 ? TieAdjustPoseDuration : ClickPoseDuration;
                            poseRemaining = poseDuration;
                        }
                    }

                    if (cuePosVisible || !hidden)
                    {
                        float clickPitch = stage == 1 ? 0.98f : stage == 2 ? 1.05f : 0.90f;
                        Vector3 thumbPos = ResolveKillerQueenThumbPos(owner, world, kira, e, faceVictimDir);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDetonatorClick, thumbPos, kira, 1.0f, pitchScale: clickPitch);
                        ribbons?.EmitBurstSparks(
                            thumbPos, Vector3.up, 8, 2.2f, 5.4f, 0.85f,
                            0.075f, 0.26f, 0.12f, 0.22f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, gravity: 3.5f);
                        KiraWorldVfx.FlashLight(thumbPos, new Color(1.0f, 0.72f, 0.28f), 7.0f, 4.5f, 0.11f);
                    }
                    return true;
                }

                case KiraCue.SuperJuggleBlast:
                {
                    if (!cuePosVisible) return true;
                    int stage = Mathf.Clamp(KiraT.UnpackJuggleBlastIndex(ev.SecondaryId), 1, 3);
                    float angle = KiraT.UnpackVectorFinisherAngle(ev.SecondaryId);
                    Vector3 launchDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 center = ResolveVictimBlastCenter(owner, t, worldPos);

                    if (stage == 1)
                    {
                        // Snappy directional Blast 1 launching enemy cleanly.
                        explosions?.SpawnExplosion(center, radiusMeters: 2.15f, KiraBlastTier.Medium, directionalDir: launchDir, grounded: true, durationScale: 0.88f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire1, center, kira, 0.96f, pitchScale: 0.96f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, center, kira, 0.76f, pitchScale: 1.04f);
                        SpawnBlastKatakana(center, BrunoKatakanaVfx.Glyph.Do, 0.82f, -12f);
                        TriggerSuperShake(owner, t, ev.Position, own, 2.0f, 0.12f);
                    }
                    else
                    {
                        // Heavier, punchier directional Blast 2 escalating toward the finisher.
                        explosions?.SpawnExplosion(center, radiusMeters: 2.55f, KiraBlastTier.Heavy, directionalDir: launchDir, grounded: true, durationScale: 0.94f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire3, center, kira, 1.00f, pitchScale: 0.92f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveM, center, kira, 0.88f, pitchScale: 0.95f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, center, kira, 0.80f, pitchScale: 0.96f);
                        SpawnBlastKatakana(center, BrunoKatakanaVfx.Glyph.Ba, 0.94f, 11f);
                        TriggerSuperShake(owner, t, ev.Position, own, 2.8f, 0.14f);
                    }

                    ribbons?.EmitBurstSparks(
                        center,
                        launchDir * 0.82f + Vector3.up * 0.35f,
                        count: 16 + stage * 5,
                        speedMin: 4.2f + stage * 0.9f,
                        speedMax: 10.5f + stage * 2.2f,
                        spread: 0.95f,
                        width: 0.105f + stage * 0.012f,
                        length: 0.44f + stage * 0.08f,
                        lifeMin: 0.22f,
                        lifeMax: 0.46f,
                        primary: KiraWorldVfx.HdrBrightGold,
                        secondary: KiraWorldVfx.HdrCrimson,
                        contrast: KiraWorldVfx.InkPlum,
                        gravity: 7.0f);
                    return true;
                }

                case KiraCue.SuperVectorFinisher:
                {
                    float angle = KiraT.UnpackVectorFinisherAngle(ev.SecondaryId);
                    Vector3 launchDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 center = ResolveVictimBlastCenter(owner, t, worldPos);

                    if (cuePosVisible)
                    {
                        // CLIMAX BLAST 3: Punchy Massive directional finisher sized for clear MOBA screen readability.
                        explosions?.SpawnExplosion(center, radiusMeters: 2.95f, KiraBlastTier.Massive, directionalDir: launchDir, grounded: true, durationScale: 0.96f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, center, kira, 1.00f, pitchScale: 0.85f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, center, kira, 0.96f, pitchScale: 0.88f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxGroundHit, center, kira, 0.88f, pitchScale: 0.86f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire2, center, kira, 0.84f, pitchScale: 0.84f);

                        ribbons?.EmitBurstSparks(
                            center, launchDir * 0.88f + Vector3.up * 0.28f, 20, 4.8f, 12.0f, 0.65f,
                            0.110f, 0.50f, 0.20f, 0.44f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, gravity: 7.5f);

                        SpawnBlastKatakana(center + Vector3.up * 0.35f, BrunoKatakanaVfx.Glyph.Do, 1.04f, -13f);
                        SpawnBlastKatakana(center - launchDir * 0.45f, BrunoKatakanaVfx.Glyph.Ba, 0.86f, 14f);
                        TriggerSuperShake(owner, t, ev.Position, own, 3.5f, 0.18f);
                    }
                    return true;
                }
            }
            return false;
        }

        static Vector3 ResolveVictimBlastCenter(UnitViews owner, KiraT t, Vector3 fallbackGround)
        {
            var world = owner?.boundClient?.World;
            if (owner != null && world != null && t.VictimUnitId >= 0 && (uint)t.VictimUnitId < (uint)owner.entries.Count)
            {
                var ve = owner.entries[t.VictimUnitId];
                if (ve?.Transform != null && !ve.HiddenByFog)
                    return ve.Transform.position + Vector3.up * Chest;
            }
            return fallbackGround + Vector3.up * Chest;
        }

        void SpawnBlastKatakana(Vector3 center, BrunoKatakanaVfx.Glyph glyph, float size, float tilt)
        {
            if (katakana == null) return;
            katakana.SpawnGlyph(
                glyph,
                center + Vector3.up * 0.45f,
                Vector3.up * 1.45f,
                glyph == BrunoKatakanaVfx.Glyph.Do ? BrunoKatakanaVfx.Palette.ZipperGold : BrunoKatakanaVfx.Palette.MenacingPurple,
                size: size,
                duration: 0.72f,
                tiltDeg: tilt,
                tremorAmp: 0.036f,
                outerRimAlpha: 0.98f,
                gravity: 0.35f,
                drag: 2.3f);
        }

        static void TriggerSuperShake(UnitViews owner, KiraT t, System.Numerics.Vector2 simPos, bool own, float mag, float dur)
        {
            var world = owner?.boundClient?.World;
            var local = world?.GetUnit(owner.boundClient.OwnUnitId);
            if (own || (local != null && (local.Id == t.VictimUnitId ||
                System.Numerics.Vector2.DistanceSquared(local.Position, simPos) < 560f * 560f)))
            {
                FollowCamera.Shake(mag, dur);
            }
        }

        public void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused)
        {
            if (owner == null || world == null || kira == null) return;
            if (paused) dt = 0f;
            aimPulsePhase += dt;

            // Crisp thumb-click glint anchored directly on Killer Queen's right thumb bone!
            if (thumbClickFlash > 0f && kira.IsAlive)
            {
                float u = 1f - Mathf.Clamp01(thumbClickFlash / 0.22f);
                Vector3 thumbPos = ResolveKillerQueenThumbPos(owner, world, kira, e, faceVictimDir);
                Color gCol = thumbClickStage >= 3 ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold;
                gCol.a = (1f - u) * 0.96f;
                KiraWorldVfx.DrawGlint(thumbPos, Mathf.Lerp(1.35f, 0.35f, u), gCol, roll: 24f - u * 40f, cover: 0.55f, contrast: KiraWorldVfx.InkPlum);
            }

            var t = KiraT.Of(kira);
            if (t != null && t.IsExecutionActive && kira.IsAlive)
                DrawActiveExecutionGuide(owner, e, world, kira, t, ownUnit);
        }

        void DrawActiveExecutionGuide(
            UnitViews owner,
            UnitViews.Entry heroEntry,
            Simulation world,
            Unit kira,
            KiraT kiraT,
            Unit ownUnit)
        {
            int victimId = kiraT.VictimUnitId;
            var victim = victimId >= 0 ? world.GetUnit(victimId) : null;
            if (victim == null || !victim.IsAlive) return;

            bool allyViewer = ownUnit != null && ownUnit.Team == kira.Team;
            if (!allyViewer && FogOfWarView.IsActive && FogOfWarView.SampleSmoothVisibility(victim.Position) <= 0.03f) return;

            Vector3 victimWorld = WorldScale.ToWorld(victim.Position);
            if ((uint)victimId < (uint)owner.entries.Count && owner.entries[victimId]?.Transform != null && !owner.entries[victimId].HiddenByFog)
                victimWorld = owner.entries[victimId].Transform.position;

            Vector3 victimGround = new Vector3(victimWorld.x, WorldScale.GroundY(victimWorld.x, victimWorld.z), victimWorld.z);

            // 1. Floating Killer Queen skull + 3 -> 2 -> 1 glowing First Bomb charge pips directly over the marked victim!
            Quaternion camRot = KiraWorldVfx.CameraRotation;
            Vector3 camRight = camRot * Vector3.right;
            Vector3 camUp = camRot * Vector3.up;
            int remaining = Mathf.Clamp(kiraT.BlastsRemaining, 1, 3);
            bool readyNow = kiraT.IsNextBlastArmed;
            float readyPulse = readyNow ? (0.82f + 0.18f * Mathf.Sin(aimPulsePhase * 15f)) : 0.62f;

            Vector3 crownBase = victimWorld + Vector3.up * 2.15f;
            Vector3 toCam = KiraWorldVfx.ResolveCameraPullDir(crownBase);
            Vector3 crownCenter = crownBase + toCam * 0.54f;
            float skullSize = 0.86f * (0.92f + 0.12f * readyPulse);
            Color skullCol = remaining == 1
                ? new Color(1.24f, 0.74f, 0.58f, 0.99f)
                : new Color(1.16f, 1.10f, 0.98f, 0.99f);
            Color crownInner = remaining == 1 ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold;
            Color crownOuter = remaining == 1 ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrMagenta;
            KiraWorldVfx.DrawGlowingBombMark(
                crownCenter,
                camRot,
                skullSize,
                skullCol,
                crownInner,
                crownOuter,
                pulse: readyNow ? (0.5f + 0.5f * Mathf.Sin(aimPulsePhase * 15f)) : 0.25f,
                phase: aimPulsePhase * 1.4f,
                urgency: remaining == 1 ? 1f : 0.35f,
                auraScale: 1.62f,
                rimGlowStrength: readyNow ? 0.86f : 0.60f);

            float orbitRad = skullSize * 0.58f;
            for (int i = 0; i < remaining; i++)
            {
                float ang = aimPulsePhase * 3.2f + i * (Mathf.PI * 2f / remaining);
                Vector3 pipPos = crownCenter + (camRight * Mathf.Cos(ang) + camUp * Mathf.Sin(ang)) * orbitRad + toCam * 0.04f;
                Color pipCol = remaining == 1 ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold;
                pipCol.a = readyNow ? 0.98f : 0.68f;
                KiraWorldVfx.DrawGlint(pipPos, (readyNow ? 0.40f : 0.30f) * readyPulse, pipCol, roll: ang * Mathf.Rad2Deg, cover: 0.60f, contrast: KiraWorldVfx.InkPlum);
            }

            // 2. Pulsing ready-to-click golden glint on Killer Queen's right thumb so the player sees D is live!
            if (allyViewer && readyNow)
            {
                Vector3 thumbPos = ResolveKillerQueenThumbPos(owner, world, kira, heroEntry, faceVictimDir);
                Color readyCol = remaining == 1 ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold;
                readyCol.a = 0.90f * readyPulse;
                KiraWorldVfx.DrawGlint(thumbPos, 0.52f + 0.16f * readyPulse, readyCol, roll: aimPulsePhase * 85f, cover: 0.48f, contrast: KiraWorldVfx.InkPlum);
            }

            // 3. Live directional launch vector preview from victim's CURRENT position showing where next D blast will launch them!
            if (!allyViewer) return;

            var aim2D = kiraT.AimedLaunchDirection;
            Vector3 aimDir3D = new Vector3(aim2D.X, 0f, aim2D.Y);
            if (aimDir3D.sqrMagnitude < 1e-4f) aimDir3D = Vector3.forward;
            else aimDir3D.Normalize();

            int nextBlastNum = kiraT.BlastsDone + 1;
            float launchSimDist = kiraT.ResolveBlastLaunchDistance(nextBlastNum);
            float yawDeg = Mathf.Atan2(aimDir3D.x, aimDir3D.z) * Mathf.Rad2Deg;
            bool finalBlastNext = nextBlastNum >= kiraT.EffectiveMaxBlasts;

            var aimSim = new System.Numerics.Vector2(aimDir3D.x, aimDir3D.z);
            var landing = victim.Position + aimSim * launchSimDist;
            if (world.Nav != null && world.Nav.IsLoaded && !world.Nav.TraceDashSegment(victim.Position, landing, out var safe))
                landing = safe;
            Vector3 landingSimWorld = WorldScale.ToWorld(landing);
            Vector3 railStart = victimGround + Vector3.up * 0.055f;
            Vector3 railEnd = landingSimWorld + Vector3.up * 0.055f;

            Color railPrimary = finalBlastNext ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrGold;
            railPrimary.a = (readyNow ? 0.78f : 0.42f) * readyPulse;
            Color railSec = new Color(0.85f, 0.30f, 0.14f, railPrimary.a);
            KiraWorldVfx.DrawVectorRail(railStart, railEnd, width: finalBlastNext ? 0.50f : 0.40f, phase: aimPulsePhase * 0.9f, urgency: readyNow ? 0.85f : 0.25f, primary: railPrimary, secondary: railSec);

            Vector3 skullLand = landingSimWorld + Vector3.up * 0.068f;
            Color landGlow = finalBlastNext ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold;
            landGlow.a = readyNow ? 0.85f : 0.45f;
            KiraWorldVfx.DrawSkullSigil(
                skullLand,
                Quaternion.Euler(90f, yawDeg, 0f),
                finalBlastNext ? 1.04f : 0.90f,
                new Color(1.14f, finalBlastNext ? 0.72f : 1.06f, finalBlastNext ? 0.58f : 0.96f, (readyNow ? 0.94f : 0.58f) * readyPulse),
                landGlow);

            // Highlight first armed mine along this blast's flight path!
            if (KiraD.Of(kira) is KiraD kiraD)
            {
                float radius = kiraD.PinballCollisionRadius + victim.HullRadius;
                float reach = System.Numerics.Vector2.Distance(victim.Position, landing);
                float first = float.PositiveInfinity;
                int next = -1;
                var mines = kiraD.Mines;
                for (int i = 0; i < mines.Count; i++)
                {
                    var mine = mines[i];
                    if (mine.Kind == KiraMineKind.None || mine.IsLaunchedProjectile || mine.ArmRemaining > 0f) continue;
                    var offset = mine.Position - victim.Position;
                    float along = System.Numerics.Vector2.Dot(offset, aimSim);
                    float chordSq = radius * radius - (offset - aimSim * along).LengthSquared();
                    if (chordSq < 0f) continue;
                    float halfChord = Mathf.Sqrt(chordSq);
                    float entry = Mathf.Max(0f, along - halfChord);
                    if (along + halfChord < 0f || entry > reach || entry >= first) continue;
                    first = entry;
                    next = i;
                }

                if (next >= 0)
                {
                    Vector3 minePos = WorldScale.ToWorld(mines[next].Position) + Vector3.up * 0.45f;
                    KiraWorldVfx.DrawGlint(minePos, 0.88f * readyPulse, KiraWorldVfx.HdrBrightGold, roll: aimPulsePhase * 110f, cover: 0.55f, contrast: KiraWorldVfx.InkCrimson);
                }
            }
        }

        static Vector3 ResolveKillerQueenThumbPos(UnitViews owner, Simulation world, Unit kira, UnitViews.Entry heroEntry, Vector3 fallbackFwd)
        {
            if (owner != null && world != null && KiraStandController.Of(kira) is KiraStandController ctrl)
            {
                var stand = ctrl.GetActiveStand(world);
                if (stand != null && stand.IsAlive && (uint)stand.Id < (uint)owner.entries.Count)
                {
                    var se = owner.entries[stand.Id];
                    if (se?.Transform != null)
                        return KiraWorldVfx.ResolveRightHandPos(se, stand, KiraLoadoutView.ResolveFlatForward(stand, se.Transform));
                }
            }
            return KiraWorldVfx.ResolveRightHandPos(heroEntry, kira, fallbackFwd);
        }
    }
}
