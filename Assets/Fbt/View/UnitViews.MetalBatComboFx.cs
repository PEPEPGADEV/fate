using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Metal Bat G («Жестокий Натиск») — exact spell_channel 3-beat impact positions in local hero space:
        // Beat 0 (0.128 s): left-front smash; Beat 1 (0.384 s): right-front smash; Beat 2 (0.640 s): heavy center smash.
        static readonly Vector3[] MetalBatComboLocalImpactOffsets =
        {
            new Vector3(-0.38f, 0f, 1.35f),
            new Vector3( 0.19f, 0f, 1.22f),
            new Vector3(-0.08f, 0f, 1.40f),
        };

        static readonly Color MetalBatComboAoEDecalBase = new Color(0.95f, 0.14f, 0.18f, 0.56f);
        static readonly Color MetalBatComboAoEDecalPulse = new Color(1.00f, 0.36f, 0.28f, 0.88f);
        static readonly Color MetalBatComboSteelRingBase = new Color(0.94f, 0.96f, 1.00f, 0.72f);
        static readonly Color MetalBatComboSteelRingGlow = new Color(1.00f, 0.98f, 0.96f, 0.90f);

        sealed class MetalBatComboFxState
        {
            public float CamYawRad;
            public float CamStartElapsed;
            public bool HasCamYaw;
            public float CamPunch;
            public float WindupRumbleAccum;
            public float ImpactAge = -1f;
            public float ImpactDuration;
            public bool ImpactFinale;
            public bool ImpactTwoBeat;
            public float FlashPulseRemaining;
            public float FlashPulseDuration;
            public float FlashPulsePeak;
            public int LastBeatSlot = -1;

            public void Reset()
            {
                HasCamYaw = false;
                CamStartElapsed = 0f;
                CamPunch = 0f;
                WindupRumbleAccum = 0f;
                ImpactAge = -1f;
                ImpactDuration = 0f;
                ImpactFinale = false;
                ImpactTwoBeat = false;
                FlashPulseRemaining = 0f;
                FlashPulseDuration = 0f;
                FlashPulsePeak = 0f;
                LastBeatSlot = -1;
            }
        }

        static MetalBatComboFxState EnsureMetalBatComboFx(MetalBatLoadoutView lv) =>
            lv.ComboFx ??= new MetalBatComboFxState();

        static void MarkMetalBatComboFxSeen(MetalBatLoadoutView lv, bool resetActive)
        {
            if (lv == null) return;
            if (resetActive) lv.ComboFx?.Reset();
        }

        static void CleanupMetalBatComboFx(MetalBatLoadoutView lv) => lv?.ComboFx?.Reset();

        static bool IsMetalBatComboCameraParticipant(Unit caster, MetalBatCombo gc, Unit viewer)
        {
            if (caster == null || gc == null || viewer == null || !caster.IsAlive) return false;
            if (viewer.Id == caster.Id) return caster.Casting == gc || gc.Active;
            return gc.Active && gc.IsVictimCameraActive(viewer.Id);
        }

        // Exact 3-knot mapping from simulation SlamElapsed (modulo 3 * SlamInterval) onto spell_channel (0.800 s loop)
        // so all 3 alternating ground smashes (left 0.128 s, right 0.384 s, center 0.640 s) align frame-accurately!
        static float MapMetalBatSpellChannelTime(float slamElapsed, float slamInterval)
        {
            float step = Mathf.Max(0.05f, slamInterval);
            float cycle = step * 3f;
            float t = Mathf.Repeat(Mathf.Max(0f, slamElapsed), cycle);
            float t1 = step * 0.5f;  // 0.125 s -> 0.128 s (left-front slam)
            float t2 = step * 1.5f;  // 0.375 s -> 0.384 s (right-front slam)
            float t3 = step * 2.5f;  // 0.625 s -> 0.640 s (center-front slam)

            if (t <= t1) return Mathf.Lerp(0.000f, 0.128f, t / Mathf.Max(1e-4f, t1));
            if (t <= t2) return Mathf.Lerp(0.128f, 0.384f, (t - t1) / Mathf.Max(1e-4f, t2 - t1));
            if (t <= t3) return Mathf.Lerp(0.384f, 0.640f, (t - t2) / Mathf.Max(1e-4f, t3 - t2));
            return Mathf.Lerp(0.640f, 0.800f, (t - t3) / Mathf.Max(1e-4f, cycle - t3));
        }

        static Vector3 ResolveMetalBatComboImpactWorld(Entry e, Unit u, int beatSlot)
        {
            var rot = MetalBatFacingRot(e, u);
            var localOff = MetalBatComboLocalImpactOffsets[Mathf.Abs(beatSlot) % 3];
            var world = e.Transform.position + rot * localOff;
            world.y = WorldScale.GroundY(world.x, world.z);
            return world;
        }

        void TriggerMetalBatComboImpactFrame(MetalBatComboFxState st, bool isFinale, bool twoBeat)
        {
            if (st == null) return;
            st.ImpactAge = 0f;
            st.ImpactFinale = isFinale;
            st.ImpactTwoBeat = twoBeat;
            st.ImpactDuration = isFinale ? 0.155f : (twoBeat ? 0.078f : 0.064f);
        }

        void TriggerMetalBatComboFlash(MetalBatComboFxState st, float duration, float peak)
        {
            if (st == null) return;
            st.FlashPulseRemaining = Mathf.Max(st.FlashPulseRemaining, duration);
            st.FlashPulseDuration = Mathf.Max(0.01f, duration);
            st.FlashPulsePeak = Mathf.Max(st.FlashPulsePeak, peak);
        }

        void HandleMetalBatComboCue(Entry e, MetalBatLoadoutView lv, Unit u, MetalBatCombo gc, in SimEvent ev, bool own, bool hidden)
        {
            var st = EnsureMetalBatComboFx(lv);
            var viewer = boundClient != null && boundClient.OwnUnitId >= 0
                ? boundClient.World?.GetUnit(boundClient.OwnUnitId)
                : null;
            bool localParticipant = own || (viewer != null && IsMetalBatComboCameraParticipant(u, gc, viewer));

            // 1. Per-victim direct hit cue: ensures EVERY hit player gets brutal shake + camera punch + impact frame!
            if (MetalBatCombo.TryDecodeVictimHitCue(ev.SecondaryId, out int victimId, out int vSlamIdx, out bool vFinal))
            {
                if (viewer != null && viewer.Id == victimId && !own)
                {
                    st.CamPunch = vFinal ? 1.45f : 1.0f;
                    bool heavyBeat = vSlamIdx == 1 || (vSlamIdx > 0 && vSlamIdx % 6 == 0);
                    bool thirdBeat = vSlamIdx > 0 && vSlamIdx % 3 == 0;
                    if (vFinal)
                    {
                        FollowCamera.Shake(22.5f, 0.46f);
                        TriggerMetalBatComboImpactFrame(st, isFinale: true, twoBeat: true);
                    }
                    else if (heavyBeat)
                    {
                        FollowCamera.Shake(16.0f, 0.24f);
                        TriggerMetalBatComboImpactFrame(st, isFinale: false, twoBeat: vSlamIdx == 1);
                    }
                    else if (thirdBeat)
                    {
                        FollowCamera.Shake(15.0f, 0.22f);
                        TriggerMetalBatComboFlash(st, 0.065f, 0.36f);
                    }
                    else
                    {
                        FollowCamera.Shake(12.2f, 0.18f);
                    }
                }
                if (!hidden && ev.Position != default)
                {
                    var hitWorld = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.90f;
                    var rot = MetalBatFacingRot(e, u);
                    SpawnMetalBatMdx(AbilityVisual.MetalBatBarrageMdx, u, hitWorld, rot, vFinal ? 1.32f : 0.78f);
                }
                return;
            }

            // 2. Rampage opening burst right after the 1.0 s windup finishes.
            if (ev.SecondaryId == MetalBatCombo.CueRampageStart)
            {
                st.CamPunch = 0.85f;
                if (localParticipant) FollowCamera.Shake(11.0f, 0.22f);
                if (!hidden && e.Transform != null)
                {
                    var rot = MetalBatFacingRot(e, u);
                    var unitPos = e.Transform.position;
                    SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, unitPos + Vector3.up * 0.95f, rot, 1.35f);
                    SpawnTimedAoeRingFlash(u.Id, unitPos, gc.SlamRadius, 0.32f,
                        MetalBatBloodRingBase, MetalBatBloodRingGlow, endScale: 1.22f);
                }
                return;
            }

            // 3. Main ground slam beat (1..23 regular slams + 24th Final Cataclysm Smash).
            if (!MetalBatCombo.TryDecodeSlamCue(ev.SecondaryId, out int slamIdx, out bool hitEnemy, out bool isFinal))
                return;

            int beatSlot = isFinal ? 2 : ((Mathf.Max(1, slamIdx) - 1) % 3);
            bool isThirdBeat = isFinal || (slamIdx > 0 && slamIdx % 3 == 0);
            bool isImpactBeat = isFinal || slamIdx == 1 || (slamIdx > 0 && slamIdx % 6 == 0);
            st.LastBeatSlot = beatSlot;
            st.CamPunch = isFinal ? 1.55f : (isThirdBeat ? 1.15f : 0.82f);

            // Caster (and already-caught participants) camera shake + manga impact frames!
            if (own)
            {
                if (isFinal)
                {
                    FollowCamera.Shake(22.0f, 0.45f);
                    TriggerMetalBatComboImpactFrame(st, isFinale: true, twoBeat: true);
                }
                else if (isImpactBeat)
                {
                    FollowCamera.Shake(hitEnemy ? 16.0f : 14.5f, 0.22f);
                    TriggerMetalBatComboImpactFrame(st, isFinale: false, twoBeat: slamIdx == 1);
                }
                else if (isThirdBeat)
                {
                    FollowCamera.Shake(hitEnemy ? 15.0f : 13.5f, 0.20f);
                    TriggerMetalBatComboFlash(st, 0.065f, 0.34f);
                }
                else
                {
                    FollowCamera.Shake(hitEnemy ? 11.8f : 9.8f, 0.16f);
                }
            }

            if (hidden || e.Transform == null) return;

            var facingRot = MetalBatFacingRot(e, u);
            var heroPos = e.Transform.position;
            var impactPos = ResolveMetalBatComboImpactWorld(e, u, beatSlot);

            if (isFinal)
            {
                // Apocalyptic 24th Cataclysm Smash!
                SpawnMetalBatMdx(AbilityVisual.MetalBatTCataclysmMdx, u, impactPos + Vector3.up * 0.04f, facingRot, 1.38f);
                SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, impactPos + Vector3.up * 0.72f, facingRot, 1.52f);
                SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, impactPos + Vector3.up * 0.88f, facingRot, 1.62f);
                mapPropViews.SpawnEarthEruption(impactPos, radiusMeters: 3.8f, count: 36, power: 1.52f, crimsonCore: true);
                SpawnTimedAoeRingFlash(u.Id, heroPos, gc.SlamRadius * 0.65f, 0.24f,
                    MetalBatComboSteelRingBase, MetalBatComboSteelRingGlow, endScale: 1.48f);
                SpawnTimedAoeRingFlash(u.Id, heroPos, gc.SlamRadius, 0.44f,
                    MetalBatBloodRingBase, MetalBatBloodRingGlow, endScale: 1.36f);
                return;
            }

            // Regular & heavy 3rd-beat concrete-shattering bat smashes!
            SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, impactPos + Vector3.up * 0.36f, facingRot, isThirdBeat ? 1.18f : 0.88f);
            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, impactPos + Vector3.up * 0.42f, facingRot, isThirdBeat ? 1.14f : 0.78f);

            if (isThirdBeat || slamIdx == 1)
            {
                SpawnMetalBatMdx(AbilityVisual.MetalBatGroundShatterMdx, u, impactPos + Vector3.up * 0.04f, facingRot,
                    slamIdx == 1 ? 1.08f : 0.94f);
                mapPropViews.SpawnEarthEruption(impactPos, radiusMeters: 2.7f, count: 14, power: 1.24f, crimsonCore: true);
                SpawnTimedAoeRingFlash(u.Id, heroPos, gc.SlamRadius, 0.26f,
                    MetalBatBloodRingBase, MetalBatBloodRingGlow, endScale: 1.18f);
                SpawnTimedAoeRingFlash(u.Id, impactPos, 175f, 0.20f,
                    MetalBatComboSteelRingBase, MetalBatComboSteelRingGlow, endScale: 1.32f);
            }
            else
            {
                mapPropViews.SpawnEarthEruption(impactPos, radiusMeters: 2.1f, count: 7, power: 0.96f, crimsonCore: true);
                bool crimsonWave = (slamIdx & 1) == 0;
                SpawnTimedAoeRingFlash(u.Id, heroPos, gc.SlamRadius, 0.20f,
                    crimsonWave ? MetalBatCrimsonRingBase : MetalBatComboSteelRingBase,
                    crimsonWave ? MetalBatCrimsonRingGlow : MetalBatComboSteelRingGlow,
                    endScale: 1.10f);
            }
        }

        bool StepMetalBatComboView(
            Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            MetalBatLoadoutView lv,
            MetalBatCombo gc,
            bool localOwned,
            bool aliveVisible,
            Unit viewer,
            ref bool emitAfterimage,
            ref bool darkAfterimage)
        {
            var st = EnsureMetalBatComboFx(lv);
            if (gc == null || !unit.IsAlive)
            {
                st.Reset();
                return false;
            }

            bool casting = unit.Casting == gc;
            bool active = gc.Active;
            if (!casting && !active)
            {
                st.Reset();
                return false;
            }

            float dt = wasWorldPaused ? 0f : frameDt * ResolveUnitClock(entryIndex);
            if (dt > 0f)
            {
                st.CamPunch *= Mathf.Exp(-14f * dt);
                if (st.ImpactAge >= 0f)
                {
                    st.ImpactAge += Time.unscaledDeltaTime;
                    if (st.ImpactAge >= st.ImpactDuration) st.ImpactAge = -1f;
                }
                if (st.FlashPulseRemaining > 0f)
                    st.FlashPulseRemaining = Mathf.Max(0f, st.FlashPulseRemaining - Time.unscaledDeltaTime);
            }

            bool isParticipant = IsMetalBatComboCameraParticipant(unit, gc, viewer);
            var podiumWorld = boundClient?.World ?? drawnWorld;
            bool suppressComboCam = net != null && (net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch
                || (podiumWorld != null && podiumWorld.Rounds.Enabled && podiumWorld.Rounds.MatchEnded)
                || (net.CanPreview && net.PreviewPodium));

            if (casting)
            {
                float cf = Mathf.Clamp01(gc.CastFraction(unit));
                // Tense trembling raised-bat stance throughout the 1.0 s buildup.
                SampleMetalBatClipAt(e, "stand_channel", Mathf.Repeat(cf * 1.15f, 0.80f));
                emitAfterimage = cf >= 0.45f;
                darkAfterimage = true;

                // Escalating ground rumble & imploding AoE warning rings during the 1.0 s windup!
                if (!wasWorldPaused && localOwned)
                {
                    st.WindupRumbleAccum += dt;
                    if (st.WindupRumbleAccum >= 0.08f)
                    {
                        st.WindupRumbleAccum = 0f;
                        FollowCamera.Shake(Mathf.Lerp(2.2f, 6.2f, cf * cf), 0.10f);
                    }
                }
                if (aliveVisible)
                {
                    var groundCenter = e.Transform.position;
                    groundCenter.y = WorldScale.GroundY(groundCenter.x, groundCenter.z);
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = groundCenter,
                        Diameter = SimRadiusToDecalDiameter(gc.SlamRadius),
                        Height = DefaultGroundIndicatorHeight,
                        YawDeg = 0f,
                        Texture = GetMetalBatSlowRing360Texture(),
                        Tint = new Color(MetalBatComboAoEDecalBase.r, MetalBatComboAoEDecalBase.g,
                            MetalBatComboAoEDecalBase.b, Mathf.Lerp(0.30f, 0.82f, cf)),
                        Additive = true,
                    });
                    float implodeR = Mathf.Lerp(gc.SlamRadius * 0.96f, 52f, cf * cf);
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = groundCenter,
                        Diameter = SimRadiusToDecalDiameter(implodeR),
                        Height = DefaultGroundIndicatorHeight,
                        YawDeg = 0f,
                        Texture = GetMetalBatSlowRing360Texture(),
                        Tint = new Color(1.00f, 0.88f, 0.90f, Mathf.Lerp(0.22f, 0.78f, cf)),
                        Additive = true,
                    });
                }

                if (isParticipant && !suppressComboCam)
                {
                    QueueMetalBatComboCamera(e, st, unit, gc, drawnWorld, viewer, isWindup: true);
                    QueueMetalBatRageScreenFx(e, st, gc, isWindup: true, windupFrac: cf);
                }
                return true;
            }

            // Active Stage: Slamming (6.0 s spell_channel) or FinisherHold (0.42 s buried-crater pose)!
            st.WindupRumbleAccum = 0f;
            if (gc.Stage == MetalBatComboStage.Slamming)
            {
                float clipTime = MapMetalBatSpellChannelTime(gc.SlamElapsed, gc.SlamInterval);
                SampleMetalBatClipAt(e, "spell_channel", clipTime);
                emitAfterimage = true;
                darkAfterimage = (gc.SlamsDone % 3 == 0);

                if (aliveVisible)
                {
                    var groundCenter = e.Transform.position;
                    groundCenter.y = WorldScale.GroundY(groundCenter.x, groundCenter.z);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(gc.SlamElapsed * (Mathf.PI * 2f / Mathf.Max(0.08f, gc.SlamInterval)));
                    var ringCol = Color.Lerp(MetalBatComboAoEDecalBase, MetalBatComboAoEDecalPulse, pulse * 0.65f + st.CamPunch * 0.35f);
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = groundCenter,
                        Diameter = SimRadiusToDecalDiameter(gc.SlamRadius),
                        Height = DefaultGroundIndicatorHeight,
                        YawDeg = 0f,
                        Texture = GetMetalBatSlowRing360Texture(),
                        Tint = ringCol,
                        Additive = true,
                    });
                }
            }
            else if (gc.Stage == MetalBatComboStage.FinisherHold)
            {
                float p = gc.StageProgress;
                float holdTime = p < 0.18f
                    ? Mathf.Lerp(0.150f, 0.215f, p / 0.18f)
                    : Mathf.Lerp(0.215f, 0.410f, (p - 0.18f) / 0.82f);
                SampleMetalBatClipAt(e, "attack_slam", holdTime);
            }

            if (isParticipant && !suppressComboCam)
            {
                QueueMetalBatComboCamera(e, st, unit, gc, drawnWorld, viewer, isWindup: false);
                QueueMetalBatRageScreenFx(e, st, gc, isWindup: false, windupFrac: 1f);
            }
            else
            {
                st.HasCamYaw = false;
            }
            return true;
        }

        void QueueMetalBatComboCamera(
            Entry casterEntry,
            MetalBatComboFxState st,
            Unit caster,
            MetalBatCombo gc,
            Simulation drawnWorld,
            Unit viewer,
            bool isWindup)
        {
            if (casterEntry?.Transform == null || st == null) return;
            var casterPos = casterEntry.Transform.position;
            var fwd = new Vector3(caster.Facing.X, 0f, caster.Facing.Y);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : casterEntry.Transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 1e-4f) fwd.Normalize();
            else fwd = Vector3.forward;

            // Lock initial azimuth once per cast (or victim entry) from a heroic front-3/4 angle biased toward the open street side.
            if (!st.HasCamYaw)
            {
                st.HasCamYaw = true;
                st.CamStartElapsed = isWindup ? 0f : gc.SlamElapsed;
                float baseFwdYaw = Mathf.Atan2(fwd.x, fwd.z);
                var cam = Camera.main;
                Vector3 toCam = cam != null ? (cam.transform.position - casterPos) : -Vector3.forward;
                toCam.y = 0f;
                float curYaw = toCam.sqrMagnitude > 1e-4f ? Mathf.Atan2(toCam.x, toCam.z) : baseFwdYaw + 0.65f;

                // Prefer front-3/4 (±42° from facing) on whichever side is closer to the viewer's current camera & clearest of walls!
                float candRight = baseFwdYaw + 42f * Mathf.Deg2Rad;
                float candLeft = baseFwdYaw - 42f * Mathf.Deg2Rad;
                float dR = Mathf.Abs(Mathf.DeltaAngle(curYaw * Mathf.Rad2Deg, candRight * Mathf.Rad2Deg));
                float dL = Mathf.Abs(Mathf.DeltaAngle(curYaw * Mathf.Rad2Deg, candLeft * Mathf.Rad2Deg));
                float preferred = dR <= dL ? candRight : candLeft;
                float alternate = dR <= dL ? candLeft : candRight;

                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
                {
                    var pDir = new Vector3(Mathf.Sin(preferred), 0f, Mathf.Cos(preferred));
                    var aDir = new Vector3(Mathf.Sin(alternate), 0f, Mathf.Cos(alternate));
                    float pClear = MeasureSideCameraNavClearance(drawnWorld.Nav, caster.Position, pDir, 950f);
                    float aClear = MeasureSideCameraNavClearance(drawnWorld.Nav, caster.Position, aDir, 950f);
                    st.CamYawRad = (aClear > pClear + 180f && pClear < 620f) ? alternate : preferred;
                }
                else
                {
                    st.CamYawRad = preferred;
                }
            }

            // Blend anchor between Metal Bat and nearest caught victim (prioritizing local victim if viewer was hit!).
            Vector3 anchor = casterPos;
            if (!isWindup && gc.HitVictims.Count > 0)
            {
                Vector3 bestVictimPos = casterPos;
                bool foundVictim = false;
                if (viewer != null && viewer.Id != caster.Id && gc.IsVictimCameraActive(viewer.Id)
                    && (uint)viewer.Id < (uint)entries.Count && entries[viewer.Id]?.Transform != null)
                {
                    bestVictimPos = entries[viewer.Id].Transform.position;
                    foundVictim = true;
                }
                else
                {
                    float bestSq = float.MaxValue;
                    for (int i = 0; i < gc.HitVictims.Count; i++)
                    {
                        int vid = gc.HitVictims[i].UnitId;
                        if ((uint)vid >= (uint)entries.Count || entries[vid]?.Transform == null) continue;
                        var vp = entries[vid].Transform.position;
                        float sq = (vp - casterPos).sqrMagnitude;
                        if (sq < bestSq) { bestSq = sq; bestVictimPos = vp; foundVictim = true; }
                    }
                }
                if (foundVictim)
                    anchor = Vector3.Lerp(casterPos, bestVictimPos, viewer != null && viewer.Id != caster.Id ? 0.32f : 0.24f);
            }

            float yawRad;
            float dist;
            float height;
            float lookHeight;
            float smoothRate;
            float orbitElapsed = Mathf.Max(0f, gc.SlamElapsed - st.CamStartElapsed);

            if (isWindup)
            {
                float cf = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(gc.CastFraction(caster)));
                yawRad = st.CamYawRad + Mathf.Lerp(-0.08f, 0.10f, cf);
                dist = Mathf.Lerp(9.2f, 6.2f, cf);
                height = Mathf.Lerp(4.6f, 2.35f, cf);
                lookHeight = Mathf.Lerp(1.05f, 1.24f, cf);
                smoothRate = 7.5f;
            }
            else if (gc.Stage == MetalBatComboStage.FinisherHold)
            {
                float fp = gc.StageProgress;
                yawRad = st.CamYawRad + orbitElapsed * 0.24f + fp * 0.14f;
                dist = Mathf.Lerp(5.8f, 6.9f, fp);
                height = Mathf.Lerp(1.85f, 2.30f, fp);
                lookHeight = 1.24f;
                smoothRate = 16f;
            }
            else
            {
                float p = gc.StageProgress;
                // Slow sweeping heroic crane orbit (~14 deg/s) with per-slam kinetic recoil dip & zoom punch!
                yawRad = st.CamYawRad + orbitElapsed * 0.24f;
                dist = Mathf.Lerp(8.3f, 6.7f, p * p) - st.CamPunch * 0.44f;
                height = Mathf.Lerp(3.55f, 2.65f, p) - st.CamPunch * 0.24f;
                lookHeight = 1.16f - st.CamPunch * 0.16f;
                smoothRate = 11.5f;
            }

            var camDir = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            float maxClearMeters = dist;
            if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
            {
                float navClear = MeasureSideCameraNavClearance(drawnWorld.Nav, WorldScale.ToSim(anchor), camDir, dist / WorldScale.MetersPerUnit)
                    * WorldScale.MetersPerUnit;
                maxClearMeters = Mathf.Clamp(navClear - 0.55f, 3.8f, dist);
            }

            Vector3 desiredXZ = anchor + camDir * maxClearMeters;
            float baseY = Mathf.Max(anchor.y, WorldScale.GroundY(desiredXZ.x, desiredXZ.z));
            var camPos = new Vector3(desiredXZ.x, baseY + Mathf.Max(1.45f, height), desiredXZ.z);
            var lookTarget = new Vector3(anchor.x, anchor.y + lookHeight, anchor.z);

            QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
                SnapOnEnter = !isWindup,
                SnapImmediate = false,
            });
        }

        void QueueMetalBatRageScreenFx(Entry casterEntry, MetalBatComboFxState st, MetalBatCombo gc, bool isWindup, float windupFrac)
        {
            if (st == null || gc == null) return;

            float impactIntensity = 0f;
            float impactInvert = 0f;
            float inkExpAge = -1f;
            float flash = 0f;

            // Crisp One-Punch Man 2-beat / 3-beat Manga Impact Frames on opening smash, 6th/12th/18th beats, and 24th Finale!
            if (st.ImpactAge >= 0f && st.ImpactDuration > 1e-4f)
            {
                float t = st.ImpactAge / st.ImpactDuration;
                if (st.ImpactFinale)
                {
                    if (t < 0.36f)
                    {
                        impactIntensity = 1.0f;
                        impactInvert = 1.0f;
                        inkExpAge = st.ImpactAge * 2.5f;
                        flash = t < 0.08f ? 0.35f : 0f;
                    }
                    else if (t < 0.74f)
                    {
                        impactIntensity = 1.0f;
                        impactInvert = 0.0f;
                        inkExpAge = (st.ImpactAge - st.ImpactDuration * 0.36f) * 3.2f;
                        flash = t < 0.44f ? 0.45f : 0f;
                    }
                    else
                    {
                        float fade = 1f - (t - 0.74f) / 0.26f;
                        impactIntensity = fade * 0.45f;
                        impactInvert = 0f;
                        flash = fade * 0.85f;
                    }
                }
                else if (st.ImpactTwoBeat)
                {
                    if (t < 0.48f)
                    {
                        impactIntensity = 1.0f;
                        impactInvert = 1.0f;
                        inkExpAge = st.ImpactAge * 3.0f;
                    }
                    else
                    {
                        impactIntensity = 1.0f;
                        impactInvert = 0.0f;
                        inkExpAge = (st.ImpactAge - st.ImpactDuration * 0.48f) * 3.5f;
                        flash = t > 0.80f ? (1f - (t - 0.80f) / 0.20f) * 0.42f : 0f;
                    }
                }
                else
                {
                    impactIntensity = t < 0.78f ? 1.0f : (1f - (t - 0.78f) / 0.22f);
                    impactInvert = t < 0.46f ? 1.0f : 0.0f;
                    inkExpAge = st.ImpactAge * 3.2f;
                    flash = t > 0.72f ? (1f - (t - 0.72f) / 0.28f) * 0.35f : 0f;
                }
            }

            if (st.FlashPulseRemaining > 0f && st.FlashPulseDuration > 1e-4f)
            {
                float fp = Mathf.Clamp01(st.FlashPulseRemaining / st.FlashPulseDuration);
                flash = Mathf.Max(flash, fp * st.FlashPulsePeak);
            }

            float ramp = isWindup ? windupFrac * 0.65f : Mathf.Lerp(0.45f, 1.0f, gc.StageProgress);
            float crimsonTint = isWindup
                ? Mathf.Lerp(0.10f, 0.32f, windupFrac)
                : (gc.Stage == MetalBatComboStage.FinisherHold ? 0.56f : Mathf.Lerp(0.18f, 0.42f, gc.StageProgress) + st.CamPunch * 0.14f);
            float vignette = isWindup ? Mathf.Lerp(0.40f, 0.68f, windupFrac) : Mathf.Lerp(0.56f, 0.80f, ramp);
            float bgDark = isWindup ? Mathf.Lerp(0.04f, 0.16f, windupFrac) : Mathf.Lerp(0.08f, 0.26f, ramp) + st.CamPunch * 0.08f;
            float embers = isWindup ? Mathf.Lerp(0.18f, 0.55f, windupFrac) : Mathf.Lerp(0.45f, 0.95f, ramp);

            QueueMangaImpactScreenFx(
                casterEntry,
                gc.HitVictims,
                impactIntensity,
                impactInvert,
                crimsonTint,
                vignette,
                flash,
                bgDark,
                embers,
                inkExpAge,
                isWindup ? windupFrac : gc.SlamElapsed);
        }
    }
}
