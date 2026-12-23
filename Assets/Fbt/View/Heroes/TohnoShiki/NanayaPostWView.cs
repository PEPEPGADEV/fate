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
        // Lossless 48 kHz Remake TohnoEX voice lines for Satsujinki Nanaya stance.
        const string SfxSajuQ2Voice = TohnoShikiAudio.SajuNanayaQ3;
        const string SfxSajuQ2SlamVoice = TohnoShikiAudio.SajuNanayaWPass;
        const string SfxSajuE2Voice = TohnoShikiAudio.SajuNanayaE2;
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxKickHit = "TohnoShiki/YY-D1";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxBladeHit = "TohnoShiki/YY-W2";

        // Exact WC3 QY_F2 L132480 RGBA(255, 0, 255, 255) magenta arc & white translucent afterimages.
        static readonly Color E2FinisherSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);
        static readonly Color AfterimageTint = Color.white;
        static readonly Color AfterimageGlow = new Color(0.28f, 0.32f, 0.42f, 1f);

        // Measured qiye1.fbx [19] spell_throw_three baked mesh foot height (BakeMesh minY in meters) at 16 evenly spaced times [0.00..0.98s].
        // Used to keep Nanaya level with the launched victim during AirFollow and arc him smoothly to 0.00m before spell_throw_two.
        static readonly float[] SpellThrowThreeMinY =
        {
            0.20f, 0.64f, 1.12f, 2.13f, 2.29f, 2.35f, 2.30f, 2.24f,
            2.76f, 3.53f, 3.43f, 3.28f, 3.09f, 2.90f, 2.65f, 2.07f,
        };

        // Measured tohno_saju.fbx spell_channel_one baked mesh foot height (BakeMesh minY in meters) at 16 evenly spaced times [0.45..1.85s].
        // 100% upright launch -> aerial apex slam (1.30s on Hit3, 2.59m) -> grounded crouch landing (1.78s on LandPose, -0.06m) -> stand_ready.
        const float SajuQ2AirStart = 0.45f;
        const float SajuQ2AirRate = 1.70f;
        const float SajuQ2AirMaxT = 1.85f;
        static readonly float[] SajuSpellChannelOneMinY =
        {
            0.00f, -0.03f, 1.11f, 1.26f, 1.23f, 1.20f, 1.42f, 2.37f,
            2.56f, 2.59f, 2.57f, 2.50f, 1.87f, 0.07f, -0.06f, -0.03f,
        };

        static bool IsSajuModel(Animation anim) => anim != null && anim["spell_zhaiyanzhao"] != null;

        VfxPlayer.Effect q2DashSlashFx;
        bool q2DashSlashSpawned;
        float slideDustAccum;
        int slideDustCount;
        float q2SlamStartFootY;
        bool hasQ2SlamStartFootY;

        // Procedural vertical compensation applied to the skeleton root bone in OnLateUpdate
        // so e.Transform, ground selection ring, and UnitBars HP bar stay cleanly grounded.
        bool hasVisualOffsetY;
        bool appliedVisualOffset;
        Transform offsetRootBone;
        Vector3 offsetBasePos;
        float visualOffsetY;

        public void Reset(bool destroyImmediate, UnitViews.Entry e = null)
        {
            StopQ2DashSlash(destroyImmediate);
            q2DashSlashSpawned = false;
            slideDustAccum = 0f;
            slideDustCount = 0;
            q2SlamStartFootY = 0f;
            hasQ2SlamStartFootY = false;
            hasVisualOffsetY = false;
            visualOffsetY = 0f;
            RestoreVisualOffsetIfApplied(e);
            offsetRootBone = null;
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
            var bone = ResolveSkeletonRootBone(e);
            if (bone == null)
            {
                appliedVisualOffset = false;
                return;
            }
            offsetRootBone = bone;
            offsetBasePos = bone.localPosition;
            bone.position = bone.position + Vector3.up * visualOffsetY;
            appliedVisualOffset = true;
        }

        void RestoreVisualOffsetIfApplied(UnitViews.Entry e)
        {
            if (!appliedVisualOffset) return;
            appliedVisualOffset = false;
            if (offsetRootBone != null)
                offsetRootBone.localPosition = offsetBasePos;
        }

        Transform ResolveSkeletonRootBone(UnitViews.Entry e)
        {
            if (offsetRootBone != null && offsetRootBone.IsChildOf(e.Transform))
                return offsetRootBone;
            return FindSkeletonRootBone(e);
        }

        internal static Transform FindSkeletonRootBone(UnitViews.Entry e)
        {
            if (e == null || e.Transform == null) return null;
            var ringTr = e.Ring != null ? e.Ring.transform : null;
            for (int i = 0; i < e.Transform.childCount; i++)
            {
                var c = e.Transform.GetChild(i);
                if (c == ringTr) continue;
                if (c.childCount > 0 && c.GetComponent<Renderer>() == null)
                    return c;
            }
            return null;
        }

        static float SampleSpellThrowThreeMinY(float clipTime)
        {
            float idxF = Mathf.Clamp(clipTime / 0.98f, 0f, 1f) * (SpellThrowThreeMinY.Length - 1);
            int i0 = Mathf.FloorToInt(idxF);
            int i1 = Mathf.Min(i0 + 1, SpellThrowThreeMinY.Length - 1);
            return Mathf.Lerp(SpellThrowThreeMinY[i0], SpellThrowThreeMinY[i1], idxF - i0);
        }

        static float SampleSajuSpellChannelOneMinY(float clipTime)
        {
            float span = SajuQ2AirMaxT - SajuQ2AirStart;
            float idxF = Mathf.Clamp((clipTime - SajuQ2AirStart) / span, 0f, 1f) * (SajuSpellChannelOneMinY.Length - 1);
            int i0 = Mathf.FloorToInt(idxF);
            int i1 = Mathf.Min(i0 + 1, SajuSpellChannelOneMinY.Length - 1);
            return Mathf.Lerp(SajuSpellChannelOneMinY[i0], SajuSpellChannelOneMinY[i1], idxF - i0);
        }

        public bool Step(UnitViews owner, UnitViews.Entry e, Simulation drawnWorld, Unit unit, bool hidden, float dt)
        {
            RestoreVisualOffsetIfApplied(e);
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
                // Exact WC3 QY_Q2 L126280-126303 & L126173-126182: single coarse slash blue.mdx (Birth 0.40s NonLooping,
                // spawned once per dash without re-looping) following caster at (+75u fwd, +5u right, +135u Z),
                // dummy2 idx 6 (+9.6° UP = Unity Euler(-9.6f, 0, 0)), scale 0.74. No pivot shift (GEOS centered at X=0).
                var fwd = FacingRot(unit);
                var casterPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                var slashRot = fwd * Quaternion.Euler(-9.6f, 0f, 0f);
                var slashPos = casterPos + fwd * new Vector3(0.0325f, 0f, 0.4875f) + Vector3.up * 0.8775f;

                if (!q2DashSlashSpawned)
                {
                    q2DashSlashSpawned = true;
                    q2DashSlashFx = VfxPlayer.Play(MdxCoarseBlue, slashPos, slashRot);
                    if (q2DashSlashFx != null)
                    {
                        q2DashSlashFx.Scale = 0.74f;
                        q2DashSlashFx.BindClock(unit.Id);
                    }
                }
                else if (q2DashSlashFx != null && q2DashSlashFx.IsAlive)
                {
                    q2DashSlashFx.SetControlPoint(0, slashPos, slashRot);
                }
            }
            else
            {
                StopQ2DashSlash(destroyImmediate: true);
                q2DashSlashSpawned = false;
            }

            bool saju = IsSajuModel(e.Animation);
            if (q2 != null && q2.IsActive)
            {
                acting = true;
                if (q2.Phase == NanayaQ2Phase.Dash)
                {
                    hasQ2SlamStartFootY = false;
                    if (saju)
                        EnsureClipRunning(e, unit, "spell_zhanji", 0.75f, fallbackClip: "spell_four", startTime: 0.30f);
                    else
                        EnsureClipRunning(e, unit, "spell_channel_one", 1.50f, fallbackClip: "spell_four");
                }
                else if (q2.Phase == NanayaQ2Phase.Hit1Slide)
                {
                    hasQ2SlamStartFootY = false;
                    if (saju)
                        EnsureClipRunning(e, unit, "spell_zhanji", 0.65f, fallbackClip: "spell_four", startTime: 0.45f);
                    else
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
                                var vPos = WorldScale.ToWorld(victim.Position);
                                var dust = owner.SpawnTimed(MdxSlideDust, unit, -1, null, 0.75f, vPos, Quaternion.identity, destroyImmediate: false);
                                if (dust != null)
                                {
                                    dust.Scale = 1.00f;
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
                    string airClip = saju ? "spell_channel_one" : "spell_throw_three";
                    float airStart = saju ? SajuQ2AirStart : 0f;
                    float airRate = saju ? SajuQ2AirRate : 1.00f;
                    float airMaxT = saju ? SajuQ2AirMaxT : 0.98f;
                    float expectedClipT = Mathf.Clamp(airStart + (q2.Timer - q2.Hit2Time) * airRate, airStart, airMaxT);
                    EnsureClipAtTime(e, unit, airClip, expectedClipT, airRate, fallbackClip: "spell_five");

                    if (e.Clip == airClip)
                    {
                        float clipT = e.Animation != null && e.Animation[airClip] is AnimationState st
                            ? st.time : expectedClipT;
                        var victim = drawnWorld?.GetUnit(q2.TargetId);
                        float victimFootY = victim != null ? drawnWorld.UnitHeight(victim) * WorldScale.MetersPerUnit : 0f;
                        // WC3 QY_Q2_Duang L126680: track right beside/slightly below victim while ascending so
                        // the overhead knife at Hit3 meets the victim's chest cleanly without floating +1 m above them.
                        float desiredFootY = Mathf.Max(0.05f, victimFootY - 0.35f);
                        q2SlamStartFootY = desiredFootY;
                        float bakedY = saju ? SampleSajuSpellChannelOneMinY(clipT) : SampleSpellThrowThreeMinY(clipT);
                        visualOffsetY = desiredFootY - bakedY;
                        hasVisualOffsetY = true;
                    }
                }
                else if (q2.Phase == NanayaQ2Phase.SlamRecover)
                {
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    if (!q2.LandPoseEmitted)
                    {
                        string airClip = saju ? "spell_channel_one" : "spell_throw_three";
                        float airStart = saju ? SajuQ2AirStart : 0f;
                        float airRate = saju ? SajuQ2AirRate : 1.00f;
                        float airMaxT = saju ? SajuQ2AirMaxT : 0.98f;
                        float expectedClipT = Mathf.Clamp(airStart + (q2.Timer - q2.Hit2Time) * airRate, airStart, airMaxT);
                        EnsureClipAtTime(e, unit, airClip, expectedClipT, airRate, fallbackClip: "spell_five");
                        if (e.Clip == airClip)
                        {
                            float clipT = e.Animation != null && e.Animation[airClip] is AnimationState st
                                ? st.time : expectedClipT;
                            if (!hasQ2SlamStartFootY)
                            {
                                hasQ2SlamStartFootY = true;
                                if (q2SlamStartFootY < 0.5f)
                                    q2SlamStartFootY = Mathf.Max(0.5f, q2.VictimSlamStartHeight * WorldScale.MetersPerUnit - 0.35f);
                            }
                            float descentDur = Mathf.Max(0.06f, q2.LandPoseTime - q2.Hit3Time) * airRate;
                            float clipHit3 = airStart + Mathf.Max(0f, q2.Hit3Time - q2.Hit2Time) * airRate;
                            float u = Mathf.Clamp01((clipT - clipHit3) / descentDur);
                            // Smooth gravity descent driven by continuous clipT (zero 60Hz/180Hz beat) down to 0.00m at LandPose.
                            float desiredFootY = q2SlamStartFootY * (1f - u * u);
                            float bakedY = saju ? SampleSajuSpellChannelOneMinY(clipT) : SampleSpellThrowThreeMinY(clipT);
                            visualOffsetY = desiredFootY - bakedY;
                            hasVisualOffsetY = true;
                        }
                    }
                    else
                    {
                        hasQ2SlamStartFootY = false;
                        hasVisualOffsetY = false;
                        visualOffsetY = 0f;
                        if (saju)
                        {
                            if (e.Clip != "spell_channel_one" || (e.Animation != null && !e.Animation.IsPlaying("spell_channel_one")))
                                PlayClipAt(e, unit, "spell_channel_one", 1.78f + Mathf.Max(0f, q2.Timer - q2.LandPoseTime) * 1.45f, 1.45f, 0.14f, 1.45f, 0f);
                        }
                        else if (e.Clip != "spell_throw_two")
                        {
                            // Zero-fade snap avoids CrossFade blending bone04_2 (+4.1m in spell_throw_three) without offset!
                            PlayClipAt(e, unit, "spell_throw_two", Mathf.Max(0f, q2.Timer - q2.LandPoseTime), 1.00f, 0.16f, 1.00f, 0f, fallbackClip: "spell_throw_six");
                        }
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
                    && (e.Clip == "spell_channel_one" || e.Clip == "spell_throw_three" || e.Clip == "spell_zhanji"))
                {
                    e.ActionRemaining = 0.04f;
                    e.PlayOutRate = -1f;
                }
            }

            if (e2 != null && e2.IsActive)
            {
                acting = true;
                if (saju)
                {
                    if (e2.Stage < 3)
                        EnsureClipAtTime(e, unit, "spell_slam_one", Mathf.Clamp(e2.Timer * 1.11f, 0f, 0.66f), 1.11f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                    else if (e2.Stage < 6)
                        EnsureClipAtTime(e, unit, "spell_slam_three", Mathf.Clamp((e2.Timer - e2.Step2Time) * 1.65f, 0f, 0.99f), 1.65f, fallbackClip: "attack_2", wrap: WrapMode.ClampForever);
                    else
                        EnsureClipAtTime(e, unit, "spell_slam_two", Mathf.Clamp(0.22f + (e2.Timer - e2.Step3Time) * 1.85f, 0.22f, 0.99f), 1.85f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                }
                else
                {
                    if (e2.Stage < 3)
                        EnsureClipAtTime(e, unit, "spell_slam_three", Mathf.Clamp(e2.Timer * 2.00f, 0f, 0.99f), 2.00f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                    else if (e2.Stage < 6)
                        EnsureClipAtTime(e, unit, "spell_slam_four", Mathf.Clamp((e2.Timer - e2.Step2Time) * 2.00f, 0f, 0.49f), 2.00f, fallbackClip: "attack_2", wrap: WrapMode.ClampForever);
                    else
                        EnsureClipAtTime(e, unit, "spell_slam_five", Mathf.Clamp((e2.Timer - e2.Step3Time) * 2.00f, 0f, 0.69f), 2.00f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                }
            }
            else if (float.IsPositiveInfinity(e.ActionRemaining)
                && (e.Clip == "spell_slam_three" || e.Clip == "spell_slam_four" || e.Clip == "spell_slam_five"
                    || e.Clip == "spell_slam_one" || e.Clip == "spell_slam_two"))
            {
                if (e.Animation != null && e.Animation[e.Clip] is AnimationState finSt)
                    finSt.wrapMode = WrapMode.Once;
                e.ActionRemaining = 0.08f;
                e.PlayOutRate = 1.40f;
            }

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

            bool saju = IsSajuModel(e.Animation);
            bool isSajuUnit = TohnoShikiD.IsSatsujinki(unit);
            switch (ev.SecondaryId)
            {
                case NanayaQ2.CueCastWindup:
                {
                    if (saju)
                        PlayClipAt(e, unit, "spell_throw_three", 0.72f, 1.25f, 0.24f, -1f, 0.04f, fallbackClip: "spell_four");
                    else
                        PlayClipAt(e, unit, "spell_six", 0f, 1.50f, 0.24f, -1f, 0.04f, fallbackClip: "spell_four");
                    if (!hidden)
                        UnitViews.PlaySound(e, isSajuUnit ? SfxSajuQ2Voice : SfxQ2Voice, 0.86f);
                    break;
                }

                case NanayaQ2.CueDashStart:
                {
                    StopQ2DashSlash(destroyImmediate: true);
                    q2DashSlashSpawned = false;
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    if (saju)
                        PlayClipAt(e, unit, "spell_zhanji", 0.30f, 0.75f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "spell_four");
                    else
                        PlayClipAt(e, unit, "spell_channel_one", 0f, 1.50f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "spell_four");
                    if (!hidden)
                    {
                        UnitViews.PlaySound(e, SfxDash, 0.72f);

                        // Exact WC3 QY_Q2 L126202-126221: vertical white-qiquan (+100u=+0.65m, -90°, scale 1.10)
                        // + CF2.MDX behind (-150u=-0.975m, Z=0 since verts sit at +0.66m, scale 0.80).
                        var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.45f,
                            casterWorld + Vector3.up * 0.65f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: false);
                        if (ring != null) ring.Scale = 1.10f;

                        var cf2 = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.32f,
                            casterWorld - fwdDir * 0.975f, fwd, destroyImmediate: false);
                        if (cf2 != null) cf2.Scale = 0.80f;
                    }
                    break;
                }

                case NanayaQ2.CueHit1:
                {
                    StopQ2DashSlash(destroyImmediate: true);
                    q2DashSlashSpawned = false;
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    if (saju)
                        EnsureClipRunning(e, unit, "spell_zhanji", 0.65f, fallbackClip: "spell_four", startTime: 0.45f);
                    else
                        PlayClipAt(e, unit, "spell_channel_one", 0f, 1.00f, 0.24f, -1f, 0.02f, fallbackClip: "spell_four");
                    if (!hidden)
                    {
                        var hitCenter = cueGround + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(SfxKickHit, hitCenter, unit.TimeScale, unit.Id, 0.84f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.45f, hitCenter, fwd, destroyImmediate: false);
                        if (spark != null) spark.Scale = 1.00f;
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(0.65f, 0.10f);
                    break;
                }

                case NanayaQ2.CueHit2:
                {
                    slideDustAccum = 0f;
                    slideDustCount = 0;
                    if (saju)
                        // tohno_saju spell_channel_one (2.333s @ 1.70x from 0.45s): 100% upright upward launch,
                        // hits overhead slam apex at 1.30s (Hit3), and lands grounded in crouch at 1.78s (LandPose).
                        PlayClipAt(e, unit, "spell_channel_one", SajuQ2AirStart, SajuQ2AirRate, 0.82f, -1f, 0.03f, fallbackClip: "spell_five");
                    else
                        // qiye1 [19] spell_throw_three (1.00s): plays seamlessly across Hit 2 upward kick (0.00s),
                        // aerial rise to +4.40m, and Hit 3 overhead downward slash (0.50s) through LandPose (0.78s).
                        PlayClipAt(e, unit, "spell_throw_three", 0f, 1.00f, 0.82f, -1f, 0.03f, fallbackClip: "spell_five");
                    if (!hidden)
                    {
                        var hitCenter = cueGround + Vector3.up * 0.95f;
                        owner.PlayPositionalSound(SfxKickHit, hitCenter, unit.TimeScale, unit.Id, 0.88f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.45f, hitCenter, fwd, destroyImmediate: false);
                        if (spark != null) spark.Scale = 1.00f;
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(0.75f, 0.16f);
                    break;
                }

                case NanayaQ2.CueHit3:
                {
                    // Keep spell_throw_one / spell_throw_three flowing uninterrupted through its downward blade strike.
                    if (!hidden)
                    {
                        float airMeters = Mathf.Max(0f, q2.VictimSlamStartHeight * WorldScale.MetersPerUnit);
                        var airBase = cueGround + Vector3.up * airMeters;
                        var airChest = airBase + Vector3.up * 0.85f;

                        owner.PlayPositionalSound(SfxHeavySlam, airChest, unit.TimeScale, unit.Id, 0.90f);
                        UnitViews.PlaySound(e, isSajuUnit ? SfxSajuQ2SlamVoice : SfxQ2SlamVoice, 0.86f);

                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.48f, airChest, fwd, destroyImmediate: false);
                        if (spark != null) spark.Scale = 1.00f;

                        // Exact WC3 QY_Q2_Duang L126723-126734: 2x bbb.mdx stacked identically on the same e01F dummy
                        // at (victim - 5u fwd, victimZ - 5u), dummy2 idx 31 (+45.3° UP = Unity Euler(-45f, 0, 0)), scale 0.94.
                        var burstPos = airBase - fwdDir * 0.0325f - Vector3.up * 0.0325f;
                        var burstRot = fwd * Quaternion.Euler(-45f, 0f, 0f);
                        var b1 = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, burstPos, burstRot, destroyImmediate: true);
                        if (b1 != null) b1.Scale = 0.94f;
                        var b2 = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, burstPos, burstRot, destroyImmediate: true);
                        if (b2 != null) b2.Scale = 0.94f;

                        // Exact WC3 QY_Q2_Duang L126736-126758: single coarse slash blue.mdx centered on victim
                        // at (victim - 20u fwd, victimZ + 10u), facing -fwd + dummy2 idx 151 (+216.7°) = fwd * Euler(+36.7f, 0, 180f),
                        // scale 0.84, zero pivot shift (GEOS already centered at X=0).
                        var slashPos = airBase - fwdDir * 0.13f + Vector3.up * 0.065f;
                        var slashRot = fwd * Quaternion.Euler(36.7f, 0f, 180f);
                        var slamSlash = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, 0.42f, slashPos, slashRot, destroyImmediate: false);
                        if (slamSlash != null) slamSlash.Scale = 0.84f;
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(1.25f, 0.24f);
                    break;
                }

                case NanayaQ2.CueVictimSlamLand:
                {
                    if (!hidden)
                    {
                        var crater = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.86f,
                            cueGround, Quaternion.identity, destroyImmediate: false);
                        if (crater != null) crater.Scale = 1.00f;
                    }
                    break;
                }

                case NanayaQ2.CueLandPose:
                {
                    // Clear aerial bone compensation immediately and transition cleanly into grounded landing crouch.
                    hasQ2SlamStartFootY = false;
                    hasVisualOffsetY = false;
                    visualOffsetY = 0f;
                    if (saju)
                    {
                        if (e.Clip == "spell_channel_one" && e.Animation != null && e.Animation["spell_channel_one"] is AnimationState landSt)
                        {
                            if (landSt.time < 1.75f) landSt.time = 1.78f;
                            landSt.wrapMode = WrapMode.Once;
                            landSt.speed = 1.45f * unit.TimeScale;
                            e.ActionBaseRate = 1.45f;
                            e.ActionRemaining = 0.14f;
                            e.PlayOutRate = 1.45f;
                        }
                        else
                        {
                            PlayClipAt(e, unit, "spell_channel_one", 1.78f, 1.45f, 0.14f, 1.45f, 0f);
                        }
                    }
                    else
                    {
                        PlayClipAt(e, unit, "spell_throw_two", 0f, 1.00f, 0.16f, 1.00f, 0f, fallbackClip: "spell_throw_six");
                    }
                    if (!hidden)
                    {
                        // Exact WC3 QY_Q2_Duang L126542-126569: white-qiquan (+5u=+0.0325m, scale 0.89),
                        // fuzzystomp (Z=0, scale 1.15), bbb (Z=0, scale 1.15, BHwe 0.30s).
                        var feet = WorldScale.ToWorld(unit.Position);
                        var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.48f, feet + Vector3.up * 0.0325f, Quaternion.identity, destroyImmediate: false);
                        if (ring != null) ring.Scale = 0.89f;

                        var stomp = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.86f, feet, Quaternion.identity, destroyImmediate: false);
                        if (stomp != null) stomp.Scale = 1.15f;

                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, feet, Quaternion.identity, destroyImmediate: true);
                        if (burst != null) burst.Scale = 1.15f;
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

            bool saju = IsSajuModel(e.Animation);
            bool isSajuUnit = TohnoShikiD.IsSatsujinki(unit);
            switch (ev.SecondaryId)
            {
                case NanayaE2.CueStart:
                {
                    if (saju)
                        PlayClipAt(e, unit, "spell_slam_one", 0f, 1.11f, float.PositiveInfinity, -1f, 0.04f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                    else
                        PlayClipAt(e, unit, "spell_slam_three", 0f, 2.00f, float.PositiveInfinity, -1f, 0.04f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                    if (!hidden)
                        UnitViews.PlaySound(e, isSajuUnit ? SfxSajuE2Voice : SfxE2Voice, 0.88f);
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
                    {
                        if (saju)
                            SpawnFrozenAfterimage(owner, e, entryIndex, unit, cueGround, fwd, "spell_slam_one", 0.58f, fallbackClip: "attack_1");
                        else
                            SpawnFrozenAfterimage(owner, e, entryIndex, unit, cueGround, fwd, "spell_slam_three", 0.32f, fallbackClip: "attack_1");
                    }
                    break;
                }

                case NanayaE2.CueStep2:
                {
                    if (saju)
                        PlayClipAt(e, unit, "spell_slam_three", 0f, 1.65f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "attack_2", wrap: WrapMode.ClampForever);
                    else
                        PlayClipAt(e, unit, "spell_slam_four", 0f, 2.00f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "attack_2", wrap: WrapMode.ClampForever);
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
                    {
                        if (saju)
                            SpawnFrozenAfterimage(owner, e, entryIndex, unit, cueGround, fwd, "spell_slam_three", 0.42f, fallbackClip: "attack_2");
                        else
                            SpawnFrozenAfterimage(owner, e, entryIndex, unit, cueGround, fwd, "spell_slam_four", 0.32f, fallbackClip: "attack_2");
                    }
                    break;
                }

                case NanayaE2.CueStep3:
                {
                    if (saju)
                        PlayClipAt(e, unit, "spell_slam_two", 0.22f, 1.85f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                    else
                        PlayClipAt(e, unit, "spell_slam_five", 0f, 2.00f, float.PositiveInfinity, -1f, 0.03f, fallbackClip: "attack_1", wrap: WrapMode.ClampForever);
                    if (!hidden)
                    {
                        var conePos = cueGround - fwdDir * 0.85f + Vector3.up * 0.72f;
                        var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.32f, conePos, fwd, destroyImmediate: true);
                        if (cone != null) cone.Scale = 1.32f;
                    }
                    break;
                }

                case NanayaE2.CueStrike3:
                {
                    if (!hidden)
                    {
                        SpawnE2HitImpact(owner, unit, cueGround, fwd, sparkScale: 1.24f, soundVol: 0.92f);

                        // Exact WC3 QY_F2 L132330-L132339: flat horizontal magenta e_basicstrike_blue.mdx (RGBA 255,0,255),
                        // WC3 offset (-45u, +125u) * 0.0065 m/u = (-0.29m, +0.81m), scale 2.65, TimeScale 1.75, 0.30s.
                        var slashPos = cueGround - fwdDir * 0.29f + Vector3.up * 0.81f;
                        var arc = owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f, slashPos, fwd, destroyImmediate: true);
                        if (arc != null)
                        {
                            arc.Scale = 2.65f;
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
            if (spark != null) spark.Scale = sparkScale;

            var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.50f, hitCenter, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
            if (pa1 != null) pa1.Scale = 0.75f;
            var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.50f, hitCenter, fwd, destroyImmediate: true);
            if (pa2 != null) pa2.Scale = 0.75f;
        }

        static void SpawnFrozenAfterimage(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            Vector3 worldPos,
            Quaternion worldRot,
            string preferredClip,
            float clipTime,
            string fallbackClip)
        {
            if (e.ModelPrefab == null) return;
            string clip = e.Animation != null && e.Animation[preferredClip] != null
                ? preferredClip
                : fallbackClip;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                worldPos,
                worldRot,
                clip,
                clipTime,
                ownerEntryIndex: entryIndex,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: 0.06f,
                startAlpha: 0.56f,
                fadeDelay: 0.06f,
                fadeDuration: 0.56f,
                tint: AfterimageTint,
                glow: AfterimageGlow,
                hideWithOwner: false);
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
        }

        static Quaternion FacingRot(Unit unit)
        {
            var f = unit.Facing;
            var dir = new Vector3(f.X, 0f, f.Y);
            return dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
        }

        static void EnsureClipAtTime(UnitViews.Entry e, Unit unit, string preferredClip, float expectedTime, float rate, string fallbackClip, WrapMode wrap = WrapMode.Default)
        {
            if (e.Animation == null) return;
            string clip = e.Animation[preferredClip] != null
                ? preferredClip
                : (!string.IsNullOrEmpty(fallbackClip) && e.Animation[fallbackClip] != null ? fallbackClip : null);
            if (clip == null) return;

            if (e.Clip == clip && e.Animation.IsPlaying(clip) && e.Animation[clip] is AnimationState st)
            {
                if (wrap != WrapMode.Default)
                    st.wrapMode = wrap;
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
            PlayClipAt(e, unit, clip, expectedTime, rate, float.PositiveInfinity, -1f, 0.03f, wrap: wrap);
        }

        static void EnsureClipRunning(
            UnitViews.Entry e,
            Unit unit,
            string preferredClip,
            float rate,
            string fallbackClip,
            float startTime = 0f,
            WrapMode wrap = WrapMode.Default)
        {
            if (e.Animation == null) return;
            string clip = e.Animation[preferredClip] != null
                ? preferredClip
                : (!string.IsNullOrEmpty(fallbackClip) && e.Animation[fallbackClip] != null ? fallbackClip : null);
            if (clip == null) return;

            if (e.Clip == clip && e.Animation.IsPlaying(clip) && e.Animation[clip] is AnimationState st)
            {
                if (wrap != WrapMode.Default)
                    st.wrapMode = wrap;
                if (startTime > 0f && st.time < startTime - 0.05f && st.length > startTime)
                {
                    st.time = startTime;
                    e.Bodygroups?.ApplyAt(st.clip, st.time);
                }
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
                e.ActionRemaining = float.PositiveInfinity;
                e.PlayOutRate = -1f;
                return;
            }
            TohnoShikiLoadoutView.PlayClipAt(e, unit, clip, startTime, rate, float.PositiveInfinity, -1f, 0.04f, wrap: wrap);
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
            string fallbackClip = null,
            WrapMode wrap = WrapMode.Default) =>
            TohnoShikiLoadoutView.PlayClipAt(e, unit, preferredClip, startTime, rate, holdSeconds, playOutRate, fadeIn, fallbackClip, wrap);
    }
}
