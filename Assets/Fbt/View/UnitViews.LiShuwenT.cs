using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal sealed class LiShuwenSlowWalkRig
        {
            public Transform Root;
            public Transform Pelvis;
            public Transform Spine;
            public Transform Spine1;
            public Transform Neck;
            public Transform Head;
            public Transform LThigh, LCalf, LFoot, LToe;
            public Transform RThigh, RCalf, RFoot, RToe;
            public Transform LUpperArm, LForearm, LHand;
            public Transform RUpperArm, RForearm, RHand;
            public Transform[] CoatTails;
            public bool Searched;
        }

        sealed class LiShuwenTViewState
        {
            public LiShuwenSlowWalkRig Rig;
            public float WalkBlend;
            public float StrideWeight;
            public float WalkPhase;
            public float StanceElapsed;
            public bool ChargeHoldingFist;
            public VfxPlayer.Effect CrimsonCoreFx;
            public VfxPlayer.Effect CrimsonBurstFx;
            public VfxPlayer.Effect CrimsonFlashFx;

            public void Reset()
            {
                WalkBlend = 0f;
                StrideWeight = 0f;
                StanceElapsed = 0f;
                ChargeHoldingFist = false;
                StopCrimsonFx();
            }

            public void StopCrimsonFx()
            {
                DestroyFx(ref CrimsonCoreFx);
                DestroyFx(ref CrimsonBurstFx);
                DestroyFx(ref CrimsonFlashFx);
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

        const float LiShuwenTWalkStrideLengthMeters = 1.18f;
        const float LiShuwenTWalkBlendInSeconds = 0.14f;
        const float LiShuwenTWalkBlendOutSeconds = 0.12f;
        const float LiShuwenTCqqRaiseStart = 0.25f;
        const float LiShuwenTCqqRaiseDuration = 0.22f;
        const float LiShuwenTCqqBurstRate = 1.25f;
        const float LiShuwenTCqqRecoveryRate = 1.35f;

        static readonly Color LiShuwenTCrimsonCoreTint = new Color(2.15f, 0.14f, 0.10f, 1.0f);
        static readonly Color LiShuwenTCrimsonBurstTint = new Color(2.10f, 0.12f, 0.08f, 1.0f);
        static readonly Color LiShuwenTCrimsonFlashTint = new Color(2.20f, 0.28f, 0.18f, 1.0f);
        static readonly Color LiShuwenTGoldBlastTint = new Color(1.55f, 1.28f, 0.65f, 1.0f);
        static readonly Color LiShuwenTWhiteGoldTint = new Color(1.55f, 1.44f, 1.08f, 0.96f);

        static void ResolveLiShuwenSlowWalkRig(Entry e, LiShuwenTViewState ts)
        {
            if (ts == null || ts.Rig?.Searched == true || e?.Transform == null) return;
            var rig = new LiShuwenSlowWalkRig { Root = e.Transform, Searched = true };
            var root = e.Transform;

            rig.Pelvis = root.Find("Bip001 Pelvis");
            rig.Spine = root.Find("Bip001 Spine");
            rig.Spine1 = root.Find("Bip001 Spine1");
            rig.Neck = root.Find("Bip001 Neck");
            rig.Head = root.Find("Bip001 Head");

            rig.LThigh = root.Find("Bip001 L Thigh");
            rig.LCalf = root.Find("Bip001 L Calf");
            rig.LFoot = root.Find("Bip001 L Foot");
            rig.LToe = root.Find("Bip001 L Toe0");

            rig.RThigh = root.Find("Bip001 R Thigh");
            rig.RCalf = root.Find("Bip001 R Calf");
            rig.RFoot = root.Find("Bip001 R Foot");
            rig.RToe = root.Find("Bip001 R Toe0");

            rig.LUpperArm = root.Find("Bip001 L UpperArm");
            rig.LForearm = root.Find("Bip001 L Forearm");
            rig.LHand = root.Find("Bip001 L Hand");

            rig.RUpperArm = root.Find("Bip001 R UpperArm");
            rig.RForearm = root.Find("Bip001 R Forearm");
            rig.RHand = root.Find("Bip001 R Hand");

            var coatList = new System.Collections.Generic.List<Transform>(16);
            string[] spineCoat = { "Bone008", "Bone012", "Bone012(mirrored)", "Bone016", "Bone016(mirrored)", "Bone020", "Bone020(mirrored)" };
            if (rig.Spine != null)
            {
                for (int i = 0; i < spineCoat.Length; i++)
                {
                    var b = rig.Spine.Find(spineCoat[i]);
                    if (b != null) coatList.Add(b);
                }
            }
            string[] shoulderCoat = { "Bone024", "Bone029", "Bone029(mirrored)", "Bone034", "Bone034(mirrored)" };
            if (rig.Spine1 != null)
            {
                for (int i = 0; i < shoulderCoat.Length; i++)
                {
                    var b = rig.Spine1.Find(shoulderCoat[i]);
                    if (b != null) coatList.Add(b);
                }
            }
            rig.CoatTails = coatList.ToArray();
            ts.Rig = rig;
        }

        bool ShowLiShuwenT(Entry e, LiShuwenLoadoutView lv, Unit unit, LiShuwenT t, bool hidden, float unitSpeed)
        {
            var ts = lv.TState;
            bool visible = unit.IsAlive && !hidden && !e.MeshHidden && e.Transform != null;
            bool inWalk = visible && t.Stage == LiShuwenTStage.Walk && !unit.IsStunned && unit.Casting == null && unit.Dash == null;
            bool inPunch = visible && (t.Stage == LiShuwenTStage.Charge || t.Stage == LiShuwenTStage.Burst);

            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;

            if (!inPunch || t.Stage != LiShuwenTStage.Charge)
                ts.StopCrimsonFx();

            if (inWalk)
            {
                ts.ChargeHoldingFist = false;
                ts.StanceElapsed += dt;
                ts.WalkBlend = dt > 0f
                    ? Mathf.MoveTowards(ts.WalkBlend, 1f, dt / LiShuwenTWalkBlendInSeconds)
                    : 1f;

                // unitSpeed is already in meters/second (delta.magnitude / frameDt / TimeScale).
                float speedMeters = float.IsFinite(unitSpeed) ? unitSpeed : 0f;
                bool moving = speedMeters > 0.12f;
                ts.StrideWeight = dt > 0f
                    ? Mathf.MoveTowards(ts.StrideWeight, moving ? 1f : 0f, dt / 0.14f)
                    : (moving ? 1f : 0f);
                if (moving && dt > 0f)
                {
                    // Phase advances proportionally to real distance covered so feet stay planted.
                    ts.WalkPhase += (speedMeters * dt / LiShuwenTWalkStrideLengthMeters) * (Mathf.PI * 2f);
                    ts.WalkPhase = Mathf.Repeat(ts.WalkPhase, Mathf.PI * 2f);
                }

                // Keep tall upright "stand" underneath the LateUpdate procedural walk pose instead of hunched "walk".
                if (e.Animation != null && e.Animation["stand"] is AnimationState standSt)
                {
                    e.Animation.cullingType = AnimationCullingType.AlwaysAnimate;
                    if (e.Clip != "stand" || !e.Animation.IsPlaying("stand"))
                    {
                        e.Clip = "stand";
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        e.Animation.CrossFade("stand", ViewClock.ScaledCrossFade(0.10f, unit.TimeScale), PlayMode.StopAll);
                    }
                    standSt.wrapMode = WrapMode.Loop;
                    standSt.speed = 0.25f * unit.TimeScale;
                }
                return true;
            }

            if (inPunch)
            {
                // Snap procedural walk off cleanly when cqq takes over.
                ts.WalkBlend = 0f;
                ts.StrideWeight = 0f;
                if (e.Transform != null && t.StrikeDir.LengthSquared() > 1e-6f)
                    e.Transform.rotation = WorldScale.ToRotation(t.StrikeDir, e.Transform.rotation);

                if (e.Animation != null && e.Animation["cqq"] is AnimationState cqqSt)
                {
                    float raiseRate = (LiShuwenFCqqStrikeTime - LiShuwenTCqqRaiseStart) / LiShuwenTCqqRaiseDuration;
                    if (e.Clip != "cqq" || !e.Animation.IsPlaying("cqq"))
                    {
                        cqqSt.time = t.Stage == LiShuwenTStage.Burst ? LiShuwenFCqqStrikeTime : LiShuwenTCqqRaiseStart;
                        cqqSt.speed = (t.Stage == LiShuwenTStage.Burst ? LiShuwenTCqqBurstRate : raiseRate) * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(cqqSt.clip, cqqSt.time);
                        e.Animation.Play("cqq");
                        e.Animation.Sample();
                        e.Clip = "cqq";
                    }

                    if (t.Stage == LiShuwenTStage.Charge)
                    {
                        // Smoothly reach chest-contact fist pose (1.05s) and hold in tense stillness until the blast.
                        if (cqqSt.time >= LiShuwenFCqqStrikeTime - 0.01f)
                        {
                            cqqSt.time = LiShuwenFCqqStrikeTime;
                            cqqSt.speed = 0f;
                            ts.ChargeHoldingFist = true;
                        }
                        else
                        {
                            cqqSt.speed = raiseRate * unit.TimeScale;
                            e.ActionBaseRate = raiseRate;
                        }
                    }
                    else
                    {
                        // Burst: hold extended fist + peak coat billow (1.05s -> 1.37s) through all 4 explosions,
                        // then smoothly lower arm during Recovery and hand off cleanly to PlayOut.
                        if (ts.ChargeHoldingFist && cqqSt.time < LiShuwenFCqqStrikeTime)
                            cqqSt.time = LiShuwenFCqqStrikeTime;
                        ts.ChargeHoldingFist = false;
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

            // Smoothly blend out procedural walk if stance ended without punching (only while still on "stand").
            ts.ChargeHoldingFist = false;
            bool hardReset = !visible || unit.IsStunned || unit.Dash != null || unit.Casting != null || e.Clip != "stand";
            if (hardReset)
            {
                ts.WalkBlend = 0f;
                ts.StrideWeight = 0f;
            }
            else if (ts.WalkBlend > 0f)
            {
                ts.WalkBlend = Mathf.MoveTowards(ts.WalkBlend, 0f, dt / LiShuwenTWalkBlendOutSeconds);
                ts.StrideWeight = Mathf.MoveTowards(ts.StrideWeight, 0f, dt / LiShuwenTWalkBlendOutSeconds);
            }
            return false;
        }

        void HandleLiShuwenTCue(Entry e, LiShuwenLoadoutView lv, Unit unit, LiShuwenT t, in SimEvent ev, bool own, bool hidden)
        {
            short cue = (short)ev.SecondaryId;
            if (cue >= LiShuwenT.CueVictimHitBase)
            {
                int rel = cue - LiShuwenT.CueVictimHitBase;
                int victimId = rel & 63;
                Entry victim = (uint)victimId < (uint)entries.Count ? entries[victimId] : null;
                if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, victimId, victim, 1.08f, 0.90f);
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
                lv.TState.WalkBlend = 0f;
                lv.TState.StrideWeight = 0f;
                lv.TState.ChargeHoldingFist = false;
                lv.TState.StopCrimsonFx();
                if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                {
                    float raiseRate = (LiShuwenFCqqStrikeTime - LiShuwenTCqqRaiseStart) / LiShuwenTCqqRaiseDuration;
                    st.time = LiShuwenTCqqRaiseStart;
                    st.speed = raiseRate * unit.TimeScale;
                    e.Bodygroups?.ApplyAt(st.clip, LiShuwenTCqqRaiseStart);
                    e.Animation.CrossFade("cqq", ViewClock.ScaledCrossFade(0.06f, unit.TimeScale), PlayMode.StopAll);
                    e.Clip = "cqq";
                    e.ActionBaseRate = raiseRate;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                }
                PlaySound(e, LiShuwenFProcSound, 0.55f);
                return;
            }

            if (cue == LiShuwenT.CueCrimsonFlash)
            {
                lv.TState.StopCrimsonFx();
                ResolveLiShuwenSlowWalkRig(e, lv.TState);
                var hand = lv.TState.Rig?.RHand;
                var fistPos = hand != null
                    ? hand.position + dir * 0.08f
                    : e.Transform.position + Vector3.up * 1.38f + dir * 0.62f;

                // Compact crimson qi spark & tight spiral flash right between fist and enemy chest (FGO 0:30.2).
                var core = SpawnTimed(AbilityVisual.LiShuwenTCrimsonCoreEffect, unit, unit.Id, hand, 0.36f, fistPos, rot, positionOnly: true);
                if (core != null)
                {
                    core.Scale = 0.72f;
                    core.SetTint(LiShuwenTCrimsonCoreTint);
                    core.SetSequence(0);
                    lv.TState.CrimsonCoreFx = core;
                }

                var burst = SpawnTimed(AbilityVisual.LiShuwenTCrimsonBurstEffect, unit, unit.Id, hand, 0.32f, fistPos, rot, positionOnly: true);
                if (burst != null)
                {
                    burst.Scale = 0.34f;
                    burst.SetTint(LiShuwenTCrimsonBurstTint);
                    burst.SetSequence(0);
                    lv.TState.CrimsonBurstFx = burst;
                }

                var flash = SpawnTimed(AbilityVisual.LiShuwenTCrimsonFlashEffect, unit, unit.Id, hand, 0.28f, fistPos, rot, positionOnly: true);
                if (flash != null)
                {
                    flash.Scale = 0.30f;
                    flash.SetTint(LiShuwenTCrimsonFlashTint);
                    flash.SetSequence(0);
                    lv.TState.CrimsonFlashFx = flash;
                }

                PlaySound(e, "LiShuwen/K-UW-FHit2", 0.50f);
                if (own) FollowCamera.Shake(2.8f, 0.10f);
                return;
            }

            if (cue >= LiShuwenT.CueBurstTickBase && cue < LiShuwenT.CueBurstFinal)
            {
                int tickIndex = cue - LiShuwenT.CueBurstTickBase;
                var groundPos = e.Transform.position;
                groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
                var fistPos = groundPos + Vector3.up * 1.32f + dir * 0.62f;

                if (tickIndex == 0)
                {
                    lv.TState.StopCrimsonFx();
                    if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                    {
                        st.time = LiShuwenFCqqStrikeTime;
                        st.speed = LiShuwenTCqqBurstRate * unit.TimeScale;
                        e.ActionBaseRate = LiShuwenTCqqBurstRate;
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = LiShuwenTCqqRecoveryRate;
                    }

                    // Initial golden-white directional punch shockwave strictly forward from the enemy chest.
                    var cone = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, unit, -1, null, 0.55f, fistPos + dir * 1.95f, rot);
                    if (cone != null)
                    {
                        cone.Scale = 0.85f;
                        cone.SetTint(LiShuwenTGoldBlastTint);
                        cone.SetSequence(0);
                    }

                    var wave = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.55f,
                        groundPos + Vector3.up * 1.15f + dir * 0.95f, rot);
                    if (wave != null)
                    {
                        wave.Scale = 1.15f;
                        wave.SetTint(LiShuwenTWhiteGoldTint);
                        wave.SetSequence(0);
                    }
                }
                else if (tickIndex == 2)
                {
                    var midWave = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.55f,
                        groundPos + Vector3.up * 1.18f + dir * 0.95f, rot);
                    if (midWave != null)
                    {
                        midWave.Scale = 1.32f;
                        midWave.SetTint(LiShuwenTWhiteGoldTint);
                        midWave.SetSequence(0);
                    }
                }

                var pulsePos = fistPos + dir * (0.45f + tickIndex * 0.60f);
                var pulse = SpawnTimed(AbilityVisual.LiShuwenEDashBurstEffect, unit, -1, null, 0.42f, pulsePos, rot);
                if (pulse != null)
                {
                    pulse.Scale = 0.72f + tickIndex * 0.18f;
                    pulse.SetTint(LiShuwenTGoldBlastTint);
                    pulse.SetSequence(0);
                }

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
                var fistPos = groundPos + Vector3.up * 1.32f + dir * 0.62f;

                // Full golden-white piercing shockwave cone blasting strictly forward behind the target (FGO 0:31.0-0:32.2).
                var cone = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, unit, -1, null, 0.85f, fistPos + dir * 2.55f, rot);
                if (cone != null)
                {
                    cone.Scale = 1.18f;
                    cone.SetTint(LiShuwenTGoldBlastTint);
                    cone.SetSequence(0);
                }

                var wave = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.78f,
                    groundPos + Vector3.up * 1.18f + dir * 1.30f, rot);
                if (wave != null)
                {
                    wave.Scale = 1.75f;
                    wave.SetTint(LiShuwenTWhiteGoldTint);
                    wave.SetSequence(0);
                }

                var waveFar = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.80f,
                    groundPos + Vector3.up * 1.20f + dir * 2.80f, rot);
                if (waveFar != null)
                {
                    waveFar.Scale = 2.10f;
                    waveFar.SetTint(LiShuwenTGoldBlastTint);
                    waveFar.SetSequence(0);
                }

                var windNearPos = groundPos + dir * 1.65f;
                windNearPos.y = WorldScale.GroundY(windNearPos.x, windNearPos.z);
                var windNear = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 1.45f, windNearPos, rot);
                if (windNear != null)
                {
                    windNear.Scale = 1.40f;
                    windNear.SetTint(LiShuwenTWhiteGoldTint);
                    windNear.SetSequence(0);
                }

                var windFarPos = groundPos + dir * 3.85f;
                windFarPos.y = WorldScale.GroundY(windFarPos.x, windFarPos.z);
                var windFar = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 1.55f, windFarPos, rot);
                if (windFar != null)
                {
                    windFar.Scale = 1.70f;
                    windFar.SetTint(LiShuwenTWhiteGoldTint);
                    windFar.SetSequence(0);
                }

                var tremorPos = groundPos + dir * 0.95f;
                tremorPos.y = WorldScale.GroundY(tremorPos.x, tremorPos.z);
                var tremor = SpawnTimed(AbilityVisual.LiShuwenTBlastTremorEffect, unit, -1, null, 0.85f, tremorPos, rot);
                if (tremor != null)
                {
                    tremor.Scale = 0.95f;
                    tremor.SetTint(LiShuwenTGoldBlastTint);
                    tremor.SetSequence(0);
                }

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
                if (ts == null || ts.WalkBlend <= 0.001f) continue;

                if (e.Animation == null || e.Clip != "stand" || e.Animation["stand"] == null)
                {
                    ts.WalkBlend = 0f;
                    ts.StrideWeight = 0f;
                    continue;
                }

                // Always resample clean "stand" curves before applying the procedural overlay so paused,
                // slow-motion, or edge-culled frames never compound bone offsets or produce invalid AABBs.
                e.Animation.Sample();
                ResolveLiShuwenSlowWalkRig(e, ts);
                ApplyLiShuwenSlowWalkPose(ts.Rig, ts.WalkBlend, ts.StrideWeight, ts.WalkPhase, ts.StanceElapsed);
            }
        }

        /// <summary>
        /// Procedural slow upright walk for <see cref="LiShuwenT"/> (inspired by FGO Old Li Shuwen Extra Attack):
        /// tall unhurried posture, arms hanging calmly at his sides with gentle opposite-leg swing,
        /// exact length-preserving FK legs (Pelvis -> Thigh -> Calf -> Foot -> Toe0) so flat WC3 Biped sibling
        /// bones stay 100% locked with zero limb detachment or ground sinking, plus rhythmic coat billow.
        /// </summary>
        internal static void ApplyLiShuwenSlowWalkPose(
            LiShuwenSlowWalkRig r,
            float stanceWeight,
            float strideWeight,
            float phase,
            float elapsed)
        {
            if (r == null || r.Root == null || r.Pelvis == null) return;
            if (!float.IsFinite(stanceWeight) || !float.IsFinite(strideWeight)
                || !float.IsFinite(phase) || !float.IsFinite(elapsed))
                return;

            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stanceWeight));
            if (w <= 0.001f) return;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(strideWeight)) * w;

            // Snapshot ALL original "stand" local positions BEFORE mutating any transform.
            Vector3 pelvisP = r.Pelvis.localPosition;
            Quaternion pelvisQ = r.Pelvis.localRotation;
            Vector3 spineOrigP = r.Spine != null ? r.Spine.localPosition : pelvisP;
            Vector3 spine1OrigP = r.Spine1 != null ? r.Spine1.localPosition : spineOrigP;
            Vector3 neckOrigP = r.Neck != null ? r.Neck.localPosition : spine1OrigP;

            // Subtle stride kinematics: double-frequency vertical bob + single-frequency lateral shift & hip twist.
            float sinP = Mathf.Sin(phase);
            float bobY = (0.022f * Mathf.Abs(sinP) - 0.008f) * s;
            float swayX = 0.020f * sinP * s;
            float hipYaw = 6.0f * sinP * s;
            float breath = Mathf.Sin(elapsed * 2.2f);

            // Square the slightly angled "stand" body gently forward (+12 deg yaw) for a clean straight-ahead walk.
            Quaternion pelvisDelta = Quaternion.Euler(1.0f * s, 12f * w + hipYaw, -1.2f * sinP * s);
            Vector3 pelvisNewP = pelvisP + new Vector3(swayX, bobY, 0f);

            r.Pelvis.localPosition = pelvisNewP;
            r.Pelvis.localRotation = pelvisDelta * pelvisQ;

            Quaternion spineDelta = Quaternion.Euler((1.0f + breath * 0.4f) * w, 10f * w - hipYaw * 0.40f, 0.8f * sinP * s);
            Vector3 spineNewP = r.Spine != null ? MoveChildInRootSpace(r.Spine, pelvisP, pelvisNewP, pelvisDelta, spineDelta) : pelvisNewP;

            Quaternion chestDelta = Quaternion.Euler((1.5f + breath * 0.6f) * w, 8f * w - hipYaw * 0.75f, 1.0f * sinP * s);
            Vector3 spine1NewP = r.Spine1 != null ? MoveChildInRootSpace(r.Spine1, spineOrigP, spineNewP, spineDelta, chestDelta) : spineNewP;

            Quaternion headDelta = Quaternion.Euler((3.0f + breath * 0.4f) * w, 2f * w, 0f);
            Vector3 neckNewP = r.Neck != null ? MoveChildInRootSpace(r.Neck, spine1OrigP, spine1NewP, chestDelta, headDelta) : spine1NewP;
            if (r.Head != null)
                MoveChildInRootSpace(r.Head, neckOrigP, neckNewP, headDelta, headDelta);

            // Legs: pure rigid-chain FK (Pelvis -> Thigh -> Calf -> Foot -> Toe0) using clean root-space pitch
            // so mid-shin trouser seams stay 100% locked with zero twist or separation.
            float lFootY = ApplySlowWalkLeg(
                r.LThigh, r.LCalf, r.LFoot, r.LToe,
                pelvisP, pelvisNewP, pelvisDelta,
                phase, w, s, standNeutralPitchDeg: +4.5f);
            float rFootY = ApplySlowWalkLeg(
                r.RThigh, r.RCalf, r.RFoot, r.RToe,
                pelvisP, pelvisNewP, pelvisDelta,
                phase + Mathf.PI, w, s, standNeutralPitchDeg: -3.5f);
            float lowestFootY = Mathf.Min(lFootY, rFootY);

            // Arms: smoothly bring from behind-the-back "stand" to hanging calmly at his sides with subtle opposite swing.
            ApplySlowWalkArm(
                r.LUpperArm, r.LForearm, r.LHand,
                spine1OrigP, spine1NewP, chestDelta,
                phase + Mathf.PI, w, s, sideSign: -1f, breath);
            ApplySlowWalkArm(
                r.RUpperArm, r.RForearm, r.RHand,
                spine1OrigP, spine1NewP, chestDelta,
                phase, w, s, sideSign: +1f, breath);

            // Keep planted stance foot cleanly on the ground plane (y ~ 0.01m), shifting torso, legs AND arms together.
            if (lowestFootY < 0.005f || lowestFootY > 0.040f)
            {
                float clampTarget = Mathf.Clamp(lowestFootY, 0.008f, 0.028f);
                ShiftVertical(r, (clampTarget - lowestFootY) * w);
            }

            // Subtle trailing coat sway synced to his steps.
            if (r.CoatTails != null)
            {
                float coatPitch = 4.0f * s + breath * 1.0f * w;
                float coatSway = 4.0f * sinP * s;
                for (int i = 0; i < r.CoatTails.Length; i++)
                {
                    var bone = r.CoatTails[i];
                    if (bone == null) continue;
                    float side = bone.localPosition.x >= 0f ? 1f : -1f;
                    bone.localRotation *= Quaternion.Euler(coatPitch, coatSway * side, 0f);
                }
            }
        }

        static Vector3 MoveChildInRootSpace(
            Transform child,
            Vector3 parentOrigP,
            Vector3 parentNewP,
            Quaternion parentDelta,
            Quaternion childDelta)
        {
            Vector3 offset = child.localPosition - parentOrigP;
            Vector3 newPos = parentNewP + parentDelta * offset;
            child.localPosition = newPos;
            child.localRotation = childDelta * child.localRotation;
            return newPos;
        }

        static float ApplySlowWalkLeg(
            Transform thigh, Transform calf, Transform foot, Transform toe,
            Vector3 pelvisOrigP, Vector3 pelvisNewP, Quaternion pelvisDelta,
            float legPhase, float w, float s, float standNeutralPitchDeg)
        {
            if (thigh == null || calf == null || foot == null) return 0.01f;

            Vector3 pThigh0 = thigh.localPosition;
            Vector3 pCalf0 = calf.localPosition;
            Vector3 pFoot0 = foot.localPosition;
            Vector3 pToe0 = toe != null ? toe.localPosition : pFoot0 + new Vector3(0f, -0.17f, 0.19f);

            Quaternion qThigh0 = thigh.localRotation;
            Quaternion qCalf0 = calf.localRotation;
            Quaternion qFoot0 = foot.localRotation;
            Quaternion qToe0 = toe != null ? toe.localRotation : Quaternion.identity;

            Vector3 vThigh = pCalf0 - pThigh0;
            Vector3 vCalf = pFoot0 - pCalf0;
            Vector3 vFoot = pToe0 - pFoot0;

            // Hip pivot stays strictly locked to pelvis hierarchy.
            Vector3 pThighNew = pelvisNewP + pelvisDelta * (pThigh0 - pelvisOrigP);

            // Calm deliberate walk angles: sin > 0 = forward swing, cos > 0 = mid-swing knee lift.
            float sinL = Mathf.Sin(legPhase);
            float cosL = Mathf.Cos(legPhase);
            float swingLift = Mathf.Max(0f, cosL);

            float thighForwardDeg = standNeutralPitchDeg * w + 18.5f * sinL * s;
            float kneeBendDeg = (3.5f + 21.0f * swingLift + 5.5f * Mathf.Max(0f, -sinL)) * s;

            // Pure root-space pitch rotations: zero axial twist between Thigh, Calf, and Foot.
            Quaternion qHip = Quaternion.Euler(-thighForwardDeg, 0f, 0f) * pelvisDelta;
            Quaternion qKnee = Quaternion.Euler(kneeBendDeg, 0f, 0f);
            Quaternion qLower = qKnee * qHip;

            thigh.localPosition = pThighNew;
            thigh.localRotation = qHip * qThigh0;

            Vector3 pCalfNew = pThighNew + qHip * vThigh;
            calf.localPosition = pCalfNew;
            calf.localRotation = qLower * qCalf0;

            Vector3 pFootNew = pCalfNew + qLower * vCalf;
            foot.localPosition = pFootNew;
            foot.localRotation = qLower * qFoot0;

            Vector3 pToeNew = pFootNew + qLower * vFoot;
            if (toe != null)
            {
                toe.localPosition = pToeNew;
                toe.localRotation = qLower * qToe0;
            }

            return Mathf.Min(pFootNew.y - 0.165f, pToeNew.y);
        }

        static void ApplySlowWalkArm(
            Transform upper, Transform forearm, Transform hand,
            Vector3 spine1OrigP, Vector3 spine1NewP, Quaternion chestDelta,
            float armPhase, float w, float s, float sideSign, float breath)
        {
            if (upper == null || forearm == null || hand == null) return;

            Vector3 pUpper0 = upper.localPosition;
            Vector3 pFore0 = forearm.localPosition;
            Vector3 pHand0 = hand.localPosition;

            Quaternion qUpper0 = upper.localRotation;
            Quaternion qFore0 = forearm.localRotation;
            Quaternion qHand0 = hand.localRotation;

            Vector3 vUpper = pFore0 - pUpper0;
            Vector3 vFore = pHand0 - pFore0;
            if (vUpper.sqrMagnitude < 1e-8f || vFore.sqrMagnitude < 1e-8f) return;

            // Keep shoulder locked strictly to chest hierarchy so sleeves stay seamless.
            Vector3 shOffset = pUpper0 - spine1OrigP;
            Vector3 pUpperNew = spine1NewP + chestDelta * shOffset;

            // Calm, unhurried hanging arms at his sides (matching FGO 0:27-0:29.5) with gentle opposite-leg swing.
            float swingDeg = 10.5f * Mathf.Sin(armPhase) * s;
            float elbowBendDeg = (11.5f + 5.0f * Mathf.Max(0f, Mathf.Sin(armPhase))) * s + 7.0f * w;

            Vector3 targetUpperDir = (Quaternion.Euler(-swingDeg, 0f, sideSign * (7.5f + breath * 0.8f)) * Vector3.down).normalized;
            Vector3 targetForeDir = (Quaternion.Euler(-swingDeg - elbowBendDeg, 0f, sideSign * 3.0f) * Vector3.down).normalized;

            Quaternion rUpperFull = Quaternion.FromToRotation(vUpper.normalized, targetUpperDir);
            Quaternion rUpper = Quaternion.Slerp(Quaternion.identity, rUpperFull, w);

            upper.localPosition = pUpperNew;
            upper.localRotation = rUpper * qUpper0;

            Vector3 pForeNew = pUpperNew + rUpper * vUpper;
            Vector3 vForeCarried = rUpper * vFore;
            Quaternion rForeFull = Quaternion.FromToRotation(vForeCarried.normalized, targetForeDir);
            Quaternion rFore = Quaternion.Slerp(Quaternion.identity, rForeFull, w);

            forearm.localPosition = pForeNew;
            forearm.localRotation = rFore * rUpper * qFore0;

            hand.localPosition = pForeNew + rFore * vForeCarried;
            hand.localRotation = rFore * rUpper * qHand0;
        }

        static void ShiftVertical(LiShuwenSlowWalkRig r, float dy)
        {
            if (!float.IsFinite(dy) || Mathf.Abs(dy) < 1e-4f) return;
            var d = new Vector3(0f, dy, 0f);
            if (r.Pelvis != null) r.Pelvis.localPosition += d;
            if (r.Spine != null) r.Spine.localPosition += d;
            if (r.Spine1 != null) r.Spine1.localPosition += d;
            if (r.Neck != null) r.Neck.localPosition += d;
            if (r.Head != null) r.Head.localPosition += d;
            if (r.LThigh != null) r.LThigh.localPosition += d;
            if (r.LCalf != null) r.LCalf.localPosition += d;
            if (r.LFoot != null) r.LFoot.localPosition += d;
            if (r.LToe != null) r.LToe.localPosition += d;
            if (r.RThigh != null) r.RThigh.localPosition += d;
            if (r.RCalf != null) r.RCalf.localPosition += d;
            if (r.RFoot != null) r.RFoot.localPosition += d;
            if (r.RToe != null) r.RToe.localPosition += d;
            if (r.LUpperArm != null) r.LUpperArm.localPosition += d;
            if (r.LForearm != null) r.LForearm.localPosition += d;
            if (r.LHand != null) r.LHand.localPosition += d;
            if (r.RUpperArm != null) r.RUpperArm.localPosition += d;
            if (r.RForearm != null) r.RForearm.localPosition += d;
            if (r.RHand != null) r.RHand.localPosition += d;
        }
    }
}
