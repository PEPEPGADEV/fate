using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Standalone presentation helper for Pure Nanaya's post-W follow-up skills:
    /// <list type="bullet">
    /// <item><see cref="NanayaQ2"/> (<c>nanaya_q2</c>, 1-to-1 WC3 <c>QY_Q2</c> no-stack + <c>QY_Q2_Duang</c>):
    /// <c>[26] spell_six</c> windup -> <c>[18] spell_channel_one</c> flying slide kick with following
    /// <c>coarse slash blue.mdx</c> -> Hit 1 dust slide -> <c>[19] spell_throw_three</c> aerial kick &amp;
    /// overhead slam (<c>bbb</c> + downward <c>coarse slash blue</c> + <c>fuzzystomp</c>) ->
    /// <c>[17] spell_throw_two</c> landing crouch.</item>
    /// <item><see cref="NanayaE2"/> (<c>nanaya_e2</c>, 1-to-1 WC3 <c>QY_F2</c> Phase 1 — 3 strikes, no clone):
    /// <c>[12] spell_slam_three @ 2.0x</c> + afterimage -> <c>[13] spell_slam_four @ 2.0x</c> + afterimage ->
    /// <c>chongfeng2.mdx</c> lunge + <c>[14] spell_slam_five @ 2.0x</c> + magenta <c>e_basicstrike_blue.mdx</c>.</item>
    /// </list>
    /// </summary>
    internal sealed class NanayaPostWView
    {
        // Authentic jo_fbt MDX assets (zero invented extras).
        const string MdxAirRing = "war3mapimported/white-qiquan.mdx";
        const string MdxDashCone = "war3mapimported/cf2.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxCoarseBlue = "war3mapimported/coarse slash blue.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";
        const string MdxSlideDust = "abilities/weapons/ancientprotectormissile/ancientprotectormissile.mdx";
        const string MdxSlashArc = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx";
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";

        // Authentic jo_fbt Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/).
        const string SfxQ2Voice = "TohnoShiki/QY_YX_Q5";
        const string SfxQ2SlamVoice = "TohnoShiki/QY_YX_E12";
        const string SfxE2Voice = "TohnoShiki/QY_YX_F22";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxKickHit = "TohnoShiki/YY-D1";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxBladeHit = "TohnoShiki/YY-W2";

        // coarse slash blue.mdx PIVT[0] = (-445, 0, 27.3) WC3 u (0.0065 m/u).
        const float CoarseBluePivotForwardMeters = 2.89f;
        const float CoarseBlueCenterUpMeters = 0.177f;

        // Exact WC3 QY_F2 L132480 RGBA(255, 0, 255, 255) magenta arc & white translucent afterimages.
        static readonly Color E2FinisherSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);
        static readonly Color AfterimageTint = Color.white;
        static readonly Color AfterimageGlow = new Color(0.28f, 0.32f, 0.42f, 1f);

        // Measured qiye1.fbx [19] spell_throw_three baked boot height (minY in meters) at 16 evenly spaced times [0.00..0.98s].
        // Used to keep Nanaya level with the launched victim during AirFollow and arc him smoothly to 0.00m before spell_throw_two.
        static readonly float[] SpellThrowThreeMinY =
        {
            0.88f, 1.86f, 2.48f, 3.34f, 3.74f, 3.72f, 3.61f, 3.50f,
            3.41f, 4.35f, 4.42f, 4.41f, 4.33f, 4.14f, 3.82f, 3.43f,
        };

        VfxPlayer.Effect q2DashSlashFx;
        VfxPlayer.Effect q2DashSlashCrossFx;
        float slideDustAccum;
        int slideDustCount;
        float q2SlamStartFootY;
        bool hasQ2SlamStartFootY;

        // Procedural vertical compensation applied in OnLateUpdate (preserving ground selection ring) and restored on exit.
        bool hasVisualOffsetY;
        bool appliedVisualOffset;
        Vector3 offsetBasePos;
        float visualOffsetY;

        public void Reset(bool destroyImmediate, UnitViews.Entry e = null)
        {
            StopQ2DashSlash(destroyImmediate);
            slideDustAccum = 0f;
            slideDustCount = 0;
            q2SlamStartFootY = 0f;
            hasQ2SlamStartFootY = false;
            hasVisualOffsetY = false;
            visualOffsetY = 0f;
            RestoreVisualOffsetIfApplied(e);
        }

        public void OnLateUpdate(UnitViews.Entry e)
        {
            if (e == null || e.Transform == null)
            {
                appliedVisualOffset = false;
                return;
            }
            if (!hasVisualOffsetY || Mathf.Abs(visualOffsetY) < 1e-4f)
            {
                appliedVisualOffset = false;
                return;
            }
            offsetBasePos = e.Transform.position;
            e.Transform.position = offsetBasePos + Vector3.up * visualOffsetY;
            appliedVisualOffset = true;
        }

        void RestoreVisualOffsetIfApplied(UnitViews.Entry e)
        {
            if (!appliedVisualOffset) return;
            appliedVisualOffset = false;
            if (e != null && e.Transform != null)
                e.Transform.position = offsetBasePos;
        }

        static float SampleSpellThrowThreeMinY(float clipTime)
        {
            float idxF = Mathf.Clamp(clipTime / 0.98f, 0f, 1f) * (SpellThrowThreeMinY.Length - 1);
            int i0 = Mathf.FloorToInt(idxF);
            int i1 = Mathf.Min(i0 + 1, SpellThrowThreeMinY.Length - 1);
            return Mathf.Lerp(SpellThrowThreeMinY[i0], SpellThrowThreeMinY[i1], idxF - i0);
        }

        public bool Step(UnitViews owner, UnitViews.Entry e, Simulation drawnWorld, Unit unit, bool hidden, float dt)
        {
            if (unit == null || !unit.IsAlive)
            {
                Reset(destroyImmediate: false, e);
                return false;
            }

            bool acting = false;
            var q2 = NanayaQ2.Of(unit);
            var e2 = NanayaE2.Of(unit);
            hasVisualOffsetY = false;
            visualOffsetY = 0f;

            // --- Q2: following dash slash & Hit 1 ground slide dust puffs ---
            bool q2Dash = q2 != null && q2.Phase == NanayaQ2Phase.Dash;
            if (q2Dash && !hidden)
            {
                var fwd = FacingRot(unit);
                var casterPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                const float slashScale = 0.74f;
                // WC3 QY_Q2 +10° upward pitch = Unity Euler(-10f, 0, 0).
                var slashRot = fwd * Quaternion.Euler(-10f, 0f, 0f);
                var anchor = casterPos + fwd * new Vector3(0.05f, 0f, 0.35f) + Vector3.up * 1.05f;
                var beamOrigin = anchor + (slashRot * Vector3.forward) * (CoarseBluePivotForwardMeters * slashScale);
                float upOff = CoarseBlueCenterUpMeters * slashScale;

                UnitViews.SyncLoopEffect(ref q2DashSlashFx, true, MdxCoarseBlue, unit.Id,
                    beamOrigin - (slashRot * Vector3.up) * upOff, slashRot, destroyOnEnd: true,
                    onSpawn: fx => fx.SetUniformScale(slashScale));

                var crossRot = slashRot * Quaternion.Euler(0f, 0f, 90f);
                UnitViews.SyncLoopEffect(ref q2DashSlashCrossFx, true, MdxCoarseBlue, unit.Id,
                    beamOrigin - (crossRot * Vector3.up) * upOff, crossRot, destroyOnEnd: true,
                    onSpawn: fx => fx.SetUniformScale(slashScale));
            }
            else
            {
                StopQ2DashSlash(destroyImmediate: true);
            }

            if (q2 != null && q2.IsActive)
            {
                acting = true;
                if (q2.Phase == NanayaQ2Phase.Dash)
                {
                    hasQ2SlamStartFootY = false;
                    EnsureClipRunning(e, unit, "spell_channel_one", 1.50f, fallbackClip: "spell_four");
                }
                else if (q2.Phase == NanayaQ2Phase.Hit1Slide)
                {
                    hasQ2SlamStartFootY = false;
                    EnsureClipRunning(e, unit, "spell_channel_one", 1.00f, fallbackClip: "spell_four");
                    if (!hidden && slideDustCount < 8 && drawnWorld != null)
                    {
                        slideDustAccum += dt;
                        while (slideDustAccum >= 0.02f && slideDustCount < 8)
                        {
                            slideDustAccum -= 0.02f;
                            slideDustCount++;
                            var victim = drawnWorld.GetUnit(q2.TargetId);
                            if (victim != null && victim.IsAlive)
                            {
                                var vPos = WorldScale.ToWorld(victim.Position) + Vector3.up * 0.05f;
                                var dust = owner.SpawnTimed(MdxSlideDust, unit, -1, null, 0.36f, vPos, Quaternion.identity, destroyImmediate: false);
                                if (dust != null)
                                {
                                    dust.SetUniformScale(0.50f);
                                    dust.Stop();
                                }
                            }
                        }
                    }
                }
                else if (q2.Phase == NanayaQ2Phase.AirFollow)
                {
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    hasQ2SlamStartFootY = false;
                    float expectedClipT = Mathf.Clamp(q2.Timer - q2.Hit2Time, 0f, 0.98f);
                    EnsureClipAtTime(e, unit, "spell_throw_three", expectedClipT, 1.00f, fallbackClip: "spell_five");

                    if (e.Clip == "spell_throw_three")
                    {
                        float clipT = e.Animation != null && e.Animation["spell_throw_three"] is AnimationState st
                            ? st.time : expectedClipT;
                        var victim = drawnWorld?.GetUnit(q2.TargetId);
                        float victimFootY = victim != null ? drawnWorld.UnitHeight(victim) * WorldScale.MetersPerUnit : 0f;
                        // WC3 QY_Q2_Duang L126680: Nanaya tracks right beside/slightly below victim while ascending so
                        // his overhead knife at t=0.50s meets the victim's chest cleanly without floating +1 m above them.
                        float desiredFootY = Mathf.Max(0.15f, victimFootY - 0.35f);
                        q2SlamStartFootY = desiredFootY;
                        visualOffsetY = desiredFootY - SampleSpellThrowThreeMinY(clipT);
                        hasVisualOffsetY = true;
                    }
                }
                else if (q2.Phase == NanayaQ2Phase.SlamRecover)
                {
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    if (!q2.LandPoseEmitted)
                    {
                        float expectedClipT = Mathf.Clamp(q2.Timer - q2.Hit2Time, 0f, 0.98f);
                        EnsureClipAtTime(e, unit, "spell_throw_three", expectedClipT, 1.00f, fallbackClip: "spell_five");
                        if (e.Clip == "spell_throw_three")
                        {
                            float clipT = e.Animation != null && e.Animation["spell_throw_three"] is AnimationState st
                                ? st.time : expectedClipT;
                            if (!hasQ2SlamStartFootY)
                            {
                                hasQ2SlamStartFootY = true;
                                if (q2SlamStartFootY < 0.5f)
                                    q2SlamStartFootY = Mathf.Max(0.5f, q2.VictimSlamStartHeight * WorldScale.MetersPerUnit - 0.35f);
                            }
                            float descentDur = Mathf.Max(0.06f, q2.LandPoseTime - q2.Hit3Time);
                            float u = Mathf.Clamp01((q2.Timer - q2.Hit3Time) / descentDur);
                            // Smooth gravity descent from aerial Hit 3 height down to 0.00m ground at LandPose (zero 4m teleport!).
                            float desiredFootY = q2SlamStartFootY * (1f - u * u);
                            visualOffsetY = desiredFootY - SampleSpellThrowThreeMinY(clipT);
                            hasVisualOffsetY = true;
                        }
                    }
                    else
                    {
                        hasQ2SlamStartFootY = false;
                        if (e.Clip != "spell_throw_two")
                            PlayClipAt(e, unit, "spell_throw_two", Mathf.Max(0f, q2.Timer - q2.LandPoseTime), 1.00f, 0.16f, 1.00f, 0.04f, fallbackClip: "spell_throw_six");
                    }
                }
            }
            else
            {
                slideDustAccum = 0f;
                slideDustCount = 0;
                hasQ2SlamStartFootY = false;
                RestoreVisualOffsetIfApplied(e);
                if (float.IsPositiveInfinity(e.ActionRemaining)
                    && (e.Clip == "spell_channel_one" || e.Clip == "spell_throw_three"))
                {
                    e.ActionRemaining = 0.04f;
                    e.PlayOutRate = -1f;
                }
            }

            if (e2 != null && e2.IsActive)
                acting = true;

            return acting;
        }

        public bool OnAbilityCue(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            Ability ab,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool hasOwnUnit,
            System.Numerics.Vector2 lastOwnUnitPos)
        {
            if (ab is NanayaQ2 q2)
            {
                HandleQ2Cue(owner, e, unit, q2, in ev, own, hidden, hasOwnUnit, lastOwnUnitPos);
                return true;
            }
            if (ab is NanayaE2 e2)
            {
                HandleE2Cue(owner, e, entryIndex, unit, e2, in ev, own, hidden, hasOwnUnit, lastOwnUnitPos);
                return true;
            }
            return false;
        }

        void HandleQ2Cue(
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            NanayaQ2 q2,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool hasOwnUnit,
            System.Numerics.Vector2 lastOwnUnitPos)
        {
            var fwd = FacingRot(unit);
            var fwdDir = fwd * Vector3.forward;
            var casterWorld = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var cueGround = ev.Position != default ? WorldScale.ToWorld(ev.Position) : casterWorld;
            bool victimIsLocal = hasOwnUnit && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 180f;

            switch (ev.SecondaryId)
            {
                case NanayaQ2.CueCastWindup:
                {
                    PlayClipAt(e, unit, "spell_six", 0f, 1.50f, 0.24f, -1f, 0.04f, fallbackClip: "spell_four");
                    if (!hidden)
                        UnitViews.PlaySound(e, SfxQ2Voice, 0.86f);
                    break;
                }

                case NanayaQ2.CueDashStart:
                {
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    PlayClipAt(e, unit, "spell_channel_one", 0f, 1.50f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "spell_four");
                    if (!hidden)
                    {
                        UnitViews.PlaySound(e, SfxDash, 0.72f);

                        // WC3 QY_Q2: vertical white-qiquan ring (90° pitch, scale 1.10) + cf2 behind (scale 0.80).
                        var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.30f,
                            casterWorld + Vector3.up * 0.90f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
                        ring?.SetUniformScale(0.77f);

                        var cf2 = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.32f,
                            casterWorld - fwdDir * 1.10f + Vector3.up * 0.70f, fwd, destroyImmediate: true);
                        cf2?.SetUniformScale(0.62f);
                    }
                    if (own) FollowCamera.Shake(0.45f, 0.06f);
                    break;
                }

                case NanayaQ2.CueHit1:
                {
                    StopQ2DashSlash(destroyImmediate: true);
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    PlayClipAt(e, unit, "spell_channel_one", 0f, 1.00f, 0.24f, -1f, 0.02f, fallbackClip: "spell_four");
                    if (!hidden)
                    {
                        var hitCenter = cueGround + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(SfxKickHit, hitCenter, unit.TimeScale, unit.Id, 0.84f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, hitCenter, fwd, destroyImmediate: true);
                        spark?.SetUniformScale(1.05f);
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(0.65f, 0.08f);
                    break;
                }

                case NanayaQ2.CueHit2:
                {
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    // [19] spell_throw_three (1.00s): plays seamlessly across Hit 2 upward kick (0.00s),
                    // aerial rise to +4.40m, and Hit 3 overhead downward slash (0.50s) through LandPose (0.78s).
                    PlayClipAt(e, unit, "spell_throw_three", 0f, 1.00f, 0.82f, -1f, 0.03f, fallbackClip: "spell_five");
                    if (!hidden)
                    {
                        var hitCenter = cueGround + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(SfxKickHit, hitCenter, unit.TimeScale, unit.Id, 0.88f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f, hitCenter, fwd, destroyImmediate: true);
                        spark?.SetUniformScale(1.12f);
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(0.80f, 0.08f);
                    break;
                }

                case NanayaQ2.CueHit3:
                {
                    // Keep [19] spell_throw_three flowing uninterrupted through its 0.50s downward blade strike.
                    if (!hidden)
                    {
                        float airMeters = Mathf.Max(0f, q2.VictimSlamStartHeight * WorldScale.MetersPerUnit);
                        var airBase = cueGround + Vector3.up * airMeters;
                        var airChest = airBase + Vector3.up * 0.85f;

                        owner.PlayPositionalSound(SfxHeavySlam, airChest, unit.TimeScale, unit.Id, 0.90f);
                        UnitViews.PlaySound(e, SfxQ2SlamVoice, 0.86f);

                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.38f, airChest, fwd, destroyImmediate: true);
                        spark?.SetUniformScale(1.22f);

                        // WC3 QY_Q2_Duang: 2x bbb.mdx at 45° pitch around aerial impact + downward coarse slash blue (220°).
                        var b1 = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.36f,
                            airBase + Vector3.up * 0.55f, fwd * Quaternion.Euler(45f, 0f, 0f), destroyImmediate: true);
                        b1?.SetUniformScale(0.94f);

                        var b2 = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.36f,
                            airBase + Vector3.up * 0.55f, fwd * Quaternion.Euler(45f, 90f, 0f), destroyImmediate: true);
                        b2?.SetUniformScale(0.94f);

                        var slamSlashRot = fwd * Quaternion.Euler(40f, 0f, 0f);
                        SpawnCrossedCoarseBlue(owner, unit, airChest - fwdDir * 0.55f + Vector3.up * 0.45f, slamSlashRot, 0.84f, 0.34f);
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(1.25f, 0.12f);
                    break;
                }

                case NanayaQ2.CueVictimSlamLand:
                {
                    if (!hidden)
                    {
                        var crater = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.80f,
                            cueGround + Vector3.up * 0.04f, Quaternion.identity, destroyImmediate: true);
                        crater?.SetUniformScale(0.90f);
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(0.60f, 0.07f);
                    break;
                }

                case NanayaQ2.CueLandPose:
                {
                    PlayClipAt(e, unit, "spell_throw_two", 0f, 1.00f, 0.16f, 1.00f, 0.05f, fallbackClip: "spell_throw_six");
                    if (!hidden)
                    {
                        var feet = casterWorld + Vector3.up * 0.05f;
                        var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.32f, feet, Quaternion.identity, destroyImmediate: true);
                        ring?.SetUniformScale(0.72f);

                        var stomp = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.72f, feet, Quaternion.identity, destroyImmediate: true);
                        stomp?.SetUniformScale(0.84f);

                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.32f, feet, Quaternion.identity, destroyImmediate: true);
                        burst?.SetUniformScale(0.86f);
                    }
                    break;
                }
            }
        }

        void HandleE2Cue(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            NanayaE2 e2,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool hasOwnUnit,
            System.Numerics.Vector2 lastOwnUnitPos)
        {
            var fwd = FacingRot(unit);
            var fwdDir = fwd * Vector3.forward;
            var casterWorld = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var cueGround = ev.Position != default ? WorldScale.ToWorld(ev.Position) : casterWorld;
            bool victimIsLocal = hasOwnUnit && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 180f;

            switch (ev.SecondaryId)
            {
                case NanayaE2.CueStart:
                {
                    PlayClipAt(e, unit, "spell_slam_three", 0f, 2.00f, 0.62f, -1f, 0.04f, fallbackClip: "attack_1");
                    if (!hidden)
                        UnitViews.PlaySound(e, SfxE2Voice, 0.88f);
                    break;
                }

                case NanayaE2.CueStrike1:
                {
                    if (!hidden)
                        SpawnE2HitImpact(owner, unit, cueGround, fwd, sparkScale: 1.08f, soundVol: 0.84f);
                    if (own || victimIsLocal) FollowCamera.Shake(0.85f, 0.08f);
                    break;
                }

                case NanayaE2.CueAfterimage1:
                {
                    if (!hidden)
                        SpawnFrozenAfterimage(owner, e, entryIndex, unit, "spell_slam_three", 0.32f, fallbackClip: "attack_1");
                    break;
                }

                case NanayaE2.CueStep2:
                {
                    PlayClipAt(e, unit, "spell_slam_four", 0f, 2.00f, 0.36f, -1f, 0.03f, fallbackClip: "attack_2");
                    break;
                }

                case NanayaE2.CueStrike2:
                {
                    if (!hidden)
                        SpawnE2HitImpact(owner, unit, cueGround, fwd, sparkScale: 1.12f, soundVol: 0.86f);
                    if (own || victimIsLocal) FollowCamera.Shake(0.90f, 0.08f);
                    break;
                }

                case NanayaE2.CueAfterimage2:
                {
                    if (!hidden)
                        SpawnFrozenAfterimage(owner, e, entryIndex, unit, "spell_slam_four", 0.32f, fallbackClip: "attack_2");
                    break;
                }

                case NanayaE2.CueStep3:
                {
                    PlayClipAt(e, unit, "spell_slam_five", 0f, 2.00f, 0.24f, 1.50f, 0.03f, fallbackClip: "attack_1");
                    if (!hidden)
                    {
                        var conePos = cueGround - fwdDir * 0.85f + Vector3.up * 0.72f;
                        var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.32f, conePos, fwd, destroyImmediate: true);
                        cone?.SetUniformScale(1.32f);
                    }
                    break;
                }

                case NanayaE2.CueStrike3:
                {
                    if (!hidden)
                    {
                        SpawnE2HitImpact(owner, unit, cueGround, fwd, sparkScale: 1.24f, soundVol: 0.92f);

                        // Exact WC3 QY_F2 L132480: magenta e_basicstrike_blue.mdx (RGBA 255,0,255),
                        // WC3 offset (-45u, +125u) * 0.0065 m/u = (-0.29m, +0.81m), pitch -12°, roll 25°, scale 2.65, 1.75x, 0.30s.
                        var slashPos = cueGround - fwdDir * 0.29f + Vector3.up * 0.81f;
                        var slashRot = fwd * Quaternion.Euler(-12f, 0f, 25f);
                        var arc = owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f, slashPos, slashRot, destroyImmediate: true);
                        if (arc != null)
                        {
                            arc.SetUniformScale(2.65f);
                            arc.SetTint(E2FinisherSlashTint);
                            arc.BindClock(unit.Id, 1.75f);
                            arc.TimeScale = 1.75f;
                            arc.SetSuppressParticles(true);
                        }
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(1.25f, 0.10f);
                    break;
                }
            }
        }

        static void SpawnE2HitImpact(UnitViews owner, Unit unit, Vector3 victimGround, Quaternion fwd, float sparkScale, float soundVol)
        {
            var hitCenter = victimGround + Vector3.up * 0.95f;
            owner.PlayPositionalSound(SfxBladeHit, hitCenter, unit.TimeScale, unit.Id, soundVol);

            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f, hitCenter, fwd, destroyImmediate: true);
            spark?.SetUniformScale(sparkScale);

            var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.50f, hitCenter, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
            pa1?.SetUniformScale(0.75f);
            var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.50f, hitCenter, fwd, destroyImmediate: true);
            pa2?.SetUniformScale(0.75f);
        }

        static void SpawnFrozenAfterimage(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            string preferredClip,
            float clipTime,
            string fallbackClip)
        {
            if (e.ModelPrefab == null || e.Transform == null) return;
            string clip = e.Animation != null && e.Animation[preferredClip] != null
                ? preferredClip
                : fallbackClip;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                e.Transform.position,
                e.Transform.rotation,
                clip,
                clipTime,
                ownerEntryIndex: entryIndex,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: 0.06f,
                startAlpha: 0.52f,
                fadeDelay: 0.06f,
                fadeDuration: 0.56f,
                tint: AfterimageTint,
                glow: AfterimageGlow,
                hideWithOwner: false);
        }

        static void SpawnCrossedCoarseBlue(UnitViews owner, Unit unit, Vector3 origin, Quaternion rot, float scale, float duration)
        {
            var beamOrigin = origin + (rot * Vector3.forward) * (CoarseBluePivotForwardMeters * scale);
            float upOffset = CoarseBlueCenterUpMeters * scale;

            var flat = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, duration, beamOrigin - (rot * Vector3.up) * upOffset, rot, destroyImmediate: true);
            flat?.SetUniformScale(scale);

            var rotCross = rot * Quaternion.Euler(0f, 0f, 90f);
            var cross = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, duration, beamOrigin - (rotCross * Vector3.up) * upOffset, rotCross, destroyImmediate: true);
            cross?.SetUniformScale(scale);
        }

        void StopQ2DashSlash(bool destroyImmediate)
        {
            if (q2DashSlashFx != null)
            {
                if (q2DashSlashFx.IsAlive)
                {
                    if (destroyImmediate) q2DashSlashFx.Destroy();
                    else q2DashSlashFx.Stop();
                }
                q2DashSlashFx = null;
            }
            if (q2DashSlashCrossFx != null)
            {
                if (q2DashSlashCrossFx.IsAlive)
                {
                    if (destroyImmediate) q2DashSlashCrossFx.Destroy();
                    else q2DashSlashCrossFx.Stop();
                }
                q2DashSlashCrossFx = null;
            }
        }

        static Quaternion FacingRot(Unit unit)
        {
            var f = unit.Facing;
            var dir = new Vector3(f.X, 0f, f.Y);
            return dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
        }

        static void EnsureClipAtTime(UnitViews.Entry e, Unit unit, string preferredClip, float expectedTime, float rate, string fallbackClip)
        {
            if (e.Animation == null) return;
            string clip = e.Animation[preferredClip] != null
                ? preferredClip
                : (!string.IsNullOrEmpty(fallbackClip) && e.Animation[fallbackClip] != null ? fallbackClip : null);
            if (clip == null) return;

            if (e.Clip == clip && e.Animation.IsPlaying(clip) && e.Animation[clip] is AnimationState st)
            {
                st.speed = rate * unit.TimeScale;
                if (Mathf.Abs(st.time - expectedTime) > 0.14f && st.length > expectedTime)
                {
                    st.time = expectedTime;
                    e.Bodygroups?.ApplyAt(st.clip, st.time);
                }
                e.ActionBaseRate = rate;
                e.ActionRemaining = float.PositiveInfinity;
                e.PlayOutRate = -1f;
                return;
            }
            PlayClipAt(e, unit, clip, expectedTime, rate, float.PositiveInfinity, -1f, 0.03f);
        }

        static void EnsureClipRunning(UnitViews.Entry e, Unit unit, string preferredClip, float rate, string fallbackClip)
        {
            if (e.Animation == null) return;
            string clip = e.Animation[preferredClip] != null
                ? preferredClip
                : (!string.IsNullOrEmpty(fallbackClip) && e.Animation[fallbackClip] != null ? fallbackClip : null);
            if (clip == null) return;

            if (e.Clip == clip && e.Animation.IsPlaying(clip) && e.Animation[clip] is AnimationState st)
            {
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
                e.ActionRemaining = float.PositiveInfinity;
                e.PlayOutRate = -1f;
                return;
            }
            PlayClipAt(e, unit, clip, 0f, rate, float.PositiveInfinity, -1f, 0.04f);
        }

        static void PlayClipAt(
            UnitViews.Entry e,
            Unit unit,
            string preferredClip,
            float startTime,
            float rate,
            float holdSeconds,
            float playOutRate,
            float fadeIn,
            string fallbackClip = null)
        {
            if (e.Animation == null) return;
            string clip = e.Animation[preferredClip] != null ? preferredClip
                : (!string.IsNullOrEmpty(fallbackClip) && e.Animation[fallbackClip] != null ? fallbackClip : null);
            if (clip == null) return;

            if (fadeIn <= 0.001f)
            {
                e.PlayOutRate = -1f;
                e.ActionIgnoresStun = false;
                e.ActionIgnoresInterrupt = false;
                e.Animation.Play(clip, PlayMode.StopAll);
                if (e.Animation[clip] is AnimationState state)
                {
                    state.speed = rate * unit.TimeScale;
                    state.time = (startTime > 0f && clip == preferredClip && state.length > startTime) ? startTime : 0f;
                    e.Bodygroups?.ApplyAt(state.clip, state.time);
                }
                e.Animation.Sample();
                e.Clip = clip;
                e.ActionBaseRate = rate;
                e.ActionRemaining = holdSeconds;
                e.PlayOutRate = playOutRate;
                return;
            }

            if (UnitViews.PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale, fadeIn))
            {
                if (startTime > 0f && clip == preferredClip && e.Animation[clip] is AnimationState state && state.length > startTime)
                {
                    state.time = startTime;
                    e.Bodygroups?.ApplyAt(state.clip, state.time);
                }
                e.ActionBaseRate = rate;
                e.ActionRemaining = holdSeconds;
                e.PlayOutRate = playOutRate;
            }
        }
    }
}
