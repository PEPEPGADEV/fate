using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenTViewState
        {
            public LiShuwenSlowWalkRig Rig;
            public float ChargeElapsed;
            public float CrimsonElapsed;
            public float CoatCalmWeight;
            public float ShadowStrideWeight;
            public float ShadowWalkCycle;
            public bool ChargeHoldingFist;
            public VfxPlayer.Effect CrimsonChargeFx;
            public VfxPlayer.Effect CrimsonArcsFx;

            public void Reset()
            {
                ChargeElapsed = 0f;
                CrimsonElapsed = 0f;
                CoatCalmWeight = 0f;
                ShadowStrideWeight = 0f;
                ShadowWalkCycle = 0f;
                ChargeHoldingFist = false;
                StopCrimsonFx();
            }

            public void StopCrimsonFx()
            {
                DestroyFx(ref CrimsonChargeFx);
                DestroyFx(ref CrimsonArcsFx);
                CrimsonElapsed = 0f;
            }

            static void DestroyFx(ref VfxPlayer.Effect fx)
            {
                if (fx != null)
                {
                    if (fx.IsAlive) fx.Destroy();
                    fx = null;
                }
            }
        }

        // Verified directly on li_shuwen.fbx cqq clip (3.667s):
        //   0.90s        = calm upright chest-contact fist hold while crimson energy gathers into knuckles
        //   0.90..1.05s  = sharp +6 cm one-inch punch jab (Frame 1161 = 1.03s) right as charge finishes (CuePunchJab)
        //   1.05..2.32s  = exact 0.60s post-jab delay: arm lowers, head bows down, coat settles to 0 deg at 2.32s
        //   2.32..3.30s  = looking down + coat flares open (0 -> 27.6 deg at 2.48s) right on Burst tick 0..3
        const float LiShuwenTCqqHoldTime = 0.90f;
        const float LiShuwenTCqqBurstStart = 2.32f;
        const float LiShuwenTCqqChargeCrossFade = 0.112f;
        const float LiShuwenTCqqBurstRate = 2.0625f;
        const float LiShuwenTCqqRecoveryRate = 1.4375f;
        const float LiShuwenTCrimsonArcStartScale = 0.56f;
        const float LiShuwenTCrimsonArcEndScale = 0.04f;
        const float LiShuwenTCrimsonArcShrinkDuration = 0.384f;
        const float LiShuwenTBurstOriginForward = 0.94f;

        static readonly Color LiShuwenTCrimsonArcTint = new Color(1.00f, 0.14f, 0.12f, 1.0f);
        static readonly Color LiShuwenTJabCrimsonTint = new Color(1.00f, 0.08f, 0.12f, 1.0f);
        static readonly Color LiShuwenTBlastCrimsonTint = new Color(1.00f, 0.08f, 0.10f, 1.0f);

        static void ResolveLiShuwenSlowWalkRig(Entry e, LiShuwenTViewState ts)
        {
            if (ts == null || ts.Rig?.Searched == true || e?.Transform == null) return;
            ts.Rig = LiShuwenSlowWalkPose.BuildRig(e.Transform);
        }

        bool ShowLiShuwenT(Entry e, int entryIndex, LiShuwenLoadoutView lv, Unit unit, LiShuwenT t, bool hidden, float unitSpeed)
        {
            var ts = lv.TState;
            bool visible = unit.IsAlive && !hidden && !e.MeshHidden && e.Transform != null;
            bool inPunch = visible && (t.Stage == LiShuwenTStage.Charge || t.Stage == LiShuwenTStage.Burst);

            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;

            if (!inPunch || t.Stage != LiShuwenTStage.Charge)
                ts.StopCrimsonFx();

            if (inPunch)
            {
                ts.ShadowStrideWeight = 0f;
                if (e.Transform != null && t.StrikeDir.LengthSquared() > 1e-6f)
                    e.Transform.rotation = WorldScale.ToRotation(t.StrikeDir, e.Transform.rotation);

                if (t.Stage == LiShuwenTStage.Charge)
                {
                    ts.ChargeElapsed += dt;
                    // Dynamically spiral & shrink crimson arcs directly into Li Shuwen's fist over the charge.
                    if (ts.CrimsonArcsFx != null && ts.CrimsonArcsFx.IsAlive)
                    {
                        ts.CrimsonElapsed += dt;
                        float p = Mathf.Clamp01(ts.CrimsonElapsed / LiShuwenTCrimsonArcShrinkDuration);
                        float ease = p * p;
                        ts.CrimsonArcsFx.Scale = Mathf.Lerp(LiShuwenTCrimsonArcStartScale, LiShuwenTCrimsonArcEndScale, ease);
                        ResolveLiShuwenSlowWalkRig(e, ts);
                        var hand = ts.Rig?.RHand;
                        if (hand != null)
                        {
                            var fwd = t.StrikeDir.LengthSquared() > 1e-6f
                                ? new Vector3(t.StrikeDir.X, 0f, t.StrikeDir.Y).normalized
                                : e.Transform.forward;
                            ts.CrimsonArcsFx.SetControlPoint(0, hand.position + fwd * 0.04f, Quaternion.LookRotation(fwd));
                        }
                        if (p >= 1f)
                        {
                            ts.CrimsonArcsFx.Destroy();
                            ts.CrimsonArcsFx = null;
                        }
                    }
                }

                if (e.Animation != null && e.Animation["cqq"] is AnimationState cqqSt)
                {
                    if (e.Clip != "cqq" || !e.Animation.IsPlaying("cqq"))
                    {
                        cqqSt.time = t.Stage == LiShuwenTStage.Burst ? LiShuwenTCqqBurstStart : LiShuwenTCqqHoldTime;
                        cqqSt.speed = (t.Stage == LiShuwenTStage.Burst ? LiShuwenTCqqBurstRate : 0f) * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(cqqSt.clip, cqqSt.time);
                        if (t.Stage == LiShuwenTStage.Charge)
                            e.Animation.CrossFade("cqq", ViewClock.ScaledCrossFade(LiShuwenTCqqChargeCrossFade, unit.TimeScale), PlayMode.StopAll);
                        else
                        {
                            e.Animation.Play("cqq");
                            e.Animation.Sample();
                        }
                        e.Clip = "cqq";
                    }

                    if (t.Stage == LiShuwenTStage.Charge)
                    {
                        // Phase 1 (before jab): hold extended fist motionless at 0.90s while charging crimson qi.
                        // Phase 2 (after jab, exact PostJabDelay = 0.60s): play 0.90 -> 2.32s while keeping coat/hair
                        // composed (damping cqq's baked 1.08s recoil blast) so dramatic billowing starts ONLY on Burst.
                        if (!t.JabEmitted)
                        {
                            cqqSt.time = LiShuwenTCqqHoldTime;
                            cqqSt.speed = 0f;
                            ts.ChargeHoldingFist = true;
                            ts.CoatCalmWeight = 1f;
                            e.ActionBaseRate = 0f;
                        }
                        else
                        {
                            float jabToBurstDur = Mathf.Max(0.10f, t.PostJabDelay);
                            float postJabRate = (LiShuwenTCqqBurstStart - LiShuwenTCqqHoldTime) / jabToBurstDur;
                            if (ts.ChargeHoldingFist)
                            {
                                cqqSt.time = LiShuwenTCqqHoldTime;
                                ts.ChargeHoldingFist = false;
                            }
                            ts.CoatCalmWeight = 0.86f;
                            if (cqqSt.time >= LiShuwenTCqqBurstStart)
                            {
                                cqqSt.time = LiShuwenTCqqBurstStart;
                                cqqSt.speed = 0f;
                                e.ActionBaseRate = 0f;
                            }
                            else
                            {
                                cqqSt.speed = postJabRate * unit.TimeScale;
                                e.ActionBaseRate = postJabRate;
                            }
                        }
                    }
                    else
                    {
                        // Burst: play looking-down + billowing-coat segment (2.32s -> 3.30s, matching LiShuwenF)
                        // and rapidly release the coat-calm hold so billowing kicks in right on detonation.
                        if (ts.ChargeHoldingFist || cqqSt.time < LiShuwenTCqqBurstStart - 0.05f)
                        {
                            cqqSt.time = LiShuwenTCqqBurstStart;
                            ts.ChargeHoldingFist = false;
                        }
                        ts.CoatCalmWeight = dt > 0f
                            ? Mathf.MoveTowards(ts.CoatCalmWeight, 0f, dt / 0.08f)
                            : 0f;
                        bool inRecovery = t.BurstTicksDone >= t.BurstTicks;
                        float rate = inRecovery ? LiShuwenTCqqRecoveryRate : LiShuwenTCqqBurstRate;
                        cqqSt.speed = rate * unit.TimeScale;
                        e.ActionBaseRate = rate;
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                    }
                }
                return true;
            }

            ts.ChargeHoldingFist = false;
            ts.ChargeElapsed = 0f;
            ts.CoatCalmWeight = 0f;

            bool shadowWalking = visible && LiShuwenD.Of(unit)?.IsShadowWalking == true
                && unit.Dash == null && unit.Casting == null && unit.Knockback == null;
            if (shadowWalking)
            {
                float targetStride = Mathf.Clamp01((unitSpeed - 0.14f) / 1.45f);
                ts.ShadowStrideWeight = dt > 0f
                    ? Mathf.MoveTowards(ts.ShadowStrideWeight, targetStride, dt / 0.15f)
                    : targetStride;
                if (e.Animation != null && e.Animation["walk"] is AnimationState wSt && wSt.clip != null)
                {
                    float walkLen = wSt.clip.length;
                    if (walkLen > 1e-4f)
                        ts.ShadowWalkCycle = Mathf.Repeat(ts.ShadowWalkCycle + (unitSpeed / 1.75f) * walkLen * dt, walkLen);
                }
                Play(e, "stand", unit.TimeScale, unit.TimeScale);
                return true;
            }
            if (ts.ShadowStrideWeight > 0f)
                ts.ShadowStrideWeight = dt > 0f ? Mathf.MoveTowards(ts.ShadowStrideWeight, 0f, dt / 0.12f) : 0f;
            return false;
        }

        void HandleLiShuwenTCue(Entry e, LiShuwenLoadoutView lv, Unit unit, LiShuwenT t, in SimEvent ev, bool own, bool hidden)
        {
            short cue = (short)ev.SecondaryId;
            if (cue >= LiShuwenT.CueLockedVictimHitBase)
            {
                int rel = cue - LiShuwenT.CueLockedVictimHitBase;
                int tickIndex = rel >> 6;
                int victimId = rel & 63;
                Entry victim = (uint)victimId < (uint)entries.Count ? entries[victimId] : null;
                if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                {
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, victimId, victim, 1.20f);
                    if (hidden)
                    {
                        bool isFinal = tickIndex + 1 >= t.BurstTicks;
                        string sfx = isFinal
                            ? LiShuwenEHitSound
                            : (tickIndex == 0 ? "LiShuwen/K-UW-FHit2" : (tickIndex == 1 ? "LiShuwen/K-UW-FHit3" : LiShuwenFHitSound));
                        PlayPositionalSound(sfx, victim.Transform.position, unit.TimeScale, unit.Id);
                        if (victimId == boundUnitId)
                            FollowCamera.Shake(isFinal ? 9.0f : 4.2f, isFinal ? 0.22f : 0.10f);
                    }
                }
                return;
            }
            if (cue >= LiShuwenT.CueVictimHitBase)
            {
                int rel = cue - LiShuwenT.CueVictimHitBase;
                int victimId = rel & 63;
                Entry victim = (uint)victimId < (uint)entries.Count ? entries[victimId] : null;
                if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                {
                    var hitRot = t.StrikeDir.LengthSquared() > 1e-6f
                        ? Quaternion.LookRotation(new Vector3(t.StrikeDir.X, 0f, t.StrikeDir.Y).normalized)
                        : victim.Transform.rotation;
                    SpawnTimed(AbilityVisual.LiShuwenTJabFlashEffect, unit, -1, null, 0.42f, HitPos(victim), hitRot);
                }
                return;
            }

            if (hidden || e.Transform == null) return;

            var dir = ev.Position.LengthSquared() > 1e-6f && cue >= LiShuwenT.CueBurstTickBase
                ? new Vector3(ev.Position.X, 0f, ev.Position.Y).normalized
                : (t.StrikeDir.LengthSquared() > 1e-6f
                    ? new Vector3(t.StrikeDir.X, 0f, t.StrikeDir.Y).normalized
                    : e.Transform.forward);
            var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : e.Transform.rotation;

            if (cue == LiShuwenT.CueChargeStart)
            {
                lv.TState.ChargeElapsed = 0f;
                lv.TState.ChargeHoldingFist = true;
                lv.TState.StopCrimsonFx();
                if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                {
                    st.time = LiShuwenTCqqHoldTime;
                    st.speed = 0f;
                    e.Bodygroups?.ApplyAt(st.clip, LiShuwenTCqqHoldTime);
                    e.Animation.CrossFade("cqq", ViewClock.ScaledCrossFade(LiShuwenTCqqChargeCrossFade, unit.TimeScale), PlayMode.StopAll);
                    e.Clip = "cqq";
                    e.ActionBaseRate = 0f;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                }
                PlaySound(e, LiShuwenTVoiceSound);
                return;
            }

            if (cue == LiShuwenT.CueCrimsonFlash)
            {
                lv.TState.StopCrimsonFx();
                ResolveLiShuwenSlowWalkRig(e, lv.TState);
                var hand = lv.TState.Rig?.RHand;
                var fistPos = hand != null
                    ? hand.position + dir * 0.04f
                    : e.Transform.position + Vector3.up * 1.40f + dir * 0.52f;

                var charge = SpawnTimed(AbilityVisual.LiShuwenTCrimsonChargeEffect, unit, unit.Id, hand, 0.464f, fistPos, rot, positionOnly: true);
                if (charge != null)
                    lv.TState.CrimsonChargeFx = charge;

                var arcs = SpawnTimed(AbilityVisual.LiShuwenTCrimsonArcsEffect, unit, unit.Id, hand, LiShuwenTCrimsonArcShrinkDuration + 0.06f, fistPos, rot, positionOnly: true);
                if (arcs != null)
                {
                    arcs.Scale = LiShuwenTCrimsonArcStartScale;
                    arcs.SetTint(LiShuwenTCrimsonArcTint);
                    arcs.SetSequence(0);
                    lv.TState.CrimsonArcsFx = arcs;
                }

                PlaySound(e, "LiShuwen/K-UW-FHit2", 0.45f);
                if (own) FollowCamera.Shake(2.2f, 0.08f);
                return;
            }

            if (cue == LiShuwenT.CuePunchJab)
            {
                // Charge complete -> trigger the tangible one-inch punch jab (0.90 -> 1.03s -> 2.32s over 0.60s)
                // with impact shockwave rings right at his knuckles.
                lv.TState.StopCrimsonFx();
                lv.TState.ChargeHoldingFist = false;
                if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                {
                    float jabToBurstDur = Mathf.Max(0.10f, t.PostJabDelay);
                    float postJabRate = (LiShuwenTCqqBurstStart - LiShuwenTCqqHoldTime) / jabToBurstDur;
                    st.time = LiShuwenTCqqHoldTime;
                    st.speed = postJabRate * unit.TimeScale;
                    e.ActionBaseRate = postJabRate;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                }
                var jabGround = e.Transform.position;
                jabGround.y = WorldScale.GroundY(jabGround.x, jabGround.z);
                ResolveLiShuwenSlowWalkRig(e, lv.TState);
                var jabHand = lv.TState.Rig?.RHand;
                var jabFist = jabHand != null
                    ? jabHand.position + dir * 0.20f
                    : jabGround + Vector3.up * 1.32f + dir * 0.72f;
                var jabRings = SpawnTimed(AbilityVisual.LiShuwenTJabRingsEffect, unit, -1, null, 0.46f, jabFist, rot);
                if (jabRings != null)
                {
                    jabRings.Scale = 0.40f;
                    jabRings.SetTint(LiShuwenTJabCrimsonTint);
                    jabRings.SetSequence(0);
                }
                SpawnTimed(AbilityVisual.LiShuwenTJabFlashEffect, unit, -1, null, 0.45f, jabFist, rot);
                int jabVictimId = t.LockedTargetId >= 0 ? t.LockedTargetId : t.PrimaryTargetId;
                if (jabVictimId >= 0 && (uint)jabVictimId < (uint)entries.Count)
                {
                    var victim = entries[jabVictimId];
                    if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                        SpawnTimed(AbilityVisual.LiShuwenTJabFlashEffect, unit, -1, null, 0.40f, HitPos(victim), rot);
                }
                PlaySound(e, "LiShuwen/K-UW-FHit2", 0.90f);
                if (own) FollowCamera.Shake(4.8f, 0.12f);
                return;
            }

            if (cue >= LiShuwenT.CueBurstTickBase && cue < LiShuwenT.CueBurstFinal)
            {
                int tickIndex = cue - LiShuwenT.CueBurstTickBase;
                var groundPos = e.Transform.position;
                groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
                var fistPos = groundPos + Vector3.up * 1.18f + dir * (LiShuwenTBurstOriginForward * 0.78f);

                if (tickIndex == 0)
                {
                    lv.TState.StopCrimsonFx();
                    lv.TState.ChargeHoldingFist = false;
                    if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                    {
                        st.time = LiShuwenTCqqBurstStart;
                        st.speed = LiShuwenTCqqBurstRate * unit.TimeScale;
                        e.ActionBaseRate = LiShuwenTCqqBurstRate;
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                    }

                    var lancePos = groundPos + dir * 0.72f;
                    lancePos.y = WorldScale.GroundY(lancePos.x, lancePos.z);
                    var lance = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.48f, lancePos, rot);
                    if (lance != null)
                    {
                        lance.Scale = 0.60f;
                        lance.SetTint(LiShuwenTBlastCrimsonTint);
                        lance.SetSequence(0);
                    }
                }

                var ringPos = fistPos + dir * (tickIndex * 0.55f);
                var ring = SpawnTimed(AbilityVisual.LiShuwenTJabRingsEffect, unit, -1, null, 0.42f, ringPos, rot);
                if (ring != null)
                {
                    ring.Scale = 0.54f + tickIndex * 0.10f;
                    ring.SetTint(LiShuwenTJabCrimsonTint);
                    ring.SetSequence(0);
                }

                SpawnTimed(AbilityVisual.LiShuwenTConeBurstEffect, unit, -1, null, 0.65f, fistPos, rot);

                string sfx = tickIndex == 0 ? "LiShuwen/K-UW-FHit2" : (tickIndex == 1 ? "LiShuwen/K-UW-FHit3" : LiShuwenFHitSound);
                PlaySound(e, sfx, 0.85f + tickIndex * 0.06f);
                if (own) FollowCamera.Shake(4.8f + tickIndex * 1.4f, 0.10f);
                return;
            }

            if (cue == LiShuwenT.CueBurstFinal)
            {
                lv.TState.StopCrimsonFx();
                var groundPos = e.Transform.position;
                groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
                var fistPos = groundPos + Vector3.up * 1.18f + dir * (LiShuwenTBurstOriginForward * 0.78f);

                // Piercing blood-crimson shock-lance reaching cleanly to the 340u cone edge.
                var lancePos = groundPos + dir * 0.72f;
                lancePos.y = WorldScale.GroundY(lancePos.x, lancePos.z);
                var lance = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.66f, lancePos, rot);
                if (lance != null)
                {
                    lance.Scale = 0.86f;
                    lance.SetTint(LiShuwenTBlastCrimsonTint);
                    lance.SetSequence(0);
                }

                // Compact swirling crimson pressure vortex framing the fist at the base of the lance.
                var vortex = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, unit, -1, null, 0.62f, fistPos, rot);
                if (vortex != null)
                {
                    vortex.Scale = 0.50f;
                    vortex.SetTint(LiShuwenTBlastCrimsonTint);
                    vortex.SetSequence(0);
                }

                SpawnTimed(AbilityVisual.LiShuwenTConeBurstEffect, unit, -1, null, 0.85f, fistPos, rot);

                PlaySound(e, LiShuwenEHitSound, 1.0f);
                PlaySound(e, LiShuwenFHitSound, 0.85f);
                if (own) FollowCamera.Shake(11.5f, 0.28f);
                return;
            }

            if (cue >= LiShuwenT.CueLockedBurstTickBase && cue < LiShuwenT.CueLockedBurstFinal)
            {
                int tickIndex = cue - LiShuwenT.CueLockedBurstTickBase;
                if (tickIndex == 0)
                {
                    lv.TState.StopCrimsonFx();
                    lv.TState.ChargeHoldingFist = false;
                    if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                    {
                        st.time = LiShuwenTCqqBurstStart;
                        st.speed = LiShuwenTCqqBurstRate * unit.TimeScale;
                        e.ActionBaseRate = LiShuwenTCqqBurstRate;
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                    }
                }

                string sfx = tickIndex == 0 ? "LiShuwen/K-UW-FHit2" : (tickIndex == 1 ? "LiShuwen/K-UW-FHit3" : LiShuwenFHitSound);
                PlaySound(e, sfx, 0.85f + tickIndex * 0.06f);
                if (own) FollowCamera.Shake(4.8f + tickIndex * 1.4f, 0.10f);
                return;
            }

            if (cue == LiShuwenT.CueLockedBurstFinal)
            {
                lv.TState.StopCrimsonFx();
                PlaySound(e, LiShuwenEHitSound, 1.0f);
                PlaySound(e, LiShuwenFHitSound, 0.85f);
                if (own) FollowCamera.Shake(11.5f, 0.28f);
            }
        }

        void StepLiShuwenTPoses()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Transform == null || !e.Transform.gameObject.activeSelf || e.HiddenByFog || e.MeshHidden) continue;
                if (!(e.LoadoutView is LiShuwenLoadoutView lv)) continue;
                var ts = lv.TState;
                if (ts == null) continue;

                if (ts.CoatCalmWeight > 0.001f && e.Animation != null && e.Clip == "cqq" && e.Animation["cqq"] is AnimationState cqqSt && cqqSt.clip != null)
                {
                    ResolveLiShuwenSlowWalkRig(e, ts);
                    if (!ts.Rig.HasCalmClothPose)
                    {
                        cqqSt.clip.SampleAnimation(e.Transform.gameObject, LiShuwenTCqqHoldTime);
                        LiShuwenSlowWalkPose.CaptureCalmClothPose(ts.Rig);
                    }
                    e.Animation.Sample();
                    LiShuwenSlowWalkPose.BlendCalmClothPose(ts.Rig, ts.CoatCalmWeight);
                }
                else if (ts.ShadowStrideWeight > 0.001f && e.Animation != null && e.Clip == "stand")
                {
                    ResolveLiShuwenSlowWalkRig(e, ts);
                    LiShuwenSlowWalkPose.ApplyHybridStroll(ts.Rig, e.Animation, ts.ShadowStrideWeight, ts.ShadowWalkCycle);
                }
            }
        }
    }
}
