using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation hook for Tohno Shiki across both stances (Tohno &amp; Nanaya), strictly faithful
    /// to <c>H:\jo_fbt\war3map.j</c> (<c>YY_Q/W/D/T/F</c> and <c>QY_Q/W/D</c>) VFX, SFX, and
    /// <c>Toono shiki2.mdx</c> / <c>qiye1.mdx</c> animation sequences with calibrated scales/offsets.
    /// </summary>
    internal sealed class TohnoShikiLoadoutView : UnitViews.IUnitLoadoutView
    {
        // Authentic jo_fbt WC3 MDX paths ONLY (verified in war3map.j & UnitUI.slk — zero invented VFX)
        const string MdxSlashArc = "war3mapimported/e_basicstrike_blue.mdx"; // UnitUI.slk e01H (YY_Q_Duang & QY_D_Duang)
        const string MdxTohnoFlurry = "war3mapimported/shikindg.mdx";        // YY_W
        const string MdxNanayaFlurry = "war3mapimported/shikindg2.mdx";      // QY_D Wave 2
        const string MdxCoarseBlue = "war3mapimported/coarse slash blue.mdx";// YY_D & YY_T
        const string MdxIceSpiral = "war3mapimported/ice2.mdx";              // YY_D & YY_T
        const string MdxKickBurst = "war3mapimported/k3.mdx";                // YY_Q dash launch
        const string MdxAirQi = "war3mapimported/qi1.mdx";                   // YY_Q & QY_W throw
        const string MdxAirRing = "war3mapimported/white-qiquan.mdx";        // QY_Q / QY_W / QY_D dash launch
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";        // QY_Q & QY_W PassDash
        const string MdxDashCone = "war3mapimported/cf2.mdx";                // QY_W PassDash & QY_D dash
        const string MdxBurst = "war3mapimported/bbb.mdx";                   // YY_T / YY_F / QY_W land
        const string MdxCastCircle = "war3mapimported/sprint_cast_base.mdx"; // YY_F windup
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";    // YY_F 17-Split
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";              // YY_Q/W/D/T/F & QY_D hit sparks
        const string MdxCutBlue = "war3mapimported/re1.mdx";                 // YY_Q & YY_W hit
        const string MdxCutViolet = "war3mapimported/re211.mdx";             // QY_Q hit ONLY (L125968)
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";      // YY_T ground impact
        const string MdxLaunchDirt = "war3mapimported/nitu.mdx";             // YY_D launch
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx"; // QY_Q hit (L125934)
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";// QY_Q hit (L125945)
        const string MdxPassHitFlash = "war3mapimported/hero_skeletonking_n2s_e_sta12r.mdx"; // QY_W2_Duang4 (L127579)
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";      // QY_W knife projectile
        const string MdxBloodBurst = "abilities/spells/other/stampede/stampedemissiledeath.mdx"; // QY_Q & QY_W hit

        // Authentic jo_fbt Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/)
        const string SfxSlashCut = "TohnoShiki/214-KJ";
        const string SfxFlurryHit = "TohnoShiki/YY-W2";
        const string SfxLaunchStrike = "TohnoShiki/YY-D1";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxRCutTick = "TohnoShiki/YY-F1";
        const string SfxRWindup = "TohnoShiki/YY-F2";
        const string SfxRFinish = "TohnoShiki/YY-F3";
        const string SfxRHitFlash = "TohnoShiki/YY-F4";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        const string SfxNanayaPass = "TohnoShiki/QY-W2";

        // Subtle WC3 afterimage tones (no permanent body aura)
        static readonly Color TohnoGhostTint = new Color(0.92f, 0.96f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.14f, 0.24f, 0.42f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.90f, 0.92f, 0.98f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.16f, 0.20f, 0.34f, 1f);

        const float KnifeHeightMeters = 1.05f;
        // Measured slash_sb3.mdx visible beam midpoint along local +Y at scale=1.0 (1.40..3.30 m @ 2.75 -> 0.855 m/scale).
        const float DimensionSlashPivotY = 0.855f;

        struct KnifeVisual
        {
            public Transform Anchor;
            public VfxPlayer.Effect KnifeFx;
            public Vector3 LastPos;
        }

        readonly Dictionary<int, KnifeVisual> activeKnives = new Dictionary<int, KnifeVisual>(2);
        readonly List<int> staleKnives = new List<int>(2);

        VfxPlayer.Effect tohnoWFlurryFx;
        VfxPlayer.Effect nanayaEFlurryFx;

        bool afterimagesPrewarmed;
        int wSoundTick;
        int rSlashCounter;
        float ghostTimer;
        bool wasDashActive;
        int lastDashAbilityIndex = -1;
        bool hasOwnUnit;
        System.Numerics.Vector2 lastOwnUnitPos;

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive)
        {
            if (resetActive)
            {
                wSoundTick = 0;
                rSlashCounter = 0;
                ghostTimer = 0f;
                wasDashActive = false;
                lastDashAbilityIndex = -1;
                hasOwnUnit = false;
                ClearKnives(spawnEndBurst: false, null, null);
                StopFlurryLoops(destroyImmediate: true);
            }
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            wSoundTick = 0;
            rSlashCounter = 0;
            ghostTimer = 0f;
            wasDashActive = false;
            lastDashAbilityIndex = -1;
            hasOwnUnit = false;
            ClearKnives(spawnEndBurst: false, owner, null);
            StopFlurryLoops(destroyImmediate: true);
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || unit == null || !unit.IsAlive || (uint)abilityIndex >= (uint)unit.Abilities.Count)
                return;

            var ab = unit.Abilities[abilityIndex];
            if (ab is TohnoShikiE eAb)
            {
                // Exact jo_fbt YY_D [11] spell_channel_one: coil (0.00 -> 0.38 s) right into launch uppercut.
                PlayClipAt(e, unit, "spell_channel_one", 0f, 2.40f, eAb.CastTimeFor(unit) + 0.04f, -1f, 0.02f);
            }
        }

        public void OnCastExecute(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (unit == null || !unit.IsAlive || (uint)abilityIndex >= (uint)unit.Abilities.Count)
                return;

            var ab = unit.Abilities[abilityIndex];
            var fwd = FacingRot(unit);
            var pos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);

            // YY_Q (L53438..L53464): freeze [1] attack at t=0.28s (0.16 * 1.75) during dash + k3.mdx + qi1.mdx!
            if (ab is TohnoShikiQ && unit.Dash != null)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "attack", 0.28f);
                    UnitViews.PlaySound(e, SfxDash, 0.55f);
                    var back = pos - fwd * Vector3.forward * 0.40f;
                    var k3 = owner.SpawnTimed(MdxKickBurst, unit, -1, null, 0.34f, back + Vector3.up * 0.45f, fwd);
                    k3?.SetUniformScale(0.70f);
                    var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.34f, pos + Vector3.up * 0.75f, fwd * Quaternion.Euler(-90f, 0f, 0f));
                    qi?.SetUniformScale(0.45f);
                    SpawnGhost(owner, e, unit, "attack", 0.28f, TohnoGhostTint, TohnoGhostGlow, 0.38f, 0.22f);
                }
                ghostTimer = 0.065f;
                return;
            }

            // YY_W (L54125): [6] spell_two @ 1.00x rapid knife flurry!
            if (ab is TohnoShikiW && !hidden)
            {
                wSoundTick = 0;
                PlayClipAt(e, unit, "spell_two", 0f, 1.00f, float.PositiveInfinity, -1f, 0.02f);
                return;
            }

            // QY_Q (L125656..L125751): [8] spell_four frozen cleanly at 0.28s dash lunge + white-qiquan + chongfeng2!
            if (ab is NanayaQ && unit.Dash != null)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "spell_four", 0.28f);
                    UnitViews.PlaySound(e, SfxDash, 0.78f);
                    SpawnNanayaDashLaunch(owner, unit, pos, fwd, withSonicCone: true, withDashCone: false, scale: 0.92f);
                    SpawnGhost(owner, e, unit, "spell_four", 0.28f, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                }
                ghostTimer = 0.060f;
                return;
            }

            // QY_D (L127907..L128017): [7] spell_three frozen at 0.34s (0.18 * 1.90) dash crouch + white-qiquan + CF2!
            if (ab is NanayaE && unit.Dash != null)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "spell_three", 0.34f);
                    UnitViews.PlaySound(e, SfxDash, 0.78f);
                    SpawnNanayaDashLaunch(owner, unit, pos, fwd, withSonicCone: false, withDashCone: true, scale: 0.90f);
                    SpawnGhost(owner, e, unit, "spell_three", 0.34f, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                }
                ghostTimer = 0.060f;
            }
        }

        public bool StepHeroView(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit,
            Unit ownUnit,
            float unitSpeed)
        {
            if (unit == null)
                return false;

            hasOwnUnit = ownUnit != null && ownUnit.IsAlive;
            if (hasOwnUnit)
                lastOwnUnitPos = ownUnit.Position;

            if (!afterimagesPrewarmed && e.ModelPrefab != null)
            {
                afterimagesPrewarmed = true;
                owner.PrewarmAfterimageSlots(e.ModelPrefab, 12);
            }

            UpdateNanayaKnives(owner, drawnWorld, unit, e);

            if (!unit.IsAlive)
            {
                wasDashActive = false;
                lastDashAbilityIndex = -1;
                StopFlurryLoops(destroyImmediate: false);
                return false;
            }

            float dt = Time.deltaTime * unit.TimeScale;
            if (ghostTimer > 0f) ghostTimer = Mathf.Max(0f, ghostTimer - dt);

            bool acting = false;

            bool dashNow = unit.Dash != null;
            int dashIdx = dashNow ? unit.Dash.AbilityIndex : -1;
            if (wasDashActive && !dashNow && lastDashAbilityIndex >= 0 && lastDashAbilityIndex < unit.Abilities.Count)
            {
                var endedAb = unit.Abilities[lastDashAbilityIndex];
                if (endedAb is NanayaQ && !hidden && !unit.IsStunned)
                {
                    // Sleek low kneeling brake recovery from crouched pass-through into stand_alternate (never snaps stiffly upright).
                    PlayClipAt(e, unit, "spell_four_alternate", 0.62f, 1.35f, 0.36f, -1f, 0.02f);
                }
                else if ((endedAb is TohnoShikiQ || endedAb is NanayaQ || endedAb is NanayaW || endedAb is NanayaE)
                    && float.IsPositiveInfinity(e.ActionRemaining))
                {
                    e.ActionRemaining = 0.06f;
                    e.PlayOutRate = -1f;
                }
            }
            wasDashActive = dashNow;
            lastDashAbilityIndex = dashIdx;

            var fwd = FacingRot(unit);
            var casterPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);

            // Active dash pose supervision & afterimages (strictly matching jo_fbt TimeScale=0 freeze poses)
            if (dashNow && (uint)dashIdx < (uint)unit.Abilities.Count)
            {
                var dashAb = unit.Abilities[dashIdx];
                if (dashAb is TohnoShikiQ)
                {
                    acting = true;
                    EnsureFrozenPose(e, unit, "attack", 0.28f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.065f;
                        SpawnCurrentPoseGhost(owner, e, unit, entryIndex, TohnoGhostTint, TohnoGhostGlow, 0.36f, 0.22f);
                    }
                }
                else if (dashAb is NanayaQ nq)
                {
                    acting = true;
                    // Keep crouched dash lunge through BOTH homing dash and pass-through (exact QY_Q_Duang — never stands upright mid-pass!).
                    EnsureFrozenPose(e, unit, "spell_four", 0.28f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = nq.PassThroughActive ? 0.045f : 0.065f;
                        SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                    }
                }
                else if (dashAb is NanayaW nw)
                {
                    acting = true;
                    if (nw.Phase == NanayaWPhase.Backflip)
                    {
                        EnsureLoopingOrHeldClip(e, unit, "spell_channel_two", 0.04f, 2.55f);
                        if (!hidden && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.065f;
                            SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.42f, 0.26f);
                        }
                    }
                    else if (nw.Phase == NanayaWPhase.PassDash)
                    {
                        EnsureLoopingOrHeldClip(e, unit, "attack_alternate", 0.30f, 1.85f);
                        if (!hidden && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.050f;
                            SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.48f, 0.24f);
                        }
                    }
                }
                else if (dashAb is NanayaE)
                {
                    acting = true;
                    EnsureFrozenPose(e, unit, "spell_three", 0.34f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.065f;
                        SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                    }
                }
            }

            // Tohno W (YY_W): authentic ShikinDG.mdx at WC3 scale 2.25 & near-feet anchor (+0.05 m fwd/up),
            // matching hit_forward_offset=115, hit_radius=160 1:1.
            var tw = TohnoShikiW.Of(unit);
            bool twFlurryActive = tw != null && tw.Active;
            var twFxPos = casterPos + fwd * Vector3.forward * 0.05f + Vector3.up * 0.05f;
            UnitViews.SyncLoopEffect(ref tohnoWFlurryFx, !hidden && twFlurryActive && tw.SlashesDone < tw.SlashCount,
                MdxTohnoFlurry, unit.Id, twFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.SetUniformScale(2.25f));
            if (twFlurryActive)
            {
                acting = true;
                if (tw.SlashesDone < tw.SlashCount)
                    EnsureLoopingOrHeldClip(e, unit, "spell_two", 0f, 1.00f);
            }

            // Tohno E: keep animation uninterrupted across WaitingPeak, AirWindup, Slamming, and normal Falling.
            if (TohnoShikiE.Of(unit) is TohnoShikiE te && te.Phase != TohnoEPhase.None)
            {
                if (!(te.Phase == TohnoEPhase.Falling && te.InterruptedFall))
                    acting = true;
            }

            // Tohno R (exact jo_fbt YY_F 'E01E' sequence):
            //   Windup   -> [20] birth @ 0.50x + white ghosts (L58284, L58144)
            //   Leaping  -> [33] spell_three_alternate @ 1.00x + white ghosts (L58175, L58198)
            //   Slashing -> [35] spell_ready_alternate @ 1.00x (L57844)
            if (TohnoShikiR.Of(unit) is TohnoShikiR tr && tr.Phase != TohnoRPhase.None)
            {
                acting = true;
                if (tr.Phase == TohnoRPhase.Windup)
                {
                    EnsureLoopingOrHeldClip(e, unit, "birth", 0f, 0.50f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.095f;
                        SpawnCurrentPoseGhost(owner, e, unit, entryIndex, TohnoGhostTint, TohnoGhostGlow, 0.34f, 0.26f);
                    }
                }
                else if (tr.Phase == TohnoRPhase.Leaping)
                {
                    EnsureLoopingOrHeldClip(e, unit, "spell_three_alternate", 0f, 1.00f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.110f;
                        SpawnCurrentPoseGhost(owner, e, unit, entryIndex, TohnoGhostTint, TohnoGhostGlow, 0.48f, 0.32f);
                    }
                }
                else if (tr.Phase == TohnoRPhase.Slashing)
                {
                    EnsureLoopingOrHeldClip(e, unit, "spell_ready_alternate", 0f, 1.00f);
                }
            }

            // Nanaya W StalkPause: coiled knife-draw windup ("замах") behind stunned victim (attack_alternate 0.00 -> 0.30 s @ 0.88x)
            if (NanayaW.Of(unit) is NanayaW nwActive && nwActive.Phase == NanayaWPhase.StalkPause)
            {
                acting = true;
                EnsureLoopingOrHeldClip(e, unit, "attack_alternate", 0f, 0.88f);
            }

            // Nanaya E (QY_D Wave 2): authentic ShikinDG2.mdx at WC3 scale 2.25 & near-feet anchor (+0.05 m fwd/up),
            // with exact QY_D [7] spell_three continuing smoothly from Wave 1 (0.52..1.16 s).
            var ne = NanayaE.Of(unit);
            bool neWave2 = ne != null && ne.Phase == NanayaEPhase.Wave2Slide;
            var neFxPos = casterPos + fwd * Vector3.forward * 0.05f + Vector3.up * 0.05f;
            UnitViews.SyncLoopEffect(ref nanayaEFlurryFx, !hidden && neWave2 && ne.Wave2HitsDone < ne.Wave2HitCount,
                MdxNanayaFlurry, unit.Id, neFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.SetUniformScale(2.25f));
            if (ne != null && ne.Phase != NanayaEPhase.None && ne.Phase != NanayaEPhase.Dash)
            {
                acting = true;
                if (neWave2)
                {
                    if (ne.Wave2HitsDone < ne.Wave2HitCount)
                        EnsureLoopingOrHeldClip(e, unit, "spell_three", 0.53f, 1.10f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.11f;
                        SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.40f, 0.22f);
                    }
                }
            }

            return acting;
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null || !unit.IsAlive) return;
            if ((uint)ev.AbilityIndex >= (uint)unit.Abilities.Count) return;

            var ab = unit.Abilities[ev.AbilityIndex];
            var fwd = FacingRot(unit);
            var casterWorld = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var cueWorld = ev.Position != default ? WorldScale.ToWorld(ev.Position) : casterWorld;

            // --- D: Stance Swap (glasses OFF/ON via stand_alternate, YY-EXG sound, clean crisp flash) ---
            if (ab is TohnoShikiD)
            {
                if (!hidden)
                {
                    UnitViews.PlaySound(e, SfxFlash, 0.65f);
                    var ring = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.26f, casterWorld + Vector3.up * 0.08f, fwd);
                    ring?.SetUniformScale(0.45f);
                    if (e.Animation != null && e.ActionRemaining <= 0f && unit.Dash == null && unit.Casting == null)
                    {
                        string nextIdle = ResolveIdleClip(null, unit, e.Animation);
                        if (nextIdle != null)
                            UnitViews.PlayFromStart(e, nextIdle, unit.TimeScale, unit.TimeScale, 0.08f);
                    }
                }
                if (own) FollowCamera.Shake(0.35f, 0.05f);
                return;
            }

            // --- Tohno Q (exact jo_fbt YY_Q_Duang: unfreeze [1] attack from 0.28s @ 2.60x -> ONE fast crisp slash,
            //     clean e_basicstrike_blue crescent @ 2.0x with PRE2 dust suppressed + QQQQQ + re1 + 214-KJ) ---
            if (ab is TohnoShikiQ)
            {
                if (ev.SecondaryId == TohnoShikiQ.CueSlash)
                {
                    if (!hidden)
                    {
                        PlayClipAt(e, unit, "attack", 0.28f, 2.60f, 0.32f, -1f, 0.01f);
                        SpawnCleanSlashArc(owner, unit, casterWorld, fwd, 2.25f);
                        UnitViews.PlaySound(e, SfxSlashCut, 0.75f);
                    }
                    if (own) FollowCamera.Shake(1.20f, 0.09f);
                }
                else if (ev.SecondaryId == TohnoShikiQ.CueHit)
                {
                    if (!hidden)
                    {
                        var hitPos = cueWorld + Vector3.up * 0.95f;
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, hitPos, fwd);
                        spark?.SetUniformScale(0.90f);
                        var cut = owner.SpawnTimed(MdxCutBlue, unit, -1, null, 0.32f, hitPos, fwd);
                        cut?.SetUniformScale(1.15f);
                    }
                    if (own) FollowCamera.Shake(1.65f, 0.10f);
                }
                return;
            }

            // --- Tohno W (exact jo_fbt YY_W: [6] spell_two @ 1.00x + ShikinDG 2.25 + QQQQQ/re1 on hits ONLY,
            //     clean throttled YY-W2 audio + returns directly to stand on finish) ---
            if (ab is TohnoShikiW)
            {
                if (ev.SecondaryId == TohnoShikiW.CueSlash)
                {
                    int t = wSoundTick++;
                    if (!hidden)
                    {
                        EnsureLoopingOrHeldClip(e, unit, "spell_two", 0f, 1.00f);
                        if ((t & 1) == 0)
                        {
                            float pitch = 0.96f + ((t >> 1) % 3) * 0.05f;
                            owner.PlayPositionalSound(SfxFlurryHit, cueWorld + Vector3.up * 0.95f, unit.TimeScale, unit.Id, 0.50f, pitchScale: pitch);
                        }
                    }
                    if (own) FollowCamera.Shake(0.45f, 0.04f);
                }
                else if (ev.SecondaryId == TohnoShikiW.CueFinalSlash)
                {
                    if (!hidden)
                    {
                        e.ActionRemaining = 0.08f;
                        e.PlayOutRate = -1f;
                        UnitViews.PlaySound(e, SfxSlashCut, 0.65f);
                    }
                    if (own) FollowCamera.Shake(1.30f, 0.08f);
                }
                else if (ev.SecondaryId == TohnoShikiW.CueHit)
                {
                    if (!hidden)
                    {
                        var hitPos = cueWorld + Vector3.up * 0.95f;
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.30f, hitPos, fwd);
                        spark?.SetUniformScale(0.75f);
                        var cut = owner.SpawnTimed(MdxCutBlue, unit, -1, null, 0.28f, hitPos, fwd * Quaternion.Euler(0f, 0f, (wSoundTick & 1) == 0 ? -25f : 25f));
                        cut?.SetUniformScale(0.95f);
                    }
                }
                return;
            }

            // --- Tohno E (exact working YY_D + YY_T staging: [11] spell_channel_one launch -> [17] spell_channel_four
            //     aerial flip & slam + correctly pitched coarse slash blue & ice2 + nitu + QQQQQ + bbb + fuzzystomp!) ---
            if (ab is TohnoShikiE)
            {
                if (ev.SecondaryId == TohnoShikiE.CueLaunch)
                {
                    if (!hidden)
                    {
                        PlayClipAt(e, unit, "spell_channel_one", 0.38f, 1.35f, 0.32f, -1f, 0.02f);
                        var backPos = casterWorld - fwd * Vector3.forward * 0.30f;
                        var dirt = owner.SpawnTimed(MdxLaunchDirt, unit, -1, null, 0.70f, backPos, fwd);
                        dirt?.SetUniformScale(0.75f);
                        var slashUp = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, 0.38f, cueWorld + Vector3.up * 0.85f, fwd * Quaternion.Euler(-45f, 0f, 0f));
                        slashUp?.SetUniformScale(0.45f);
                        var spiral = owner.SpawnTimed(MdxIceSpiral, unit, -1, null, 0.50f, cueWorld + Vector3.up * 0.85f, fwd * Quaternion.Euler(-35f, 0f, 0f));
                        spiral?.SetUniformScale(0.70f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, cueWorld + Vector3.up * 0.95f, fwd);
                        spark?.SetUniformScale(0.72f);
                        owner.PlayPositionalSound(SfxLaunchStrike, cueWorld, unit.TimeScale, unit.Id, 0.85f);
                    }
                    if (own) FollowCamera.Shake(1.75f, 0.11f);
                }
                else if (ev.SecondaryId == TohnoShikiE.CueAirLeap)
                {
                    if (!hidden)
                    {
                        SpawnGhost(owner, e, unit, "spell_channel_one", 0.72f, TohnoGhostTint, TohnoGhostGlow, 0.45f, 0.28f);
                        PlayClipAt(e, unit, "spell_channel_four", 0.68f, 1.90f, 0.24f, -1f, 0.02f);
                        var ring = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.32f, casterWorld + Vector3.up * 0.10f, fwd);
                        ring?.SetUniformScale(0.55f);
                        UnitViews.PlaySound(e, SfxDash, 0.50f);
                    }
                }
                else if (ev.SecondaryId == TohnoShikiE.CueSlam)
                {
                    if (!hidden)
                    {
                        PlayClipAt(e, unit, "spell_channel_four", 1.14f, 1.85f, 0.39f, -1f, 0.01f);
                        var airHitPos = new Vector3(cueWorld.x, Mathf.Max(cueWorld.y + 1.15f, casterWorld.y + 0.55f), cueWorld.z);
                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.38f, airHitPos, fwd);
                        burst?.SetUniformScale(0.65f);
                        var slashDown = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, 0.36f, airHitPos, fwd * Quaternion.Euler(50f, 0f, 0f));
                        slashDown?.SetUniformScale(0.45f);
                        var spiral = owner.SpawnTimed(MdxIceSpiral, unit, -1, null, 0.44f, airHitPos, fwd * Quaternion.Euler(45f, 0f, 0f));
                        spiral?.SetUniformScale(0.68f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, airHitPos, fwd);
                        spark?.SetUniformScale(0.78f);
                        owner.PlayPositionalSound(SfxHeavySlam, airHitPos, unit.TimeScale, unit.Id, 0.90f);
                    }
                    if (own) FollowCamera.Shake(2.5f, 0.15f);
                }
                else if (ev.SecondaryId == TohnoShikiE.CueGroundImpact)
                {
                    if (!hidden)
                    {
                        var ground = cueWorld + Vector3.up * 0.08f;
                        var crater = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.85f, ground, Quaternion.identity);
                        crater?.SetUniformScale(0.85f);
                        var shock = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.45f, ground, Quaternion.identity);
                        shock?.SetUniformScale(0.75f);
                        owner.PlayPositionalSound(SfxHeavySlam, ground, unit.TimeScale, unit.Id, 0.42f, pitchScale: 0.78f);
                    }
                    if (own) FollowCamera.Shake(2.1f, 0.15f);
                }
                return;
            }

            // --- Tohno R (1:1 jo_fbt YY_F 'E01E' 17-Split:
            //     [20] birth @ 0.50x + sprint_cast_base 2.50 + YY-F2 ->
            //     silent slow-mo [33] spell_three_alternate @ 1.00x leap + ghosts ->
            //     white screen flash + YY-F4 + [35] spell_ready_alternate + bbb 1.15 at caster feet + QQQQQ ->
            //     17 x 0.02s centered slash_sb3 + QQQQQ + YY-F1 -> YY-F3 shatter!
            //     Miss -> [34] spell_four_alternate @ 2.00x + bbb 1.15, silent!) ---
            if (ab is TohnoShikiR)
            {
                switch (ev.SecondaryId)
                {
                    case TohnoShikiR.CueWindup:
                        rSlashCounter = 0;
                        ghostTimer = 0.095f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "birth", 0f, 0.50f, 0.68f, -1f, 0.03f);
                            var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.50f, casterWorld + Vector3.up * 0.08f, fwd);
                            circle?.SetUniformScale(2.50f);
                            UnitViews.PlaySound(e, SfxRWindup, 0.90f);
                        }
                        if (own) FollowCamera.Shake(0.85f, 0.14f);
                        break;

                    case TohnoShikiR.CueLeap:
                        ghostTimer = 0.10f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_three_alternate", 0f, 1.00f, 1.70f, -1f, 0.03f);
                        }
                        break;

                    case TohnoShikiR.CueHitLand:
                        rSlashCounter = 0;
                        {
                            bool victimIsLocal = hasOwnUnit
                                && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 360f;
                            if (own || victimIsLocal)
                                GameHud.TriggerScreenFlash(new Color(1f, 1f, 1f, 0.86f), new Color(1f, 1f, 1f, 0f), 0.14f);
                        }
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_ready_alternate", 0f, 1.00f, 0.60f, -1f, 0.02f);
                            var landBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.95f, casterWorld + Vector3.up * 0.08f, fwd);
                            landBurst?.SetUniformScale(1.15f);
                            var hitSpark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.40f, cueWorld + Vector3.up * 0.95f, fwd);
                            hitSpark?.SetUniformScale(1.10f);
                            UnitViews.PlaySound(e, SfxRHitFlash, 0.78f);
                        }
                        if (own) FollowCamera.Shake(2.6f, 0.16f);
                        break;

                    case TohnoShikiR.CueSlashTick:
                        rSlashCounter++;
                        if (!hidden)
                        {
                            float angle = rSlashCounter * 137.5f * Mathf.Deg2Rad;
                            float radial = ((rSlashCounter * 37) % 100) * 0.0048f;
                            float h = 0.60f + ((rSlashCounter * 53) % 100) * 0.0080f;
                            var targetCenter = cueWorld + new Vector3(Mathf.Cos(angle) * radial, h, Mathf.Sin(angle) * radial);
                            var cutRot = Quaternion.Euler(
                                (rSlashCounter * 71) % 150 - 75f,
                                (rSlashCounter * 113) % 360f,
                                (rSlashCounter * 47) % 140 - 70f);
                            float cutScale = 0.95f + (rSlashCounter % 3) * 0.10f;
                            SpawnDimensionSlash(owner, unit, targetCenter, cutRot, cutScale, 0.30f);

                            if ((rSlashCounter & 1) == 1)
                            {
                                var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.26f,
                                    cueWorld + new Vector3(Mathf.Cos(angle) * (radial * 0.35f), 0.95f, Mathf.Sin(angle) * (radial * 0.35f)), cutRot);
                                spark?.SetUniformScale(0.65f);
                            }

                            // Play YY-F1.wav on 4 cleanly spaced beats (~0.10 s apart) so the 0.53 s clip never clips/stacks.
                            if (rSlashCounter == 1 || rSlashCounter == 6 || rSlashCounter == 11 || rSlashCounter == 15)
                            {
                                float pitch = 0.96f + (rSlashCounter / 17f) * 0.18f;
                                owner.PlayPositionalSound(SfxRCutTick, targetCenter, unit.TimeScale, unit.Id, 0.42f, pitchScale: pitch);
                            }
                        }
                        if (own && (rSlashCounter % 3 == 1))
                            FollowCamera.Shake(0.85f, 0.05f);
                        break;

                    case TohnoShikiR.CueFinish:
                        if (!hidden)
                        {
                            e.ActionRemaining = 0.22f;
                            e.PlayOutRate = -1f;
                            owner.PlayPositionalSound(SfxRFinish, cueWorld + Vector3.up * 0.95f, unit.TimeScale, unit.Id, 0.86f);
                        }
                        if (own) FollowCamera.Shake(2.2f, 0.14f);
                        break;

                    case TohnoShikiR.CueMissLand:
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_four_alternate", 0f, 2.00f, 0.54f, -1f, 0.02f);
                            var missBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.85f, casterWorld + Vector3.up * 0.08f, fwd);
                            missBurst?.SetUniformScale(1.15f);
                        }
                        if (own) FollowCamera.Shake(0.80f, 0.07f);
                        break;
                }
                return;
            }

            // --- Nanaya Q (exact jo_fbt QY_Q_Duang: keep crouched spell_four through pass-through,
            //     PhantomAssassin_C1 + PhantomAssassin_C3A + StampedeMissileDeath + re211 + YY-W2) ---
            if (ab is NanayaQ && ev.SecondaryId == NanayaQ.CueHit)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "spell_four", 0.28f);
                    var hitPos = cueWorld + Vector3.up * 0.95f;
                    var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.55f, hitPos, fwd * Quaternion.Euler(0f, -90f, 0f));
                    pa1?.SetUniformScale(1.15f);
                    var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.55f, hitPos, fwd);
                    pa2?.SetUniformScale(1.05f);
                    var blood = owner.SpawnTimed(MdxBloodBurst, unit, -1, null, 0.55f, hitPos, fwd);
                    blood?.SetUniformScale(0.85f);
                    var cut = owner.SpawnTimed(MdxCutViolet, unit, -1, null, 0.32f, hitPos, fwd);
                    cut?.SetUniformScale(1.15f);
                    owner.PlayPositionalSound(SfxFlurryHit, hitPos, unit.TimeScale, unit.Id, 0.82f);
                }
                if (own) FollowCamera.Shake(1.9f, 0.12f);
                return;
            }

            // --- Nanaya W (exact jo_fbt QY_W + QY_W2_Duang + QY_W2_Duang4:
            //     readable backflip spell_channel_two + qi1 + shiki knive -> teleport with attack_1 windup ("замах")
            //     + bbb + Stampede -> attack_1 pass dash + white-qiquan + chongfeng2 + CF2 -> hero_skeletonking_n2s_e_sta12r) ---
            if (ab is NanayaW)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaW.CueBackflip:
                        ghostTimer = 0.055f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_channel_two", 0.04f, 2.55f, 0.38f, -1f, 0.02f);
                            var ring = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, casterWorld + Vector3.up * 0.10f, fwd);
                            ring?.SetUniformScale(0.65f);
                            UnitViews.PlaySound(e, SfxDash, 0.72f);
                            SpawnGhost(owner, e, unit, "spell_channel_two", 0.14f, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.26f);
                        }
                        break;

                    case NanayaW.CueThrowKnife:
                        if (!hidden)
                        {
                            var throwPos = casterWorld + Vector3.up * KnifeHeightMeters + fwd * Vector3.forward * 0.45f;
                            var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.28f, throwPos, fwd * Quaternion.Euler(-60f, 0f, 0f));
                            qi?.SetUniformScale(0.42f);
                            owner.PlayPositionalSound(SfxKnifeThrow, throwPos, unit.TimeScale, unit.Id, 0.82f);
                        }
                        break;

                    case NanayaW.CueTeleport:
                        if (!hidden)
                        {
                            // Coiled knife-draw windup ("замах") behind the stunned target across the 0.34 s StalkPause!
                            PlayClipAt(e, unit, "attack_alternate", 0f, 0.88f, 0.38f, -1f, 0.02f);
                            var arriveFx = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.32f, casterWorld + Vector3.up * 0.08f, fwd);
                            arriveFx?.SetUniformScale(0.60f);
                            var targetPos = casterWorld + fwd * Vector3.forward * 1.35f + Vector3.up * 0.95f;
                            var blood = owner.SpawnTimed(MdxBloodBurst, unit, -1, null, 0.50f, targetPos, fwd);
                            blood?.SetUniformScale(0.85f);
                            UnitViews.PlaySound(e, SfxFlash, 0.76f);
                        }
                        if (own) FollowCamera.Shake(1.10f, 0.08f);
                        break;

                    case NanayaW.CuePassDash:
                        ghostTimer = 0.045f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "attack_alternate", 0.30f, 1.85f, 0.42f, -1f, 0.01f);
                            SpawnNanayaDashLaunch(owner, unit, casterWorld, fwd, withSonicCone: true, withDashCone: true, scale: 0.95f);
                            UnitViews.PlaySound(e, SfxNanayaPass, 0.82f);
                        }
                        if (own) FollowCamera.Shake(1.65f, 0.11f);
                        break;

                    case NanayaW.CuePassHit:
                        if (!hidden)
                        {
                            var hitPos = cueWorld + Vector3.up * 0.95f;
                            var flash = owner.SpawnTimed(MdxPassHitFlash, unit, -1, null, 0.48f, hitPos, fwd);
                            flash?.SetUniformScale(0.95f);
                            owner.PlayPositionalSound(SfxSlashCut, hitPos, unit.TimeScale, unit.Id, 0.82f);
                        }
                        if (own) FollowCamera.Shake(2.2f, 0.14f);
                        break;
                }
                return;
            }

            // --- Nanaya E (exact jo_fbt QY_D + QY_D_Duang:
            //     [7] spell_three dash frozen -> Wave 1 clean e_basicstrike_blue @ 2.0x (no PRE2 speckles) + 214-KJ ->
            //     Wave 2 slide spell_three + ShikinDG2 2.25 + QQQQQ + throttled YY-W2) ---
            if (ab is NanayaE)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaE.CueWave1:
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_three", 0.36f, 0.85f, 0.22f, -1f, 0.01f);
                            SpawnCleanSlashArc(owner, unit, casterWorld, fwd, 2.25f);
                            UnitViews.PlaySound(e, SfxSlashCut, 0.78f);
                        }
                        if (own) FollowCamera.Shake(1.60f, 0.10f);
                        break;

                    case NanayaE.CueWave2Start:
                        wSoundTick = 0;
                        ghostTimer = 0.08f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_three", 0.53f, 1.10f, 0.58f, -1f, 0.01f);
                            var cone = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.34f, casterWorld - fwd * Vector3.forward * 0.35f + Vector3.up * 0.55f, fwd);
                            cone?.SetUniformScale(0.35f);
                            UnitViews.PlaySound(e, SfxDash, 0.48f);
                        }
                        break;

                    case NanayaE.CueWave2Tick:
                    {
                        int t = wSoundTick++;
                        if (!hidden)
                        {
                            EnsureLoopingOrHeldClip(e, unit, "spell_three", 0.53f, 1.10f);
                            if ((t & 1) == 0)
                            {
                                float pitch = 1.00f + ((t >> 1) % 3) * 0.05f;
                                owner.PlayPositionalSound(SfxFlurryHit, cueWorld + Vector3.up * 0.95f, unit.TimeScale, unit.Id, 0.50f, pitchScale: pitch);
                            }
                        }
                        if (own) FollowCamera.Shake(0.55f, 0.04f);
                        break;
                    }

                    case NanayaE.CueWave2Finish:
                        if (!hidden)
                        {
                            e.ActionRemaining = 0.10f;
                            e.PlayOutRate = -1f;
                            UnitViews.PlaySound(e, SfxSlashCut, 0.68f);
                        }
                        if (own) FollowCamera.Shake(1.7f, 0.11f);
                        break;

                    case NanayaE.CueHit:
                        if (!hidden)
                        {
                            var hitPos = cueWorld + Vector3.up * 0.95f;
                            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.30f, hitPos, fwd);
                            spark?.SetUniformScale(0.80f);
                        }
                        break;
                }
            }
        }

        static void SpawnCleanSlashArc(UnitViews owner, Unit unit, Vector3 casterWorld, Quaternion fwd, float scale)
        {
            // Authentic jo_fbt e01H (e_basicstrike_blue.mdx) at WC3 2.0x playback & hard 0.30 s lifetime,
            // with PRE2 cyan sand dust suppressed so only the crisp 3-layer sweeping crescent renders!
            var slashPos = casterWorld + fwd * Vector3.forward * 0.80f + Vector3.up * 0.72f;
            var arc = owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f, slashPos, fwd, destroyImmediate: true);
            if (arc != null)
            {
                arc.SetUniformScale(scale);
                arc.BindClock(unit.Id, 2.0f);
                arc.TimeScale = 2.0f;
                arc.SetSuppressParticles(true);
            }
        }

        static void SpawnDimensionSlash(UnitViews owner, Unit unit, Vector3 worldCenter, Quaternion rot, float scale, float duration)
        {
            var origin = worldCenter - rot * Vector3.up * (DimensionSlashPivotY * scale);
            var fx = owner.SpawnTimed(MdxDimensionSlash, unit, -1, null, duration, origin, rot);
            fx?.SetUniformScale(scale);
        }

        static void SpawnNanayaDashLaunch(
            UnitViews owner,
            Unit unit,
            Vector3 pos,
            Quaternion fwd,
            bool withSonicCone,
            bool withDashCone,
            float scale)
        {
            var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.34f, pos + Vector3.up * 0.85f, fwd * Quaternion.Euler(-90f, 0f, 0f));
            ring?.SetUniformScale(0.70f * scale);

            var back = pos - fwd * Vector3.forward * 0.40f + Vector3.up * 0.65f;
            if (withSonicCone)
            {
                var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.36f, back, fwd);
                cone?.SetUniformScale(0.85f * scale);
            }
            if (withDashCone)
            {
                var cf2 = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.34f, back, fwd);
                cf2?.SetUniformScale(0.35f * scale);
            }
        }

        void StopFlurryLoops(bool destroyImmediate)
        {
            if (tohnoWFlurryFx != null)
            {
                if (tohnoWFlurryFx.IsAlive)
                {
                    if (destroyImmediate) tohnoWFlurryFx.Destroy();
                    else tohnoWFlurryFx.Stop();
                }
                tohnoWFlurryFx = null;
            }
            if (nanayaEFlurryFx != null)
            {
                if (nanayaEFlurryFx.IsAlive)
                {
                    if (destroyImmediate) nanayaEFlurryFx.Destroy();
                    else nanayaEFlurryFx.Stop();
                }
                nanayaEFlurryFx = null;
            }
        }

        static void SpawnCurrentPoseGhost(
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            int entryIndex,
            Color tint,
            Color glow,
            float alpha,
            float fadeDuration)
        {
            if (e.ModelPrefab == null || e.Transform == null) return;
            string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
            float clipTime = 0f;
            if (e.Animation != null && e.Animation[clip] is AnimationState st)
                clipTime = st.time;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                e.Transform.position,
                e.Transform.rotation,
                clip,
                clipTime,
                ownerEntryIndex: entryIndex,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: 0.04f,
                startAlpha: alpha,
                fadeDelay: 0.04f,
                fadeDuration: fadeDuration,
                tint: tint,
                glow: glow,
                hideWithOwner: true);
        }

        static void SpawnGhost(
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            string clip,
            float clipTime,
            Color tint,
            Color glow,
            float alpha,
            float fadeDuration)
        {
            if (e.ModelPrefab == null || e.Transform == null) return;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                e.Transform.position,
                e.Transform.rotation,
                clip,
                clipTime,
                ownerEntryIndex: -1,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: 0.04f,
                startAlpha: alpha,
                fadeDelay: 0.04f,
                fadeDuration: fadeDuration,
                tint: tint,
                glow: glow,
                hideWithOwner: false);
        }

        static Quaternion FacingRot(Unit unit)
        {
            var f = unit.Facing;
            var dir = new Vector3(f.X, 0f, f.Y);
            return dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
        }

        static void EnsureFrozenPose(UnitViews.Entry e, Unit unit, string clip, float holdTime)
        {
            if (e.Animation == null || !(e.Animation[clip] is AnimationState st)) return;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                PlayClipAt(e, unit, clip, holdTime, 0f, float.PositiveInfinity, -1f, 0.02f);
                st = e.Animation[clip];
                if (st == null) return;
            }
            st.speed = 0f;
            st.time = holdTime;
            e.ActionBaseRate = 0f;
            e.Bodygroups?.ApplyAt(st.clip, holdTime);
        }

        static void EnsureLoopingOrHeldClip(UnitViews.Entry e, Unit unit, string clip, float startTime, float rate)
        {
            if (e.Animation == null || e.Animation[clip] == null) return;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                PlayClipAt(e, unit, clip, startTime, rate, float.PositiveInfinity, -1f, 0.02f);
            }
            else if (e.Animation[clip] is AnimationState st)
            {
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
            }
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

        void UpdateNanayaKnives(UnitViews owner, Simulation drawnWorld, Unit unit, UnitViews.Entry e)
        {
            if (drawnWorld == null || unit == null)
            {
                ClearKnives(spawnEndBurst: false, owner, unit);
                return;
            }

            int nanayaWIndex = -1;
            var abs = unit.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is NanayaW)
                {
                    nanayaWIndex = i;
                    break;
                }
            }

            staleKnives.Clear();
            foreach (var kv in activeKnives)
                staleKnives.Add(kv.Key);

            if (nanayaWIndex >= 0)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.AbilityIndex != nanayaWIndex) continue;

                    staleKnives.Remove(p.Id);
                    bool visible = !e.HiddenByFog;
                    if (!visible && FogOfWarView.TrySampleSimPointVisible(p.Position, out bool fogVis))
                        visible = fogVis;

                    var pos = WorldScale.ToWorld(p.Position);
                    pos.y += KnifeHeightMeters;
                    var fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    var rot = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.identity;

                    if (!activeKnives.TryGetValue(p.Id, out var kv) || kv.Anchor == null)
                    {
                        var anchor = new GameObject("NanayaKnifeAnchor").transform;
                        anchor.SetPositionAndRotation(pos, rot);
                        VfxPlayer.Effect knifeFx = null;
                        if (visible)
                        {
                            knifeFx = VfxPlayer.Play(MdxShikiKnife, pos, rot);
                            if (knifeFx != null)
                            {
                                knifeFx.BindClock(unit.Id);
                                knifeFx.Attachment = anchor;
                                knifeFx.SetUniformScale(3.20f);
                            }
                        }
                        kv = new KnifeVisual { Anchor = anchor, KnifeFx = knifeFx, LastPos = pos };
                        activeKnives[p.Id] = kv;
                    }

                    if (visible)
                    {
                        kv.Anchor.SetPositionAndRotation(pos, rot);
                        kv.LastPos = pos;
                        if (kv.KnifeFx != null) kv.KnifeFx.Hidden = false;
                        activeKnives[p.Id] = kv;
                    }
                    else if (kv.KnifeFx != null)
                    {
                        kv.KnifeFx.Hidden = true;
                    }
                }
            }

            for (int i = 0; i < staleKnives.Count; i++)
            {
                int id = staleKnives[i];
                if (activeKnives.TryGetValue(id, out var kv))
                {
                    if (owner != null && unit != null && !e.HiddenByFog && kv.Anchor != null)
                    {
                        var puff = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.35f, kv.LastPos, Quaternion.identity);
                        puff?.SetUniformScale(0.55f);
                    }
                    if (kv.KnifeFx != null && kv.KnifeFx.IsAlive)
                        kv.KnifeFx.Stop();
                    if (kv.Anchor != null)
                        VfxPlayer.DestroySafe(kv.Anchor.gameObject);
                    activeKnives.Remove(id);
                }
            }
            staleKnives.Clear();
        }

        void ClearKnives(bool spawnEndBurst, UnitViews owner, Unit unit)
        {
            foreach (var kv in activeKnives)
            {
                if (kv.Value.KnifeFx != null && kv.Value.KnifeFx.IsAlive)
                    kv.Value.KnifeFx.Destroy();
                if (kv.Value.Anchor != null)
                    VfxPlayer.DestroySafe(kv.Value.Anchor.gameObject);
            }
            activeKnives.Clear();
            staleKnives.Clear();
        }

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
        {
            if (anim == null) return "stand";
            if (TohnoShikiD.IsNanayaStance(unit) && anim["stand_alternate"] != null)
                return "stand_alternate";
            return anim["stand"] != null ? "stand" : null;
        }

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            float moveSpeed = unit != null ? unit.CurrentMoveSpeed : 340f;
            speedMult = Mathf.Clamp(moveSpeed / 340f, 0.75f, 1.6f);
            if (anim == null) return null;
            if (TohnoShikiD.IsNanayaStance(unit) && anim["walk_alternate"] != null)
                return "walk_alternate";
            return anim["walk"] != null ? "walk" : null;
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            clip = null;
            rate = 1.65f;
            duration = 0.56f;
            if (anim == null) return false;

            if (TohnoShikiD.IsNanayaStance(unit) && anim["attack_alternate"] != null && anim["spell_alternate"] != null)
            {
                clip = toggle ? "attack_alternate" : "spell_alternate";
                return true;
            }
            if (anim["attack"] != null && anim["attack_1"] != null)
            {
                clip = toggle ? "attack" : "attack_1";
                return true;
            }
            return false;
        }
    }
}
